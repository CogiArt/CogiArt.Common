// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// The owner's routes of the MCP area (token management and the settings the card shows). The MCP route itself is
/// <see cref="KcMcpOptions.Route"/>.
/// </summary>
public static class McpRoutes
{
    public const string Tokens = "api/mcp/tokens";
    public const string Token = Tokens + "/{tokenId:guid}";
    public const string Settings = "api/mcp/settings";
}
