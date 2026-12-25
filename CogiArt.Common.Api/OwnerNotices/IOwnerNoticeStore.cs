// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>What the owner's page reads and marks.</summary>
public interface IOwnerNoticeStore
{
    /// <param name="count">How many of the newest open notices to read</param>
    /// <param name="cancellationToken">Cancels the work</param>
    Task<OwnerNoticesAnswer> ReadOpenAsync(int count, CancellationToken cancellationToken);

    /// <param name="ids">The notices the owner has seen</param>
    Task MarkSeenAsync(IReadOnlyCollection<Guid> ids);
}
