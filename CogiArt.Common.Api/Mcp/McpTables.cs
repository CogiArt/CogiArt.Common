// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// The table of the MCP area and the name of its unique hash index (the name the reference app already uses), plus the lock statement
/// that makes "count the active tokens, then add one" a single step.
/// </summary>
public static class McpTables
{
    public const string AccessToken = "mcp_access_token";
    public const string AppTokenEvent = "mcp_app_token_event";
    public const string AppTokenEventTimeIndex = "ix_mcp_app_token_event_occurred_utc";
    public const string TokenHashIndex = "ux_mcp_access_token_token_hash";
    public const string RenewalHashIndex = "ux_mcp_access_token_renewal_hash";
    public const string IssuedForIndex = "ux_mcp_access_token_issued_for";
    public const string LockSql = "LOCK TABLE mcp_access_token IN SHARE ROW EXCLUSIVE MODE";
}
