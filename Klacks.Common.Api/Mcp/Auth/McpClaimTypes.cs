// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp.Auth;

/// <summary>
/// The claims of a principal signed in by an MCP token.
/// </summary>
public static class McpClaimTypes
{
    public const string TokenId = "klacks-common:mcp:token-id";
    public const string OwnerId = "klacks-common:mcp:owner-id";
    public const string Scope = "klacks-common:mcp:scope";
    public const string TokenIdFormat = "D";
}
