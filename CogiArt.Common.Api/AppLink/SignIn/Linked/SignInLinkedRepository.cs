// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The linked side's sign-in rows in the app's database context.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class SignInLinkedRepository<TContext>(TContext context) : ISignInLinkedRepository
    where TContext : DbContext
{
    public Task AddSessionAsync(SignInDerivedSession row) => AddAsync(row);

    public Task<SignInDerivedSession?> FindSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        context.Set<SignInDerivedSession>().AsNoTracking().FirstOrDefaultAsync(row => row.SessionId == sessionId, cancellationToken);

    public Task<List<Guid>> ListOpenedAttemptsAsync(IReadOnlyCollection<Guid> attemptIds, CancellationToken cancellationToken) =>
        context.Set<SignInDerivedSession>().Where(row => attemptIds.Contains(row.AttemptId)).Select(row => row.AttemptId)
            .ToListAsync(cancellationToken);

    public Task<SignInDerivedSession?> FindSessionByAttemptAsync(Guid attemptId, CancellationToken cancellationToken) =>
        context.Set<SignInDerivedSession>().AsNoTracking().FirstOrDefaultAsync(row => row.AttemptId == attemptId, cancellationToken);

    public async Task<bool> ClaimSessionAskAsync(Guid sessionId, DateTime nowUtc, TimeSpan interval)
    {
        var due = nowUtc - interval;
        return await context.Set<SignInDerivedSession>()
            .Where(row => row.SessionId == sessionId && (row.AskedUtc == null || row.AskedUtc <= due || row.AskedUtc > nowUtc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.AskedUtc, nowUtc), CancellationToken.None) == 1;
    }

    public Task ConfirmSessionAsync(Guid sessionId, DateTime confirmedUtc, DateTime sourceEndsUtc) =>
        context.Set<SignInDerivedSession>().Where(row => row.SessionId == sessionId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.ConfirmedUtc, confirmedUtc)
                    .SetProperty(row => row.SourceEndsUtc, sourceEndsUtc),
                CancellationToken.None);

    public Task<SignInLinkMark?> ReadMarkAsync(CancellationToken cancellationToken) =>
        context.Set<SignInLinkMark>().AsNoTracking().FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> ClaimLinkAskAsync(DateTime nowUtc, TimeSpan interval)
    {
        await EnsureMarkAsync();
        var due = nowUtc - interval;
        return await context.Set<SignInLinkMark>()
            .Where(row => row.AskedUtc == null || row.AskedUtc <= due || row.AskedUtc > nowUtc)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.AskedUtc, nowUtc), CancellationToken.None) == 1;
    }

    public async Task MarkRevocationAppliedAsync(Guid linkId, SignInHouseNotice? notice)
    {
        await EnsureMarkAsync();
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
        await context.Set<SignInLinkMark>()
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedLinkId, linkId), CancellationToken.None);
        if (notice is not null)
        {
            await StoreEndNoticeAsync(linkId, notice);
        }

        await transaction.CommitAsync(CancellationToken.None);
    }

    private async Task StoreEndNoticeAsync(Guid linkId, SignInHouseNotice notice)
    {
        var stored = await context.Set<SignInOwnSignOutState>().ExecuteUpdateAsync(
            setters => setters.SetProperty(row => row.EndedNoticeId, notice.NoticeId)
                .SetProperty(row => row.EndedNoticeUtc, notice.OccurredUtc)
                .SetProperty(row => row.EndedHouseName, notice.HouseName),
            CancellationToken.None);
        if (stored == 0)
        {
            // The link ended before its first answer. What the source signed out before that ends no own session, as after a pairing.
            await AddAsync(new SignInOwnSignOutState
            {
                Id = SignInOwnSignOutState.SingleId, LinkId = linkId, AppliedUtc = notice.OccurredUtc, EndedNoticeId = notice.NoticeId,
                EndedNoticeUtc = notice.OccurredUtc, EndedHouseName = notice.HouseName,
            });
        }
    }

    public Task EndDerivedAsync(DateTime nowUtc) =>
        context.Set<OwnerSession>()
            .Where(session => context.Set<SignInDerivedSession>().Any(row => row.SessionId == session.Id))
            .Where(OwnerSession.ActiveAt(nowUtc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, nowUtc), CancellationToken.None);

    public async Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc) =>
        await context.Set<OwnerSession>().Where(OwnerSession.ActiveAt(confirmedUtc))
            .Where(session => session.Id == sessionId && session.AuthMethod == OwnerAuthMethod.Linked && !session.RecoveryRestricted)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthenticatedUtc, confirmedUtc), CancellationToken.None) == 1;

    public async Task EndOpenedUntilAsync(DateTime createdUntilUtc, DateTime nowUtc)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
        await EmergencyLinkLifecycle.LockOwnerAsync(context);
        // The session of an emergency link counts from the link on: the signal may be older than the session and newer than the link.
        var ended = await context.Set<OwnerSession>()
            .Where(session => session.RevokedUtc == null && (session.CreatedUtc <= createdUntilUtc
                || (session.AuthMethod == OwnerAuthMethod.EmergencyLink
                    && context.Set<EmergencyLink>().Any(link => link.SessionId == session.Id && link.CreatedUtc <= createdUntilUtc))))
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, nowUtc), CancellationToken.None);
        // The source repeats the signal with every answer: only one that ended something is new.
        if (ended > 0)
        {
            await OwnerCredentials.RaiseAsync(context);
        }

        await EmergencyLinkLifecycle.InvalidateOpenAsync(context, nowUtc, createdUntilUtc);
        await transaction.CommitAsync(CancellationToken.None);
    }

    public Task RemoveDerivedRowsAsync(DateTime? endedBeforeUtc) =>
        context.Set<SignInDerivedSession>().Where(row => endedBeforeUtc == null || row.SourceEndsUtc < endedBeforeUtc)
            .ExecuteDeleteAsync(CancellationToken.None);

    public Task AddSignOffAsync(SignInPendingSignOff signOff) => AddAsync(signOff);

    public Task<List<SignInPendingSignOff>> ListSignOffsAsync(CancellationToken cancellationToken) =>
        context.Set<SignInPendingSignOff>().AsNoTracking().OrderBy(row => row.CreatedUtc).ToListAsync(cancellationToken);

    public Task RemoveSignOffAsync(Guid id) =>
        context.Set<SignInPendingSignOff>().Where(row => row.Id == id).ExecuteDeleteAsync(CancellationToken.None);

    private async Task EnsureMarkAsync()
    {
        if (await context.Set<SignInLinkMark>().AnyAsync(CancellationToken.None))
        {
            return;
        }

        try
        {
            await AddAsync(new SignInLinkMark { Id = SignInLinkMark.SingleId });
        }
        catch (DbUpdateException)
        {
        }
    }

    private async Task AddAsync<TRow>(TRow row)
        where TRow : class
    {
        context.Set<TRow>().Add(row);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            context.Entry(row).State = EntityState.Detached;
        }
    }
}
