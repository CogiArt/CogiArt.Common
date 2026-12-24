// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// The tables of the McpClient area, their index and check names, and the lock statement that makes "count the owner's connections,
/// then add one" a single step.
/// </summary>
public static class McpClientTables
{
    public const string Connection = "mcp_client_connection";
    public const string Tool = "mcp_client_tool";
    public const string Call = "mcp_client_call";
    public const string AuditKey = "mcp_client_audit_key";
    public const string AppRefusal = "mcp_client_app_refusal";
    public const string OwnerKeyIndex = "ux_mcp_client_connection_owner_id_key";
    public const string ConnectionNameIndex = "ux_mcp_client_tool_connection_id_name";
    public const string CallTimeIndex = "ix_mcp_client_call_occurred_utc";
    public const string CallOwnerTimeIndex = "ix_mcp_client_call_owner_id_occurred_utc";
    public const string KeyCheckName = "ck_mcp_client_connection_key";
    public const string KeyCheck = "key ~ '^[a-z][a-z0-9]{0,11}$'";
    public const string LockSql = "LOCK TABLE mcp_client_connection IN SHARE ROW EXCLUSIVE MODE";
}
