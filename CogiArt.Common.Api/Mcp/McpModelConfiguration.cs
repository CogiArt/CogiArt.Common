// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// Maps the MCP access tokens to <c>mcp_access_token</c>: the hash as fixed-length <c>character(64)</c> with a unique index (the lookup
/// path of every request), and an index on the owner for the list and the active count.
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
            entity.HasIndex(token => token.OwnerId);
        });
    }
}
