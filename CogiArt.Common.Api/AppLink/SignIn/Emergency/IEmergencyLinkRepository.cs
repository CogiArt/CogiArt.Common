// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>Stores the emergency links. Every call that writes is one transaction under the lock of the owner row, which it never changes.</summary>
public interface IEmergencyLinkRepository
{
    /// <summary>False when the database is of a version before the table.</summary>
    Task<bool> IsReadyAsync(CancellationToken cancellationToken);

    /// <summary>Stores a new link, invalidates every open one and writes the creation to the sign-in log. No session ends.</summary>
    Task AddAsync(EmergencyLink link);

    /// <summary>
    /// Uses the link and opens its session: the earlier emergency session ends, and the sign-in log gets its entry. When a step fails,
    /// none counts and the link can still be used.
    /// </summary>
    /// <param name="valueHash">The hash of the presented value</param>
    /// <param name="session">The session to open</param>
    /// <param name="atHouseBySetting">The app's setting says that the owner signs in at the house</param>
    /// <returns>False when no open link has this hash or the owner does not sign in at the house</returns>
    Task<bool> UseAsync(string valueHash, OwnerSession session, bool atHouseBySetting);

    /// <summary>Invalidates every open link and ends the session of a used one.</summary>
    /// <returns>How many links and sessions ended</returns>
    Task<int> RevokeAllAsync(DateTime nowUtc);

    /// <summary>The uses the owner has not confirmed yet, oldest first.</summary>
    Task<List<EmergencyLink>> ListUnseenAsync(CancellationToken cancellationToken);

    /// <returns>False when there is no such unseen use</returns>
    Task<bool> MarkSeenAsync(Guid id, DateTime seenUtc);

    /// <summary>Deletes what is no longer needed; a use the owner has not seen never is.</summary>
    Task TidyAsync(DateTime nowUtc);
}
