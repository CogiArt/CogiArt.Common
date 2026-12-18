// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp.Auth;

/// <summary>
/// The names of the MCP token sign-in: its own authentication scheme (never the app's default; it signs in only on the MCP route) and the
/// policy that accepts only that scheme and an authenticated principal.
/// </summary>
public static class KcMcpAuthentication
{
    public const string SchemeName = "KlacksCommonMcpToken";
    public const string PolicyName = "KlacksCommonMcpTokenPolicy";
    public const string BearerScheme = "Bearer";
    public const string NoStore = "no-store";
}
