// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Store;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// Maps the McpClient area: <c>mcp_client_connection</c> with the key unique per owner and checked for its shape; <c>mcp_client_tool</c>
/// with the name unique per connection, schemas as <c>jsonb</c>, fingerprints as <c>character(64)</c>, deleted with its connection;
/// <c>mcp_client_call</c> (audit) with fixed-length HMACs, the time indexed and the connection set to null when it is deleted (the row
/// keeps the name); <c>mcp_client_audit_key</c> with its single row; <c>mcp_client_app_refusal</c>
/// with one row per owner and app.
/// </summary>
internal static class McpClientModelConfiguration
{
    private const string FixedHashType = "character(64)";
    private const string JsonType = "jsonb";

    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<McpClientConnection>(entity =>
        {
            entity.ToTable(McpClientTables.Connection, table => table.HasCheckConstraint(McpClientTables.KeyCheckName, McpClientTables.KeyCheck));
            entity.HasIndex(connection => new { connection.OwnerId, connection.Key }).IsUnique().HasDatabaseName(McpClientTables.OwnerKeyIndex);
            entity.Property(connection => connection.EndpointVersion).IsConcurrencyToken();
        });
        modelBuilder.Entity<McpClientTool>(entity =>
        {
            entity.ToTable(McpClientTables.Tool);
            entity.Property(tool => tool.InputSchema).HasColumnType(JsonType);
            entity.Property(tool => tool.AcceptedInputSchema).HasColumnType(JsonType);
            entity.Property(tool => tool.SeenFingerprint).HasColumnType(FixedHashType);
            entity.Property(tool => tool.AcceptedFingerprint).HasColumnType(FixedHashType);
            entity.HasIndex(tool => new { tool.ConnectionId, tool.Name }).IsUnique().HasDatabaseName(McpClientTables.ConnectionNameIndex);
            entity.HasOne<McpClientConnection>().WithMany().HasForeignKey(tool => tool.ConnectionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<McpClientCall>(entity =>
        {
            entity.ToTable(McpClientTables.Call);
            entity.Property(call => call.ArgumentsHmac).HasColumnType(FixedHashType);
            entity.Property(call => call.ResultHmac).HasColumnType(FixedHashType);
            entity.HasIndex(call => call.OccurredUtc).HasDatabaseName(McpClientTables.CallTimeIndex);
            entity.HasIndex(call => new { call.OwnerId, call.OccurredUtc }).HasDatabaseName(McpClientTables.CallOwnerTimeIndex);
            entity.HasOne<McpClientConnection>().WithMany().HasForeignKey(call => call.ConnectionId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<McpClientAppRefusal>(entity =>
        {
            entity.ToTable(McpClientTables.AppRefusal);
            entity.HasKey(refusal => new { refusal.OwnerId, refusal.App });
        });
        modelBuilder.Entity<McpClientAuditKey>(entity =>
        {
            entity.ToTable(McpClientTables.AuditKey);
            entity.Property(key => key.Id).ValueGeneratedNever();
        });
    }
}
