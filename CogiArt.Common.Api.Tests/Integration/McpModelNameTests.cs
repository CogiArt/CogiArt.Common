// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The MCP token table keeps the names of the reference app's table (<c>mcp_access_token</c>, unique index
/// <c>ux_mcp_access_token_token_hash</c> on a fixed-length hash) and adds <c>owner_id</c> (who created the token, indexed for the list
/// and the active count) and <c>scope</c> (app-defined, replacing the reference app's numeric visibility).
/// </summary>
[TestFixture]
public class McpModelNameTests
{
    [Test]
    public void Access_token_names_and_types()
    {
        var entity = Entity();
        var table = StoreObjectIdentifier.Table("mcp_access_token");

        entity.GetTableName().ShouldBe("mcp_access_token");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_mcp_access_token");
        Column(entity, nameof(McpAccessToken.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(McpAccessToken.OwnerId), table).ShouldBe(("owner_id", "integer", false));
        Column(entity, nameof(McpAccessToken.Label), table).ShouldBe(("label", "character varying(60)", false));
        Column(entity, nameof(McpAccessToken.TokenHash), table).ShouldBe(("token_hash", "character(64)", false));
        Column(entity, nameof(McpAccessToken.DisplaySuffix), table).ShouldBe(("display_suffix", "character varying(4)", false));
        Column(entity, nameof(McpAccessToken.Scope), table).ShouldBe(("scope", "character varying(50)", true));
        Column(entity, nameof(McpAccessToken.CreatedUtc), table).ShouldBe(("created_utc", "timestamp with time zone", false));
        Column(entity, nameof(McpAccessToken.ExpiresUtc), table).ShouldBe(("expires_utc", "timestamp with time zone", false));
        Column(entity, nameof(McpAccessToken.LastUsedUtc), table).ShouldBe(("last_used_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpAccessToken.RevokedUtc), table).ShouldBe(("revoked_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpAccessToken.IssuedFor), table).ShouldBe(("issued_for", "character varying(50)", true));
        Column(entity, nameof(McpAccessToken.RenewedUtc), table).ShouldBe(("renewed_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpAccessToken.RenewalHash), table).ShouldBe(("renewal_hash", "character(64)", true));
        Column(entity, nameof(McpAccessToken.RenewalSuffix), table).ShouldBe(("renewal_suffix", "character varying(4)", true));
        Column(entity, nameof(McpAccessToken.RenewalExpiresUtc), table).ShouldBe(("renewal_expires_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpAccessToken.RenewalSetUtc), table).ShouldBe(("renewal_set_utc", "timestamp with time zone", true));    }

    [Test]
    public void The_hash_is_unique_and_the_owner_is_indexed()
    {
        var indexes = Entity().GetIndexes().ToDictionary(index => index.GetDatabaseName()!);

        indexes.Keys.ShouldBe(["ux_mcp_access_token_token_hash", "ux_mcp_access_token_renewal_hash", "ux_mcp_access_token_issued_for", "ix_mcp_access_token_owner_id"], ignoreOrder: true);
        indexes["ux_mcp_access_token_token_hash"].IsUnique.ShouldBeTrue();
        indexes["ux_mcp_access_token_renewal_hash"].IsUnique.ShouldBeTrue();
        indexes["ux_mcp_access_token_issued_for"].IsUnique.ShouldBeTrue();
        indexes["ix_mcp_access_token_owner_id"].IsUnique.ShouldBeFalse();
    }

    [Test]
    public void The_id_is_generated_by_the_client_side_value_generator_and_nothing_has_a_default()
    {
        var entity = Entity();

        entity.FindProperty(nameof(McpAccessToken.Id))!.ValueGenerated.ShouldBe(ValueGenerated.OnAdd);
        entity.GetProperties().Where(property => property.TryGetDefaultValue(out _)).ShouldBeEmpty();
        entity.GetForeignKeys().ShouldBeEmpty();
    }

    [Test]
    public void The_narrow_test_context_has_no_mcp_table()
    {
        using var context = TestDatabase.CreateContext();

        context.Model.FindEntityType(typeof(McpAccessToken)).ShouldBeNull();
    }

    private static IEntityType Entity()
    {
        using var context = TestDatabase.CreateMcpContext();
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(McpAccessToken)).ShouldNotBeNull();
    }

    private static (string Name, string Type, bool Nullable) Column(IEntityType entity, string property, StoreObjectIdentifier table)
    {
        var column = entity.FindProperty(property).ShouldNotBeNull();
        return (column.GetColumnName(table)!, column.GetColumnType(), column.IsColumnNullable(table));
    }
}
