// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// How long conversations live now. A null answer means the stored value was not read yet: nothing is expired and nothing may be
/// deleted.
/// </summary>
public interface IConversationRetention
{
    /// <summary>The days in force, for texts and pages.</summary>
    int? Days { get; }

    /// <summary>The newest last message a conversation can have and be gone, for reads and in-memory pruning.</summary>
    /// <param name="nowUtc">The moment asked about</param>
    DateTime? ExpiredAtOrBefore(DateTime nowUtc);

    /// <summary>
    /// The same for a deletion run: asks the house anew within a few seconds first and keeps the last valid value when that is not
    /// possible.
    /// </summary>
    /// <param name="nowUtc">The moment asked about</param>
    /// <param name="cancellationToken">Cancels</param>
    Task<DateTime?> ExpiredAtOrBeforeFreshAsync(DateTime nowUtc, CancellationToken cancellationToken);
}
