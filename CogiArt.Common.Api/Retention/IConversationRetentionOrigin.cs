// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>Where this app's value comes from: its own table in the house, the kept row and the house in a linked app.</summary>
internal interface IConversationRetentionOrigin
{
    /// <summary>The last valid value this app stored. A read that cannot be completed must throw.</summary>
    Task<ConversationRetentionState> ReadStoredAsync(CancellationToken cancellationToken);

    /// <returns>A valid value asked anew; null when there is none to be had</returns>
    Task<ConversationRetentionState?> AskAsync(CancellationToken cancellationToken);

    /// <summary>Stores an answer of <see cref="AskAsync"/>.</summary>
    Task KeepAsync(ConversationRetentionState state, CancellationToken cancellationToken);
}
