// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.OwnerNotices;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>What was marked as seen for the owner.</summary>
internal sealed class FakeOwnerNoticeStore : IOwnerNoticeStore
{
    internal List<Guid> Seen { get; } = [];

    public Task<OwnerNoticesAnswer> ReadOpenAsync(int count, CancellationToken cancellationToken) =>
        Task.FromResult(new OwnerNoticesAnswer([], 0, null));

    public Task MarkSeenAsync(IReadOnlyCollection<Guid> ids)
    {
        Seen.AddRange(ids);
        return Task.CompletedTask;
    }
}
