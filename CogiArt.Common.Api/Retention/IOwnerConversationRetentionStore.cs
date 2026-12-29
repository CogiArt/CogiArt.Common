// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>The setting in the house.</summary>
public interface IOwnerConversationRetentionStore
{
    /// <summary>The days in force and what waits; no row is the default.</summary>
    Task<ConversationRetentionView> ReadAsync(CancellationToken cancellationToken);

    /// <returns>
    /// Stored: false, and nothing stored, when the value is none of the choices. ShorterStartedToWait: a shorter value waits now
    /// that did not wait before
    /// </returns>
    Task<(bool Stored, bool ShorterStartedToWait)> SetAsync(int days, CancellationToken cancellationToken);

    /// <summary>Drops a waiting shorter value; one that counts already stays.</summary>
    /// <returns>False when none was waiting; nothing was written then</returns>
    Task<bool> TakeBackAsync(CancellationToken cancellationToken);
}
