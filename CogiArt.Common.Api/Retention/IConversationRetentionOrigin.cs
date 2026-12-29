// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>Where this app's value comes from: its own table in the house, the kept row and the house in a following app.</summary>
internal interface IConversationRetentionOrigin
{
    /// <summary>The last valid value this app stored. A read that cannot be completed must throw.</summary>
    Task<ConversationRetentionState> ReadStoredAsync(CancellationToken cancellationToken);

    /// <summary>Stores what became due or void without a new answer.</summary>
    /// <returns>The value that counts from now on when a waiting one became due, else null</returns>
    Task<ConversationRetentionState?> SettleAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Asks anew. A question that fails throws; an answer without a value, and no one to ask, are not failures.
    /// </summary>
    /// <returns>What to hold and keep; null when there is nothing to change</returns>
    Task<ConversationRetentionState?> AskAsync(CancellationToken cancellationToken);

    /// <summary>The part of an answer of <see cref="AskAsync"/> that is held in memory.</summary>
    ConversationRetentionState Held(ConversationRetentionState asked);

    /// <summary>Stores an answer of <see cref="AskAsync"/>.</summary>
    Task KeepAsync(ConversationRetentionState state, CancellationToken cancellationToken);
}
