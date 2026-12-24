// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// The sessions of a source that signs its owner in with the library's Auth area. The app calls
/// <see cref="SignOutEverywhereAsync"/> from its own "sign out everywhere".
/// </summary>
/// <param name="context">The app's database context</param>
/// <param name="sessions">The owner sessions</param>
/// <param name="time">The clock</param>
public sealed class KcOwnerSignInSessions<TContext>(TContext context, IOwnerSessionRepository sessions, TimeProvider time)
    : ISignInSourceSessions
    where TContext : DbContext
{
    private const string IdFormat = "N";

    public async Task<SignInSourceSession?> CurrentAsync(HttpContext http, CancellationToken cancellationToken) =>
        await OwnerCookieSession.ReadAsync(http) is { } current
            ? await FindAsync(current.Id.ToString(IdFormat, CultureInfo.InvariantCulture), cancellationToken)
            : null;

    public async Task<SignInSourceSession?> FindAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParseExact(sessionId, IdFormat, out var id))
        {
            return null;
        }

        var session = await context.Set<OwnerSession>().AsNoTracking().Where(OwnerSession.ActiveAt(Now()))
            .FirstOrDefaultAsync(row => row.Id == id && row.AuthMethod != OwnerAuthMethod.EmergencyLink, cancellationToken);
        return session is null ? null : new SignInSourceSession(sessionId, session.RecoveryRestricted, session.AbsoluteExpiresUtc, session.CreatedUtc);
    }

    public async Task UsedAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (Guid.TryParseExact(sessionId, IdFormat, out var id))
        {
            var now = Now();
            await sessions.TouchAsync(
                id, now, now.AddHours(OwnerSessionDefaults.IdleHours), now.AddSeconds(-OwnerSessionDefaults.TouchIntervalSeconds),
                cancellationToken);
        }
    }

    public async Task EndAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (Guid.TryParseExact(sessionId, IdFormat, out var id))
        {
            await sessions.RevokeAsync(id, Now());
        }
    }

    public Task<bool> SignedInNormallySinceAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        context.Set<SignInEvent>().AnyAsync(
            entry => entry.OccurredUtc > sinceUtc && entry.Outcome == SignInEventOutcome.Succeeded
                && (entry.Kind == SignInEventKind.SignIn || entry.Kind == SignInEventKind.Setup)
                && entry.Method != OwnerAuthMethod.PasswordRecoveryCode && entry.Method != OwnerAuthMethod.Linked
                && entry.Method != OwnerAuthMethod.EmergencyLink,
            cancellationToken);

    public async Task<long?> CredentialVersionAsync(CancellationToken cancellationToken) =>
        await context.Set<OwnerAccount>().AsNoTracking().Select(owner => (long?)owner.CredentialVersion).FirstOrDefaultAsync(cancellationToken);

    public async Task<DateTime?> LastSignedOutEverywhereAsync(CancellationToken cancellationToken) =>
        (await context.Set<SignInSignOutMark>().AsNoTracking().FirstOrDefaultAsync(cancellationToken))?.OccurredUtc;

    public Task MoveSignedOutEverywhereAsync(DateTime occurredUtc, CancellationToken cancellationToken) =>
        context.Set<SignInSignOutMark>().Where(mark => mark.OccurredUtc > occurredUtc)
            .ExecuteUpdateAsync(set => set.SetProperty(mark => mark.OccurredUtc, occurredUtc), cancellationToken);

    /// <summary>Ends every session of the source and remembers when, so the linked apps end theirs.</summary>
    public async Task SignOutEverywhereAsync(CancellationToken cancellationToken)
    {
        var now = Now();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await sessions.RevokeOthersAsync(null, now);
        await context.Set<SignInSignOutMark>().ExecuteDeleteAsync(cancellationToken);
        var mark = new SignInSignOutMark { Id = SignInSignOutMark.SingleId, OccurredUtc = now };
        context.Set<SignInSignOutMark>().Add(mark);
        await context.SaveChangesAsync(cancellationToken);
        context.Entry(mark).State = EntityState.Detached;
        await transaction.CommitAsync(cancellationToken);
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
