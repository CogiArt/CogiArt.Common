// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// The side that follows a house, linked or sign-in only: the last valid value is kept, and only a sealed answer with one of the
/// choices changes it. A value waiting here is dropped by any other answer and by the end of its link.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="kept">Keeps the last valid value</param>
/// <param name="client">Talks to the source</param>
/// <param name="protector">Opens token and link key</param>
/// <param name="time">The clock of the waiting value</param>
internal sealed class LinkedConversationRetentionOrigin(
    IAppLinkLinkedStore links, IKeptConversationRetention kept, AppLinkSourceClient client, AppLinkSecretProtector protector,
    TimeProvider time)
    : IConversationRetentionOrigin
{
    private const string UnreadableMessage = "The kept conversation retention is not one of the choices.";
    private const string NoAnswerMessage = "The source gave no usable answer about the conversation retention.";

    public async Task<ConversationRetentionState> ReadStoredAsync(CancellationToken cancellationToken)
    {
        if (await kept.ReadAsync(cancellationToken) is not { } content)
        {
            return ConversationRetentionState.Default;
        }

        return ConversationRetentionKeptContent.Read(content)?.WithoutWaiting()
            ?? throw new InvalidDataException(UnreadableMessage);
    }

    public async Task<ConversationRetentionState?> SettleAsync(CancellationToken cancellationToken)
    {
        if (await ReadWaitingAsync(cancellationToken) is null)
        {
            return null;
        }

        var present = await links.ReadAsync(cancellationToken) is { State: AppLinkLinkState.Active } source
            ? source.LinkId
            : (Guid?)null;
        ConversationRetentionState? due = null;
        await kept.ChangeAsync(
            content =>
            {
                if (content is null || ConversationRetentionKeptContent.Read(content) is not { PendingDays: not null } state)
                {
                    return null;
                }

                var next = state.Settle(present, Now());
                due = next.Days == state.Days ? null : next;
                return next == state ? null : ConversationRetentionKeptContent.Write(next);
            },
            cancellationToken);
        return due;
    }

    public async Task<ConversationRetentionState?> AskAsync(CancellationToken cancellationToken)
    {
        if (await links.ReadAsync(cancellationToken) is not { State: AppLinkLinkState.Preview or AppLinkLinkState.Active } source)
        {
            return null;
        }

        var taken = source.State == AppLinkLinkState.Active;
        if (protector.Unprotect(source.ProtectedToken) is not { } token
            || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return Failed(taken);
        }

        var fetched = await client.FetchSectionAsync(
            source.SourceAddress, Encoding.UTF8.GetString(token), source.LinkId, linkKey, AppLinkProtocol.ConversationRetentionSection,
            contentTag: null, source.ThisMachineOnly, cancellationToken);
        if (fetched.NotKnown || fetched.Answer?.State is AppLinkAnswerStates.Revoked or AppLinkAnswerStates.NotGranted
            or AppLinkAnswerStates.NotOffered)
        {
            return (await ReadWaitingAsync(cancellationToken))?.WithoutWaiting();
        }

        if (fetched.Answer is not { State: AppLinkAnswerStates.Content, Content: { } content }
            || ConversationRetentionContent.Read(content) is not { } read
            || (await links.ReadAsync(cancellationToken))?.LinkId != source.LinkId)
        {
            return Failed(taken);
        }

        var now = Now();
        var stored = await kept.ReadAsync(cancellationToken);
        var readable = stored is null ? ConversationRetentionState.Default : ConversationRetentionKeptContent.Read(stored);
        // A kept row nobody can read counts as the longest value, so what replaces it waits like any shorter one.
        var compared = readable ?? new ConversationRetentionState(KcConversationRetention.Choices.Max(), Chosen: false);
        var next = compared.Settle(taken ? source.LinkId : null, now)
            .Follow(read.Days, read.Chosen, source.LinkId, taken, now);
        // Nothing the source said replaces an unreadable row: nothing stays expired.
        return readable is null && next == compared ? null : next;
    }

    public ConversationRetentionState Held(ConversationRetentionState asked) => asked.WithoutWaiting();

    public Task KeepAsync(ConversationRetentionState state, CancellationToken cancellationToken)
    {
        var content = ConversationRetentionKeptContent.Write(state);
        return kept.ChangeAsync(
            stored => stored is not null && stored.AsSpan().SequenceEqual(content) ? null : content, cancellationToken);
    }

    // A link not yet taken over decides nothing, so its failure holds back nothing.
    private static ConversationRetentionState? Failed(bool taken) => taken ? throw new InvalidDataException(NoAnswerMessage) : null;

    private async Task<ConversationRetentionState?> ReadWaitingAsync(CancellationToken cancellationToken) =>
        await kept.ReadAsync(cancellationToken) is { } content
        && ConversationRetentionKeptContent.Read(content) is { PendingDays: not null } state
            ? state
            : null;

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
