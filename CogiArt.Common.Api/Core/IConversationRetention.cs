// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// How long conversations live now. A null answer means it is not known: nothing is expired and nothing may be deleted. Only
/// <see cref="ExpiredAtOrBeforeFreshAsync"/> says what may be removed.
/// </summary>
public interface IConversationRetention
{
    /// <summary>The days in force, for texts and pages.</summary>
    int? Days { get; }

    /// <summary>The newest last message a conversation can have and be gone, for hiding only: nothing is removed by it.</summary>
    /// <param name="nowUtc">The moment asked about</param>
    DateTime? ExpiredAtOrBefore(DateTime nowUtc);

    /// <summary>
    /// The same for whatever removes anything: asks the house anew within a few seconds first. While the house cannot be heard, it
    /// answers by the longest choice.
    /// </summary>
    /// <param name="nowUtc">The moment asked about</param>
    /// <param name="cancellationToken">Cancels</param>
    Task<DateTime?> ExpiredAtOrBeforeFreshAsync(DateTime nowUtc, CancellationToken cancellationToken);
}
