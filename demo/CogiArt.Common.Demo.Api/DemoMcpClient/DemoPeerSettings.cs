// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.DemoMcpClient;

/// <summary>
/// The demo's stand-in for another app with an MCP server (Q14: its own host on its own loopback port, never the demo's own address):
/// where it listens, its route, the token it accepts, the scope it reports for that token and its tools. The token is a demo value from the configuration, like the fake
/// services' keys.
/// </summary>
public static class DemoPeerSettings
{
    public const string UrlKey = "Demo:McpClient:PeerUrl";
    public const string TokenKey = "Demo:McpClient:PeerToken";
    public const string DefaultUrl = "http://127.0.0.1:5182";
    public const string Route = "/mcp";
    public const string ServerName = "cogiart-common-demo-peer";
    public const string ServerVersion = "1.0.0";
    public const string TokenScope = "items";
    public const string ListToolName = "peer_list_items";
    public const string DraftToolName = "peer_create_draft";
    public const string BearerPrefix = "Bearer ";
    public const string SecretPurpose = "CogiArt.Common.Demo.McpClient.Tokens.v1";
}
