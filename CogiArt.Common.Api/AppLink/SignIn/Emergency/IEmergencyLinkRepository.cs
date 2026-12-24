// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>Stores the emergency links, whoever keeps the sessions.</summary>
public interface IEmergencyLinkRepository
{
    /// <summary>False when the database is of a version before the table.</summary>
    Task<bool> IsReadyAsync(CancellationToken cancellationToken);

    /// <summary>Stores a new link, invalidates every open one and has the creation logged. No session ends.</summary>
    Task AddAsync(EmergencyLink link);

    /// <summary>Invalidates every open link and ends the session of a used one, also of one invalidated before, so that a run repeated after
    /// a stop leaves no session alive.</summary>
    /// <returns>How many links and sessions ended</returns>
    Task<int> RevokeAllAsync(DateTime nowUtc);

    /// <summary>The uses the owner has not confirmed yet, oldest first.</summary>
    Task<List<EmergencyLink>> ListUnseenAsync(CancellationToken cancellationToken);

    /// <returns>False when there is no such unseen use</returns>
    Task<bool> MarkSeenAsync(Guid id, DateTime seenUtc);

    /// <summary>Deletes what is no longer needed; a use the owner has not seen never is.</summary>
    Task TidyAsync(DateTime nowUtc);
}
