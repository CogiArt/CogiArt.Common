// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// One row of the McpClient audit, in <c>mcp_client_call</c>: whose (the owner, so a row outlives its connection without becoming
/// visible to another owner), when, what (<see cref="Kind"/>), which connection (id, and its name at that
/// moment so the row outlives the connection), which tool and run, the outcome as its number, the policy in effect, how long it took,
/// how many bytes went out and came back, and keyed HMACs of the arguments and of the result. It never holds a token, an argument or a
/// result text.
/// </summary>
public class McpClientCall
{
    public long Id { get; set; }

    public int OwnerId { get; set; }

    public DateTime OccurredUtc { get; set; }

    public McpClientAuditKind Kind { get; set; }

    public Guid? ConnectionId { get; set; }

    [MaxLength(McpClientFieldLimits.NameLength)]
    public string ConnectionName { get; set; } = string.Empty;

    [MaxLength(McpClientFieldLimits.ToolNameLength)]
    public string? ToolName { get; set; }

    public Guid? RunId { get; set; }

    public short Outcome { get; set; }

    public McpClientToolPolicy? Policy { get; set; }

    public int DurationMs { get; set; }

    public int? RequestBytes { get; set; }

    public int? ResponseBytes { get; set; }

    [MaxLength(McpClientFieldLimits.HashLength)]
    public string? ArgumentsHmac { get; set; }

    [MaxLength(McpClientFieldLimits.HashLength)]
    public string? ResultHmac { get; set; }

    public override string ToString() => nameof(McpClientCall);
}
