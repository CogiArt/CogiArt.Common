// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The state of one run, kept in memory by <see cref="McpClientRunRegistry"/>: its owner, end, the calls made, every write (tool and
/// arguments HMAC) and the calls waiting for the owner. Changed only under <see cref="Gate"/>.
/// </summary>
internal sealed class McpClientRunState(Guid id, int ownerId, DateTime expiresUtc)
{
    public Guid Id { get; } = id;

    public int OwnerId { get; } = ownerId;

    public DateTime ExpiresUtc { get; } = expiresUtc;

    public object Gate { get; } = new();

    public int CallsUsed { get; set; }

    /// <summary>Set once, never taken back.</summary>
    public bool ForeignContent { get; set; }

    /// <summary>Questions about jobs sent by this run, all jobs together.</summary>
    public int PollsUsed { get; set; }

    /// <summary>Per connection, the job its last result named as still running.</summary>
    public Dictionary<Guid, McpClientJob> Jobs { get; } = [];

    public HashSet<(Guid ToolId, string ArgumentsHmac)> Writes { get; } = [];

    public Dictionary<Guid, McpClientPendingState> Pending { get; } = [];

    /// <summary>Drops the waiting calls whose time ran out.</summary>
    /// <param name="nowUtc">The current time</param>
    public void DropExpiredPending(DateTime nowUtc)
    {
        lock (Gate)
        {
            foreach (var expired in Pending.Values.Where(waiting => waiting.ExpiresUtc <= nowUtc).ToList())
            {
                Pending.Remove(expired.Id);
            }
        }
    }

    public override string ToString() => nameof(McpClientRunState);
}
