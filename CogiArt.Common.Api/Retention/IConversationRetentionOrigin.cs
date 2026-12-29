// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>Where this app's value comes from: its own table in the house, the kept row and the house in a following app.</summary>
internal interface IConversationRetentionOrigin
{
    /// <summary>The last valid value this app stored. A read that cannot be completed must throw.</summary>
    Task<ConversationRetentionState> ReadStoredAsync(CancellationToken cancellationToken);

    /// <summary>Asks anew and stores what the answer changes.</summary>
    /// <param name="heldDays">The value held in memory, null when none</param>
    /// <param name="cancellationToken">Cancels</param>
    Task<ConversationRetentionRun> AskAsync(int? heldDays, CancellationToken cancellationToken);
}
