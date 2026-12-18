// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.McpClient.Run;

/// <summary>
/// The state of one run, kept in memory by <see cref="McpClientRunRegistry"/>: its owner, end, the calls made, the last write (tool and
/// arguments HMAC) and the calls waiting for the owner. Changed only under <see cref="Gate"/>.
/// </summary>
internal sealed class McpClientRunState(Guid id, int ownerId, DateTime expiresUtc)
{
    public Guid Id { get; } = id;

    public int OwnerId { get; } = ownerId;

    public DateTime ExpiresUtc { get; } = expiresUtc;

    public object Gate { get; } = new();

    public int CallsUsed { get; set; }

    public (Guid ToolId, string ArgumentsHmac)? LastWrite { get; set; }

    public Dictionary<Guid, McpClientPendingState> Pending { get; } = [];

    public override string ToString() => nameof(McpClientRunState);
}
