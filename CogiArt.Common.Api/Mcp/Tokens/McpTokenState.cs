// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Where an MCP access token stands: usable, past its expiry, or revoked (a revocation wins over the expiry).
/// </summary>
public enum McpTokenState
{
    Active = 0,
    Expired = 1,
    Revoked = 2,
}
