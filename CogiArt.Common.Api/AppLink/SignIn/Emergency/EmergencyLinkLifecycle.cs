// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// What ends emergency links and their session, for the callers that do it inside a transaction of their own. Each of them holds the lock
/// of the owner row, as the use of a link does, so either the use comes first and is ended, or it finds its link invalid.
/// </summary>
internal static class EmergencyLinkLifecycle
{
    /// <summary>Whether the app's model has the table; without it there is nothing to end.</summary>
    internal static bool IsMapped(DbContext context) => context.Model.FindEntityType(typeof(EmergencyLink)) is not null;

    internal static async Task LockOwnerAsync(DbContext context) =>
        await context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, SingleOwnerId.OwnerId).ToListAsync(CancellationToken.None);

    /// <summary>Ends the session of a link and invalidates every open one.</summary>
    /// <returns>How many links and sessions ended</returns>
    internal static async Task<int> EndAllAsync(DbContext context, DateTime nowUtc) =>
        IsMapped(context) ? await EndSessionsAsync(context, nowUtc) + await InvalidateOpenAsync(context, nowUtc) : 0;

    internal static Task<int> EndSessionsAsync(DbContext context, DateTime nowUtc) =>
        // Every row that is not revoked, not only the active ones: after the clock was turned back an ended one would count again.
        context.Set<OwnerSession>()
            .Where(session => session.RevokedUtc == null && session.AuthMethod == OwnerAuthMethod.EmergencyLink)
            .ExecuteUpdateAsync(set => set.SetProperty(session => session.RevokedUtc, nowUtc), CancellationToken.None);

    /// <param name="context">The app's database context</param>
    /// <param name="nowUtc">The moment written into the rows</param>
    /// <param name="createdUntilUtc">Only links created up to this moment; null for every open link</param>
    internal static Task<int> InvalidateOpenAsync(DbContext context, DateTime nowUtc, DateTime? createdUntilUtc = null) =>
        context.Set<EmergencyLink>()
            .Where(link => link.UsedUtc == null && link.InvalidatedUtc == null && (createdUntilUtc == null || link.CreatedUtc <= createdUntilUtc))
            .ExecuteUpdateAsync(set => set.SetProperty(link => link.InvalidatedUtc, nowUtc), CancellationToken.None);
}
