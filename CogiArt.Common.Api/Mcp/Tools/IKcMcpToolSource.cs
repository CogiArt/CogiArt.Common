// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// A set of app tools that is only known when the app's services exist (for example one tool per entry of a catalogue the app builds
/// from its own registrations). Registered with <c>AddCogiArtCommonMcpToolSource&lt;T&gt;()</c> (scoped); its tools are offered, called
/// and checked at start exactly like tools registered one by one with <c>AddCogiArtCommonMcpTool&lt;T&gt;()</c>. The list should be the
/// same for every scope of one process; the dispatcher checks it again on every request and offers no tool at all when it breaks
/// <see cref="McpToolRules"/> (names, hints, scopes, duplicates). It is read once per MCP request, so it must be cheap (the app keeps it).
/// </summary>
public interface IKcMcpToolSource
{
    /// <summary>The tools of this source, in the order they are listed.</summary>
    IReadOnlyList<IKcMcpTool> Tools { get; }
}
