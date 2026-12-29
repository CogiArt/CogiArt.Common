// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>The setting in the house.</summary>
public interface IOwnerConversationRetentionStore
{
    /// <summary>The days in force and what waits; no row is the default.</summary>
    Task<ConversationRetentionView> ReadAsync(CancellationToken cancellationToken);

    /// <param name="days">One of the choices</param>
    /// <param name="proven">Whether the request may shorten: a shorter value deletes content for good</param>
    /// <param name="cancellationToken">Ends the wait for the database</param>
    Task<ConversationRetentionChange> SetAsync(int days, bool proven, CancellationToken cancellationToken);

    /// <summary>Drops a waiting shorter value; one that counts already stays.</summary>
    /// <returns>False when none was waiting; nothing was written then</returns>
    Task<bool> TakeBackAsync(CancellationToken cancellationToken);
}
