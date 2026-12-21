// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// The derived state of a tool and the policy in effect: a tool runs only in state <see cref="McpClientToolState.Accepted"/> on an
/// enabled connection whose server still has the name the owner accepted it under; in every other case the effective policy is
/// <see cref="McpClientToolPolicy.Off"/>, whatever is stored.
/// </summary>
public static class McpClientToolStates
{
    /// <param name="tool">The stored tool</param>
    public static McpClientToolState Of(McpClientTool tool) => tool switch
    {
        { UnusableReason: not null } => McpClientToolState.Unusable,
        { GoneUtc: not null } => McpClientToolState.Gone,
        { AcceptedFingerprint: null } => McpClientToolState.New,
        _ when !string.Equals(tool.AcceptedFingerprint, tool.SeenFingerprint, StringComparison.Ordinal) => McpClientToolState.Changed,
        _ => McpClientToolState.Accepted,
    };

    /// <param name="tool">The stored tool</param>
    /// <param name="connection">Its connection</param>
    public static McpClientToolPolicy Effective(McpClientTool tool, McpClientConnection connection) =>
        Of(tool) == McpClientToolState.Accepted && connection.Enabled && !ServerChanged(connection) ? tool.Policy : McpClientToolPolicy.Off;

    /// <param name="connection">A connection</param>
    /// <returns>True when tools were accepted under another server name than the one seen at the last check</returns>
    public static bool ServerChanged(McpClientConnection connection) =>
        connection.AcceptedServerName is not null && !string.Equals(connection.AcceptedServerName, connection.ServerName, StringComparison.Ordinal);

    /// <param name="tool">The stored tool</param>
    /// <returns>True when the accepted snapshot says the tool only reads and destroys nothing (the only tools that may be Allowed)</returns>
    public static bool MayBeAllowed(McpClientTool tool) => tool.ReadOnlyHint == true && tool.DestructiveHint != true;
}
