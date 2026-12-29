// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// The side that follows a house, linked or sign-in only. It keeps the last valid value and since when the present link answers;
/// <see cref="ConversationRetentionRule"/> decides.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="kept">Keeps the last valid value</param>
/// <param name="client">Talks to the source</param>
/// <param name="protector">Opens token and link key</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives failure types</param>
internal sealed class LinkedConversationRetentionOrigin(
    IAppLinkLinkedStore links, IKeptConversationRetention kept, AppLinkSourceClient client, AppLinkSecretProtector protector,
    TimeProvider time, ILogger<LinkedConversationRetentionOrigin> logger)
    : IConversationRetentionOrigin
{
    private const string UnreadableMessage = "The kept conversation retention is not one of the choices.";

    public async Task<ConversationRetentionState> ReadStoredAsync(CancellationToken cancellationToken)
    {
        if (await kept.ReadAsync(cancellationToken) is not { } content)
        {
            return ConversationRetentionState.Default;
        }

        return ConversationRetentionKeptContent.Read(content) is { } read
            ? new ConversationRetentionState(read.Days)
            : throw new InvalidDataException(UnreadableMessage);
    }

    public async Task<ConversationRetentionRun> AskAsync(int? heldDays, CancellationToken cancellationToken)
    {
        var source = await links.ReadAsync(cancellationToken);
        var answer = await AskHouseAsync(source, cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        ConversationRetentionRun? run = null;
        try
        {
            await kept.ChangeAsync(
                content =>
                {
                    var stored = content is null ? null : ConversationRetentionKeptContent.Read(content);
                    // A damaged row heals with the next value: it counts as the longest, and the link as new.
                    var damaged = content is not null && stored is null;
                    // Else the longer of the two: a shorter one is stored before it is held.
                    var current = damaged
                        ? KcConversationRetention.Choices.Max()
                        : Math.Max(stored?.Days ?? KcConversationRetention.DefaultDays, heldDays ?? 0);
                    var since = damaged ? now : source is not null && stored?.LinkId == source.LinkId ? stored!.LinkedUtc : null;
                    run = RunOf(current, answer, since, now);
                    if (answer.Kind != ConversationRetentionAnswerKind.Value || run.Days is not { } days)
                    {
                        return null;
                    }

                    var next = answer.Taken
                        ? new ConversationRetentionKeptContent(days, source!.LinkId, since ?? now)
                        : new ConversationRetentionKeptContent(days, stored?.LinkId, stored?.LinkedUtc);
                    return next == stored ? null : next.Write();
                },
                cancellationToken);
            return run!;
        }
        catch (Exception exception)
        {
            logger.LogWarning("The kept conversation retention could not be changed ({ExceptionType})", exception.GetType().Name);
            // Without the row nothing shortens, and what is longer counts all the same.
            return RunOf(heldDays, answer, null, now);
        }
    }

    private static ConversationRetentionRun RunOf(
        int? current, ConversationRetentionAnswer answer, DateTime? linkedSinceUtc, DateTime nowUtc)
    {
        var days = ConversationRetentionRule.DaysForRun(current, answer, linkedSinceUtc, nowUtc);
        var held = answer.Kind == ConversationRetentionAnswerKind.Value ? days : current;
        return new ConversationRetentionRun(
            days, held is { } value ? new ConversationRetentionState(value) : null,
            answer.Kind == ConversationRetentionAnswerKind.NoHouse);
    }

    private async Task<ConversationRetentionAnswer> AskHouseAsync(AppLinkSource? source, CancellationToken cancellationToken)
    {
        if (source is not { State: AppLinkLinkState.Preview or AppLinkLinkState.Active })
        {
            return ConversationRetentionAnswer.NoHouse;
        }

        if (protector.Unprotect(source.ProtectedToken) is not { } token
            || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return ConversationRetentionAnswer.Silent;
        }

        var fetched = await client.FetchSectionAsync(
            source.SourceAddress, Encoding.UTF8.GetString(token), source.LinkId, linkKey, AppLinkProtocol.ConversationRetentionSection,
            contentTag: null, source.ThisMachineOnly, cancellationToken);
        // A link replaced meanwhile: the answer is not its house's.
        return (await links.ReadAsync(cancellationToken))?.LinkId == source.LinkId
            ? ConversationRetentionAnswer.Read(fetched, source.State == AppLinkLinkState.Active)
            : ConversationRetentionAnswer.Silent;
    }
}
