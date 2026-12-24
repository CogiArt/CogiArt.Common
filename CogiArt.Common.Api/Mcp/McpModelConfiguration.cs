// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// Maps the MCP access tokens to <c>mcp_access_token</c>: the hash as fixed-length <c>character(64)</c> with a unique index (the lookup
/// path of every request), the hash of a waiting renewed secret likewise, at most one row per app a token was
/// issued for, and an index on the owner for the list and the active count; what the commands did to them to <c>mcp_app_token_event</c>.
/// </summary>
internal static class McpModelConfiguration
{
    private const string FixedHashType = "character(64)";

    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<McpAccessToken>(entity =>
        {
            entity.ToTable(McpTables.AccessToken);
            entity.Property(token => token.TokenHash).HasColumnType(FixedHashType);
            entity.HasIndex(token => token.TokenHash).IsUnique().HasDatabaseName(McpTables.TokenHashIndex);
            entity.Property(token => token.RenewalHash).HasColumnType(FixedHashType);
            entity.HasIndex(token => token.RenewalHash).IsUnique().HasDatabaseName(McpTables.RenewalHashIndex);
            entity.HasIndex(token => token.IssuedFor).IsUnique().HasDatabaseName(McpTables.IssuedForIndex);
            entity.HasIndex(token => token.OwnerId);
        });
        modelBuilder.Entity<McpAppTokenEvent>(entity =>
        {
            entity.ToTable(McpTables.AppTokenEvent);
            entity.HasIndex(entry => entry.OccurredUtc).HasDatabaseName(McpTables.AppTokenEventTimeIndex);
        });
    }
}
