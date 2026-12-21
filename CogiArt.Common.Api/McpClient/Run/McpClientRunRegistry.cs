// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The runs of the process (a singleton, in memory): a restart or a second instance of the app loses them, and a waiting call then
/// answers PendingNotFound. Expired runs are dropped when a run begins; an owner holds at most <see cref="MaxRunsPerOwner"/> runs, the
/// oldest is dropped first. A run of another owner is not found.
/// </summary>
internal sealed class McpClientRunRegistry
{
    internal const int MaxRunsPerOwner = 32;
    private readonly ConcurrentDictionary<Guid, McpClientRunState> _runs = new();

    internal McpClientRunState Begin(int ownerId, DateTime nowUtc, TimeSpan lifetime)
    {
        foreach (var expired in _runs.Values.Where(run => run.ExpiresUtc <= nowUtc))
        {
            _runs.TryRemove(expired.Id, out _);
        }

        foreach (var oldest in _runs.Values.Where(run => run.OwnerId == ownerId).OrderBy(run => run.ExpiresUtc).SkipLast(MaxRunsPerOwner - 1))
        {
            _runs.TryRemove(oldest.Id, out _);
        }

        foreach (var run in _runs.Values)
        {
            run.DropExpiredPending(nowUtc);
        }

        var state = new McpClientRunState(Guid.NewGuid(), ownerId, nowUtc + lifetime);
        _runs[state.Id] = state;
        return state;
    }

    internal McpClientRunState? Find(int ownerId, Guid runId, DateTime nowUtc)
    {
        if (!_runs.TryGetValue(runId, out var run) || run.OwnerId != ownerId || run.ExpiresUtc <= nowUtc)
        {
            return null;
        }

        run.DropExpiredPending(nowUtc);
        return run;
    }

    internal void Clear() => _runs.Clear();

    public override string ToString() => nameof(McpClientRunRegistry);
}
