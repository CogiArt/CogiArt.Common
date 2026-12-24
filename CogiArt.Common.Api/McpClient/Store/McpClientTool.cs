// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// One tool a connection's server listed, in <c>mcp_client_tool</c>: what was seen at the last refresh (title, description, input
/// schema, the four hints, null when not sent, and the fingerprint over all of it) and the snapshot the owner accepted (fingerprint,
/// title, description, schema), the owner's policy, when it was first and last seen, accepted, and when the server stopped listing it.
/// A tool whose seen fingerprint differs from the accepted one never runs.
/// </summary>
public class McpClientTool
{
    public Guid Id { get; set; }

    public Guid ConnectionId { get; set; }

    [MaxLength(McpClientFieldLimits.ToolNameLength)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(McpClientFieldLimits.ToolTitleLength)]
    public string? Title { get; set; }

    [MaxLength(McpClientFieldLimits.ToolDescriptionLength)]
    public string Description { get; set; } = string.Empty;

    public string InputSchema { get; set; } = string.Empty;

    public bool? ReadOnlyHint { get; set; }

    public bool? DestructiveHint { get; set; }

    public bool? IdempotentHint { get; set; }

    public bool? OpenWorldHint { get; set; }

    [MaxLength(McpClientFieldLimits.HashLength)]
    public string SeenFingerprint { get; set; } = string.Empty;

    [MaxLength(McpClientFieldLimits.HashLength)]
    public string? AcceptedFingerprint { get; set; }

    [MaxLength(McpClientFieldLimits.ToolTitleLength)]
    public string? AcceptedTitle { get; set; }

    [MaxLength(McpClientFieldLimits.ToolDescriptionLength)]
    public string? AcceptedDescription { get; set; }

    public string? AcceptedInputSchema { get; set; }

    public bool? AcceptedReadOnlyHint { get; set; }

    public McpClientToolPolicy Policy { get; set; }

    public McpClientToolUnusableReason? UnusableReason { get; set; }

    public DateTime FirstSeenUtc { get; set; }

    public DateTime LastSeenUtc { get; set; }

    public DateTime? AcceptedUtc { get; set; }

    public DateTime? GoneUtc { get; set; }

    /// <summary>Set while the tool is read from the server: its title or description held characters that were taken out. Not stored.</summary>
    [NotMapped]
    public bool HadHiddenCharacters { get; set; }

    public override string ToString() => nameof(McpClientTool);
}
