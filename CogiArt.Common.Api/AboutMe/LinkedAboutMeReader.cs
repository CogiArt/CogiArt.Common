// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Wire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// Asks the house live and keeps nothing but the short memory: no database row, and nothing of a value in a log. Each kind is a
/// section of its own; a slow house is given a few seconds, then the app goes on without the details. A house that refuses the link has
/// taken the details back: that is an answer without details, not an outage.
/// </summary>
/// <param name="services">The linked side of AppLink, absent in an app that has none</param>
/// <param name="wanted">The kinds this app asks for</param>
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
            return new AboutMeDetails(new Dictionary<AboutMeKind, IReadOnlyList<string>>(), unreachable: true);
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
        var asked = await Task.WhenAll(wanted.Kinds.Select(async kind =>
        {
            if (!fresh && memory.TryGet(source.LinkId, kind, out var held, out var failed))
            {
                return (Kind: kind, Value: held, Unreachable: failed, NotKnown: false, Answered: !failed, FromMemory: true);
            }

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(AskTimeout);
            IReadOnlyList<string> value = [];
            var (answered, notKnown, refused) = (false, false, false);
            try
            {
                var fetched = await client.FetchSectionAsync(
                    source.SourceAddress, Encoding.UTF8.GetString(token), source.LinkId, linkKey, AboutMeKinds.Section(kind),
                    contentTag: null, source.ThisMachineOnly, limit.Token);
                value = ValuesOf(kind, fetched.Answer);
                (answered, notKnown, refused) = (fetched.Answer is not null, fetched.NotKnown, fetched.LinkRefused);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("The house did not answer in time for a detail");
            }

            return (Kind: kind, Value: value, Unreachable: !answered && !refused, NotKnown: notKnown, Answered: answered, FromMemory: false);
        }));

        // A house too old to know a kind is reached all the same, and the kind is just empty. Only an answer to another kind, now or
        // still in memory, tells it from a wrong address or a proxy, which do not know anything either.
        var reached = asked.Any(entry => entry.Answered);
        var values = asked.Select(entry => entry with { Unreachable = entry.Unreachable && !(entry.NotKnown && reached) }).ToList();
        foreach (var entry in values.Where(entry => !entry.FromMemory))
        {
            memory.Keep(source.LinkId, entry.Kind, entry.Value, entry.Unreachable);
        }

        return new AboutMeDetails(values.Where(entry => entry.Value.Count > 0)
            .ToDictionary(entry => entry.Kind, entry => entry.Value), values.Any(entry => entry.Unreachable));
    }

    private static IReadOnlyList<string> ValuesOf(AboutMeKind kind, AppLinkSharedAnswer? answer) =>
        answer is { State: AppLinkAnswerStates.Content, Content: { } content }
            ? Encoding.UTF8.GetString(content).Split('\n')
                .Select(line => Checked(kind, line))
                .OfType<string>()
                .Where(value => value.Length > 0)
                .Take(AboutMeKinds.Multiple(kind) ? AboutMeKinds.MaxRows(kind) : 1)
                .ToList()
            : [];

    private static string? Checked(AboutMeKind kind, string line)
    {
        var split = AboutMeKinds.Labelled(kind) ? line.IndexOf(AboutMeKinds.LabelSeparator, StringComparison.Ordinal) : -1;
        if (split < 0)
        {
            return AboutMeRules.Clean(kind, line);
        }

        var label = AboutMeRules.CleanLabel(kind, line[..split]);
        var value = AboutMeRules.Clean(kind, line[(split + AboutMeKinds.LabelSeparator.Length)..]);
        return label is { Length: > 0 } && value is { Length: > 0 } ? label + AboutMeKinds.LabelSeparator + value : null;
    }
}
