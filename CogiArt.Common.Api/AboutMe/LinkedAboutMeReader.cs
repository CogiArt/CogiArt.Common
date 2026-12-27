// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Wire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// Asks the house live and keeps nothing but the short memory: no database row, and nothing of a value in a log. Each field is a
/// section of its own; a slow house is given a few seconds, then the app goes on without the details.
/// </summary>
/// <param name="services">The linked side of AppLink, absent in an app that has none</param>
/// <param name="wanted">The fields this app asks for</param>
/// <param name="memory">The short memory</param>
/// <param name="logger">Receives failure kinds, never content</param>
public sealed class LinkedAboutMeReader(
    IServiceProvider services, AboutMeWanted wanted, AboutMeMemory memory, ILogger<LinkedAboutMeReader> logger) : IAboutMeReader
{
    private static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(3);

    public async Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadFromHouseAsync(fresh, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The details of the house could not be read ({ExceptionType})", exception.GetType().Name);
            return AboutMeDetails.Empty;
        }
    }

    private async Task<AboutMeDetails> ReadFromHouseAsync(bool fresh, CancellationToken cancellationToken)
    {
        var links = services.GetService<IAppLinkLinkedStore>();
        if (links is null || await links.ReadAsync(cancellationToken) is not { State: AppLinkLinkState.Active } source)
        {
            return AboutMeDetails.Empty;
        }

        var protector = services.GetRequiredService<AppLinkSecretProtector>();
        if (protector.Unprotect(source.ProtectedToken) is not { } token || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return AboutMeDetails.Empty;
        }

        var client = services.GetRequiredService<AppLinkSourceClient>();
        var values = await Task.WhenAll(wanted.Fields.Select(async field =>
        {
            if (!fresh && memory.TryGet(source.LinkId, field, out var held))
            {
                return (Field: field, Value: held);
            }

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(AskTimeout);
            string? value = null;
            try
            {
                var fetched = await client.FetchSectionAsync(
                    source.SourceAddress, Encoding.UTF8.GetString(token), source.LinkId, linkKey, AboutMeFields.Section(field),
                    contentTag: null, source.ThisMachineOnly, limit.Token);
                value = ValueOf(field, fetched.Answer);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("The house did not answer in time for a detail");
            }

            memory.Keep(source.LinkId, field, value);
            return (Field: field, Value: value);
        }));
        return new AboutMeDetails(values.Where(entry => entry.Value is { Length: > 0 })
            .ToDictionary(entry => entry.Field, entry => entry.Value!));
    }

    private static string? ValueOf(AboutMeField field, AppLinkSharedAnswer? answer) =>
        answer is { State: AppLinkAnswerStates.Content, Content: { } content }
            ? AboutMeRules.Clean(field, Encoding.UTF8.GetString(content))
            : null;
}
