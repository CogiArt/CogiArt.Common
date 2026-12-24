// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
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

    /// <summary>Raises the number and deletes every waiting link code; connected apps stay. Only inside a transaction.</summary>
    internal static async Task RaiseAsync(DbContext context)
    {
        await context.Set<OwnerAccount>().Where(owner => owner.Id == SingleOwnerId.OwnerId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(owner => owner.CredentialVersion, owner => owner.CredentialVersion + 1), CancellationToken.None);
        await AppLinkLifecycle.EndWaitingCodesAsync(context);
    }
}
