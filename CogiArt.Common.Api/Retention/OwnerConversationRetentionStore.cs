// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.OwnerNotices;
using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Retention;

/// <summary>Keeps the setting in the house's database; also the house's own origin of the value.</summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="time">The clock of the waiting value</param>
internal sealed class OwnerConversationRetentionStore<TContext>(TContext context, TimeProvider time)
    : IOwnerConversationRetentionStore, IConversationRetentionOrigin
    where TContext : DbContext
{
    // An advisory lock and not a row lock, because the first change finds no row to lock.
    private const string LockSql = "SELECT pg_advisory_xact_lock(hashtextextended('owner_conversation_retention', 0))";

    public async Task<ConversationRetentionView> ReadAsync(CancellationToken cancellationToken)
    {
        var state = await ReadStoredAsync(cancellationToken);
        var now = Now();
        var waiting = state.Waiting(now);
        return new ConversationRetentionView
        {
            Days = state.InForce(now),
            Chosen = state.IsChosen(now),
            Choices = KcConversationRetention.Choices,
            PendingDays = waiting?.PendingDays,
            PendingFromUtc = waiting?.PendingFromUtc,
        };
    }

    public async Task<ConversationRetentionChange> SetAsync(int days, bool proven, CancellationToken cancellationToken)
    {
        if (!KcConversationRetention.IsChoice(days))
        {
            return new ConversationRetentionChange(Stored: false);
        }

        var proofNeeded = false;
        var shorterStartedToWait = false;
        var told = false;
        var stored = await ChangeAsync(
            state =>
            {
                var now = Now();
                var next = state.Request(days, now);
                if (!proven && next.Waiting(now) is not null)
                {
                    proofNeeded = true;
                    return null;
                }

                shorterStartedToWait = next.Waiting(now) is { } waiting && waiting.PendingDays != state.Waiting(now)?.PendingDays;
                return next;
            },
            cancellationToken,
            async () => told = shorterStartedToWait && await OwnerNoticeWriter.WriteAsync(
                context, OwnerSecurityNoticeKind.ConversationRetentionShortened, Now(), days.ToString(CultureInfo.InvariantCulture)));
        return new ConversationRetentionChange(stored, shorterStartedToWait, proofNeeded, told);
    }

    public Task<bool> TakeBackAsync(CancellationToken cancellationToken) =>
        ChangeAsync(
            state =>
            {
                var now = Now();
                return state.Waiting(now) is null ? null : state.TakeBack(now);
            },
            cancellationToken);

    public async Task<ConversationRetentionState> ReadStoredAsync(CancellationToken cancellationToken)
    {
        var row = await context.Set<OwnerConversationRetention>().AsNoTracking()
            .FirstOrDefaultAsync(stored => stored.Id == OwnerConversationRetention.RowId, cancellationToken);
        if (row is null)
        {
            return ConversationRetentionState.Default;
        }

        DateTime? from = row.PendingFromUtc is { } stored ? DateTime.SpecifyKind(stored, DateTimeKind.Utc) : null;
        return new ConversationRetentionState(
            row.Days ?? KcConversationRetention.DefaultDays, row.PendingDays, from, Chosen: row.Days is not null);
    }

    public async Task<ConversationRetentionRun> AskAsync(int? heldDays, CancellationToken cancellationToken)
    {
        var state = await ReadStoredAsync(cancellationToken);
        return new ConversationRetentionRun(state.InForce(Now()), state);
    }

    private async Task<bool> ChangeAsync(
        Func<ConversationRetentionState, ConversationRetentionState?> change, CancellationToken cancellationToken,
        Func<Task>? beforeCommit = null)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(LockSql, cancellationToken);
        if (change(await ReadStoredAsync(cancellationToken)) is not { } next)
        {
            return false;
        }

        int? chosenDays = next.Chosen ? next.Days : null;
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO owner_conversation_retention (id, days, pending_days, pending_from_utc) VALUES ({OwnerConversationRetention.RowId}, {chosenDays}, {next.PendingDays}, {next.PendingFromUtc})
            ON CONFLICT (id) DO UPDATE SET days = EXCLUDED.days, pending_days = EXCLUDED.pending_days, pending_from_utc = EXCLUDED.pending_from_utc
            """,
            cancellationToken);
        if (beforeCommit is not null)
        {
            await beforeCommit();
        }

        // Not with the request's token: an abort during the commit would leave open whether the value is stored.
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
