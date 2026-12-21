// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// The claims of a principal signed in by an MCP token.
/// </summary>
public static class McpClaimTypes
{
    public const string TokenId = "cogiart-common:mcp:token-id";
    public const string OwnerId = "cogiart-common:mcp:owner-id";
    public const string Scope = "cogiart-common:mcp:scope";
    public const string TokenIdFormat = "D";
}
