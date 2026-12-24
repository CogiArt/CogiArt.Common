// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Brings the shared sections of an active link up to date, one after the other. A section that fails keeps what it has and stops
/// none of the others, except that a source that cannot be reached is not asked again in this run; none of them records a problem on
/// the link. Only a sealed answer takes a copy away: a bare refusal may come from anything between the two apps.
/// </summary>
/// <param name="links">The link row, read again before anything is stored</param>
/// <param name="consumers">The sections this app takes</param>
/// <param name="store">Where they are kept</param>
/// <param name="client">Talks to the source</param>
/// <param name="protector">Opens token and link key</param>
/// <param name="logger">Receives section names and failure kinds, never content</param>
public sealed class AppLinkSharedSectionSync(
    IAppLinkLinkedStore links,
    IEnumerable<IAppLinkSectionConsumer> consumers,
    IAppLinkSharedSectionStore store,
    AppLinkSourceClient client,
    AppLinkSecretProtector protector,
    ILogger<AppLinkSharedSectionSync> logger)
{
    public async Task RunAsync(AppLinkSource source, CancellationToken cancellationToken)
    {
        if (protector.Unprotect(source.ProtectedToken) is not { } token
            || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return;
        }

        var held = (await store.ListAsync(cancellationToken)).ToDictionary(row => row.Section, StringComparer.Ordinal);
        foreach (var consumer in consumers)
        {
            try
            {
                var fetched = await client.FetchSectionAsync(
                    source.SourceAddress, System.Text.Encoding.UTF8.GetString(token), source.LinkId, linkKey, consumer.Section,
                    held.GetValueOrDefault(consumer.Section)?.Tag, source.ThisMachineOnly, cancellationToken);
                if (fetched.Unreachable)
                {
                    return;
                }

                await TakeAsync(source.LinkId, consumer, fetched, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(
                    "The shared section {Section} could not be taken ({ExceptionType})", consumer.Section, exception.GetType().Name);
            }
        }
    }

    private async Task TakeAsync(
        Guid linkId, IAppLinkSectionConsumer consumer, AppLinkSectionFetchResult fetched, CancellationToken cancellationToken)
    {
        // Paired or connected anew while the source answered: what the earlier one shares is not the new link's.
        if ((await links.ReadAsync(cancellationToken))?.LinkId != linkId)
        {
            return;
        }

        if (fetched.Answer is { State: AppLinkAnswerStates.NotOffered })
        {
            await store.RemoveAsync(consumer.Section, cancellationToken);
        }
        else if (fetched.Answer is { State: AppLinkAnswerStates.NotGranted })
        {
            await store.SaveAsync(
                new AppLinkSharedSection { Section = consumer.Section, State = AppLinkSharedSectionState.NotGranted }, cancellationToken);
        }
        else if (fetched.Answer is { State: AppLinkAnswerStates.Content } answer)
        {
            if (answer.Content is { } content && answer.ContentTag is { Length: <= AppLinkLimits.HashLength } tag
                && consumer.Accepts(content))
            {
                await store.SaveAsync(
                    new AppLinkSharedSection { Section = consumer.Section, State = AppLinkSharedSectionState.Held, Content = content, Tag = tag },
                    cancellationToken);
                consumer.Taken();
            }
            else
            {
                await store.RemoveAsync(consumer.Section, cancellationToken);
            }
        }
    }
}
