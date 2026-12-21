// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// A tool of the app on the MCP route. Registered with <c>AddCogiArtCommonMcpTool&lt;T&gt;()</c> (scoped, so it may use the app's
/// database context); the library offers its descriptor and runs its calls, the app decides what it does and filters by
/// <see cref="McpToolCall.Caller"/> (owner, scope).
/// </summary>
public interface IKcMcpTool
{
    McpToolDescriptor Descriptor { get; }

    Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken);
}
