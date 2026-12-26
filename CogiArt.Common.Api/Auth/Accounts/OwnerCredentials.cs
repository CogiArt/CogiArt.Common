// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// The lock of the owner row and what is read and raised under it, inside a transaction of the caller. Every change of the
/// sign-in and signing out everywhere raise <see cref="OwnerAccount.CredentialVersion"/> there, so everything that was checked against
/// the earlier number changes nothing. The link codes that wait for an app end in the same step.
/// </summary>
internal static class OwnerCredentials
{
    /// <summary>Locks the owner row for the rest of the transaction.</summary>
    /// <returns>True while the number is still the one that was checked</returns>
    internal static async Task<bool> LockAsync(DbContext context, long verifiedCredentialVersion)
    {
        var stored = await context.Database.SqlQueryRaw<long>(AuthTables.OwnerCredentialVersionLockSql, SingleOwnerId.OwnerId)
            .ToListAsync(CancellationToken.None);
        return stored.Count == 1 && stored[0] == verifiedCredentialVersion;
    }

    /// <summary>As <see cref="LockAsync(DbContext, long)"/>, for a change the owner makes in a session.</summary>
    /// <returns>True while also that session is active; read after the lock, so a sign-out that came first is seen</returns>
    internal static async Task<bool> LockAsync(DbContext context, long verifiedCredentialVersion, Guid sessionId, DateTime nowUtc) =>
        await LockAsync(context, verifiedCredentialVersion)
        && await context.Set<OwnerSession>().Where(OwnerSession.ActiveAt(nowUtc)).AnyAsync(session => session.Id == sessionId, CancellationToken.None);

    /// <summary>
    /// Removes the owner's sign-in in this app (password hash, authenticator, recovery codes, passkeys), marks the owner as coming from the house and
    /// raises the number. Only while the own door is closed, and only when there is something to remove; the row, access tokens, devices
    /// and connected apps stay. Only inside a transaction that holds the lock.
    /// </summary>
    /// <param name="context">The app's database context</param>
    /// <param name="atHouseBySetting">The app's setting <c>Auth.SignInAtHouse</c>; the mark of the row closes the door as well</param>
    /// <param name="session">The session from the house, for the row of the sign-in log about the passkeys</param>
    /// <returns>The names of the removed passkeys; null when there was nothing to remove</returns>
    internal static async Task<IReadOnlyList<string>?> RemoveOwnSignInAsync(DbContext context, bool atHouseBySetting, OwnerSession session)
    {
        var none = CancellationToken.None;
        var codes = context.Set<OwnerRecoveryCode>();
        var removed = await context.Set<OwnerAccount>()
            .Where(owner => owner.Id == SingleOwnerId.OwnerId && (atHouseBySetting || owner.SignInAtHouse))
            .Where(owner => owner.PasswordHash != string.Empty || owner.ProtectedTotpSecret != null || codes.Any())
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(owner => owner.SignInAtHouse, true)
                    .SetProperty(owner => owner.PasswordHash, string.Empty)
                    .SetProperty(owner => owner.ProtectedTotpSecret, (string?)null)
                    .SetProperty(owner => owner.TotpLastStep, (long?)null)
                    .SetProperty(owner => owner.TotpEnrolledUtc, (DateTime?)null),
                none);
        if (removed == 0)
        {
            return null;
        }

        await codes.ExecuteDeleteAsync(none);
        var passkeys = await PasskeyRemoval.RemoveAllAsync(
            context, session.CreatedUtc, session.AuthMethod, new SignInDevice(session.DevicePlatform, session.DeviceBrowser, session.CreatedIp));
        await RaiseAsync(context);
        return passkeys;
    }

    /// <summary>
    /// For a sign-in at the house that read the number while the owner still had a password here: whether the one raise since then is
    /// <see cref="RemoveOwnSignInAsync"/>. Each change raises by one, so one step from a row with a password to a row without is that removal
    /// and nothing else; signing out everywhere besides makes it two. Only inside a transaction that holds the lock.
    /// </summary>
    internal static Task<bool> OnlyOwnSignInRemovedSinceAsync(DbContext context, long verifiedCredentialVersion) =>
        context.Set<OwnerAccount>().AnyAsync(
            owner => owner.Id == SingleOwnerId.OwnerId && owner.SignInAtHouse && owner.PasswordHash == string.Empty
                && owner.CredentialVersion == verifiedCredentialVersion + 1,
            CancellationToken.None);

    /// <summary>Raises the number and deletes every waiting link code; connected apps stay. Only inside a transaction.</summary>
    internal static async Task RaiseAsync(DbContext context)
    {
        await context.Set<OwnerAccount>().Where(owner => owner.Id == SingleOwnerId.OwnerId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1), CancellationToken.None);
        await AppLinkLifecycle.EndWaitingCodesAsync(context);
    }
}
