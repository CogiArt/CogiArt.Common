// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// Answers the SDK's two tool requests from the app's registered tools.
/// </summary>
public sealed class McpToolDispatcher
{
    public ValueTask<ListToolsResult> ListToolsAsync(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new ListToolsResult { Tools = [] });

    public ValueTask<CallToolResult> CallToolAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new CallToolResult { IsError = true, Content = [] });
}
