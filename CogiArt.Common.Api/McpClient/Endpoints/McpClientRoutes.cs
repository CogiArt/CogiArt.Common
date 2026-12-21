// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// The owner's routes of the McpClient area: settings, connections (add, change, address, token, delete, test, tool refresh, tools),
/// a tool's policy and the audit. Running a tool has no library route: that is the app's chat route.
/// </summary>
public static class McpClientRoutes
{
    public const string Settings = "api/mcp-client/settings";
    public const string Connections = "api/mcp-client/connections";
    public const string Connection = "api/mcp-client/connections/{connectionId:guid}";
    public const string Endpoint = "api/mcp-client/connections/{connectionId:guid}/endpoint";
    public const string Token = "api/mcp-client/connections/{connectionId:guid}/token";
    public const string Test = "api/mcp-client/connections/{connectionId:guid}/test";
    public const string Refresh = "api/mcp-client/connections/{connectionId:guid}/tools/refresh";
    public const string Tools = "api/mcp-client/connections/{connectionId:guid}/tools";
    public const string Policy = "api/mcp-client/tools/{toolId:guid}/policy";
    public const string Audit = "api/mcp-client/audit";
}
