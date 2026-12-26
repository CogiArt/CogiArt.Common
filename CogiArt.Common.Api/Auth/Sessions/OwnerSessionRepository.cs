// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// Stores the server-side owner sessions (ported from the reference app). A new session is added in one transaction that first locks the
/// owner row and re-reads the credential version (<see cref="OwnerCredentials"/>): every change of the sign-in raises it under the same
/// lock, so a sign-in checked against the old number either commits first (and is revoked by the change) or adds nothing. Under the
/// same lock a password-only session is refused once the owner has an authenticator, so a sign-in racing its set-up cannot slip in. The
/// session of the cookie a sign-in came with is revoked first; over the limit the longest unused sessions are revoked, but a restricted
/// session pushes out only restricted ones and is refused when not enough of them are active. A sign-in with a recovery code always finds
/// a place: it ends every other session, uses up the code, removes the passkeys and
/// deletes the waiting link codes of a source, all together with the new session or not at all. An unrestricted sign-in also ends the session of an emergency link and invalidates
/// the open ones. The first unrestricted session from the house, while the own door is closed, removes the owner's sign-in in this app in
/// the same transaction and ends the sessions opened with it. Ending a session on purpose (<see cref="RevokeAsync"/>) deletes the
/// waiting link codes of a source too; any other sign-in that replaces or pushes out a session leaves them.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="logger">Told when a sign-out had to leave the waiting link codes</param>
/// <param name="options">The Auth settings: whether the owner signs in at the house</param>
/// <param name="notifier">Tells the owner, after the commit, which passkeys were removed</param>
public sealed class OwnerSessionRepository<TContext>(
    TContext context, ILogger<OwnerSessionRepository<TContext>>? logger = null, IOptions<CogiArtCommonOptions>? options = null,
    OwnerSecurityNotifier? notifier = null)
    : IOwnerSessionRepository
    where TContext : DbContext
{
    private DbSet<OwnerSession> Sessions => context.Set<OwnerSession>();

    public async Task<bool> AddAsync(
        OwnerSession session, long verifiedCredentialVersion, int maxActive, Guid? replacedSessionId, bool ownSignInSeen = false,
        Guid? recoveryCodeId = null)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion)
            && !(ownSignInSeen && session.AuthMethod == OwnerAuthMethod.Linked
                && await OwnerCredentials.OnlyOwnSignInRemovedSinceAsync(context, verifiedCredentialVersion)))
        {
            return false;
        }

        var hasAuthenticator = await context.Set<OwnerAccount>()
            .AnyAsync(owner => owner.Id == session.OwnerId && owner.TotpEnrolledUtc != null, none);
        if (hasAuthenticator && session.AuthMethod == OwnerAuthMethod.Password)
        {
            return false;
        }

        var now = session.CreatedUtc;
        IReadOnlyList<string> removedPasskeys = [];
        if (!session.RecoveryRestricted)
        {
            await AppLinkLifecycle.OwnerSignedInAsync(context, now);
            removedPasskeys = await EndOwnSignInAsync(session, now);
        }

        if (replacedSessionId is { } replaced)
        {
            await Sessions.Where(OwnerSession.ActiveAt(now)).Where(active => active.Id == replaced)
                .ExecuteUpdateAsync(setters => setters.SetProperty(active => active.RevokedUtc, now), none);
        }

        if (recoveryCodeId is { } code)
        {
            var device = new SignInDevice(session.DevicePlatform, session.DeviceBrowser, session.CreatedIp);
            if (await RecoveryCodeUse.TryUseAsync(context, code, now, device) is not { } removed)
            {
                return false;
            }

            removedPasskeys = removed;
            await Sessions.Where(row => row.RevokedUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedUtc, now), none);
            await AppLinkLifecycle.EndWaitingCodesAsync(context);
        }

        // The session of an emergency link takes no place and is pushed out by none.
        var active = await Sessions.Where(OwnerSession.ActiveAt(now)).Where(row => row.AuthMethod != OwnerAuthMethod.EmergencyLink)
            .OrderBy(row => row.LastSeenUtc).ThenBy(row => row.CreatedUtc)
            .Select(row => new { row.Id, row.RecoveryRestricted })
            .ToListAsync(none);
        var surplus = active.Count - (maxActive - 1);
        if (surplus > 0)
        {
            var evictable = session.RecoveryRestricted ? active.Where(row => row.RecoveryRestricted).ToList() : active;
            if (evictable.Count < surplus)
            {
                return false;
            }

            var evicted = evictable.Take(surplus).Select(row => row.Id).ToList();
            await Sessions.Where(row => evicted.Contains(row.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedUtc, now), none);
        }

        Sessions.Add(session);
        try
        {
            await context.SaveChangesAsync(none);
            await transaction.CommitAsync(none);
        }
        finally
        {
            context.Entry(session).State = EntityState.Detached;
        }

        if (notifier is not null)
        {
            await notifier.TellEachAsync(OwnerSecurityNoticeKind.PasskeyRemoved, removedPasskeys);
        }

        return true;
    }

    // From the first session of the house on, the house alone signs in. Not only the active sessions: after the clock was turned back an
    // ended one would count again.
    private async Task<IReadOnlyList<string>> EndOwnSignInAsync(OwnerSession session, DateTime nowUtc)
    {
        if (session.AuthMethod != OwnerAuthMethod.Linked
            || await OwnerCredentials.RemoveOwnSignInAsync(context, options?.Value.Auth.SignInAtHouse == true, session) is not { } removedPasskeys)
        {
            return [];
        }

        await Sessions.Where(row => row.RevokedUtc == null && row.AuthMethod != OwnerAuthMethod.Linked)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedUtc, nowUtc), CancellationToken.None);
        return removedPasskeys;
    }

    public Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        Sessions.AsNoTracking().Where(OwnerSession.ActiveAt(nowUtc)).FirstOrDefaultAsync(session => session.TokenHash == tokenHash, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken) =>
        Sessions.AsNoTracking().Where(OwnerSession.ActiveAt(nowUtc)).AnyAsync(session => session.Id == id, cancellationToken);

    public Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken) =>
        Sessions.Where(session => session.Id == id && session.RevokedUtc == null && session.LastSeenUtc < seenBeforeUtc)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(session => session.LastSeenUtc, seenUtc).SetProperty(session => session.IdleExpiresUtc, idleExpiresUtc),
                cancellationToken);

    public async Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc) =>
        await Sessions.Where(OwnerSession.ActiveAt(authenticatedUtc))
            .Where(session => session.Id == id && session.AuthMethod != OwnerAuthMethod.EmergencyLink)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthenticatedUtc, authenticatedUtc), CancellationToken.None) == 1;

    public async Task<bool> RevokeAsync(Guid id, DateTime revokedUtc)
    {
        var inCallersTransaction = context.Database.CurrentTransaction is not null;
        if (inCallersTransaction && AppLinkLifecycle.IsSource(context))
        {
            await EmergencyLinkLifecycle.LockOwnerAsync(context);
        }

        var revoked = await Sessions.Where(OwnerSession.ActiveAt(revokedUtc)).Where(session => session.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), CancellationToken.None) == 1;
        if (revoked && inCallersTransaction)
        {
            await AppLinkLifecycle.EndWaitingCodesAsync(context);
        }
        else if (revoked && AppLinkLifecycle.IsSource(context))
        {
            await TryEndWaitingCodesAsync();
        }

        return revoked;
    }

    public async Task<int> RevokeOthersAsync(Guid? keptSessionId, DateTime revokedUtc)
    {
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(CancellationToken.None)
            : null;
        // First the owner row, as everywhere: whatever is under way has either committed, and is ended here, or finds the new number.
        await OwnerCredentials.RaiseAsync(context);
        var revoked = await Sessions.Where(session => session.RevokedUtc == null && session.Id != keptSessionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), CancellationToken.None);
        if (transaction is not null)
        {
            await transaction.CommitAsync(CancellationToken.None);
        }

        return revoked;
    }

    // The session has ended before the lock is asked for: a code stored from now on is refused, and one being stored holds the lock, so
    // this waits for it and finds it. Whatever goes wrong here, the sign-out stands.
    private async Task TryEndWaitingCodesAsync()
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
            await context.Database.ExecuteSqlRawAsync(AuthTables.ShortLockWaitSql, CancellationToken.None);
            await EmergencyLinkLifecycle.LockOwnerAsync(context);
            await AppLinkLifecycle.EndWaitingCodesAsync(context);
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                "A session ended, but the waiting link codes could not be deleted ({ExceptionType}); they end by themselves",
                exception.GetType().Name);
        }
    }

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        Sessions.Where(session => session.RevokedUtc < cutoffUtc || session.IdleExpiresUtc < cutoffUtc || session.AbsoluteExpiresUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
}