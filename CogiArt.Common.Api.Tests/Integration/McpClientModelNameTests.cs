// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The McpClient tables: connections with the key unique per owner and checked for its shape, the protected token and only its last
/// four characters; tools unique per connection with <c>jsonb</c> schemas and fixed-length fingerprints, deleted with their connection;
/// the audit with fixed-length HMACs, the time indexed and the connection set to null on delete; the single audit key row. In the
/// database a connection delete cascades to its tools and keeps its audit rows. The model check knows the four tables.
/// </summary>
[TestFixture]
public class McpClientModelNameTests
{
    [Test]
    public void Connection_names_and_types()
    {
        var entity = Entity<McpClientConnection>();
        var table = StoreObjectIdentifier.Table("mcp_client_connection");

        entity.GetTableName().ShouldBe("mcp_client_connection");
        Column(entity, nameof(McpClientConnection.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(McpClientConnection.OwnerId), table).ShouldBe(("owner_id", "integer", false));
        Column(entity, nameof(McpClientConnection.Key), table).ShouldBe(("key", "character varying(12)", false));
        Column(entity, nameof(McpClientConnection.Name), table).ShouldBe(("name", "character varying(60)", false));
        Column(entity, nameof(McpClientConnection.BaseUrl), table).ShouldBe(("base_url", "character varying(400)", false));
        Column(entity, nameof(McpClientConnection.TokenProtected), table).ShouldBe(("token_protected", "text", false));
        Column(entity, nameof(McpClientConnection.DisplaySuffix), table).ShouldBe(("display_suffix", "character varying(4)", false));
        Column(entity, nameof(McpClientConnection.TokenExpiresUtc), table).ShouldBe(("token_expires_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpClientConnection.RemoteTokenId), table).ShouldBe(("remote_token_id", "uuid", true));
        Column(entity, nameof(McpClientConnection.SetupTokenSetUtc), table).ShouldBe(("setup_token_set_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpClientConnection.SetupBaseUrl), table).ShouldBe(("setup_base_url", "character varying(400)", true));
        Column(entity, nameof(McpClientConnection.TokenRenewedUtc), table).ShouldBe(("token_renewed_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpClientConnection.TokenRenewalFailedUtc), table).ShouldBe(("token_renewal_failed_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpClientConnection.PreviousTokenProtected), table).ShouldBe(("previous_token_protected", "text", true));
        Column(entity, nameof(McpClientConnection.PreviousDisplaySuffix), table).ShouldBe(("previous_display_suffix", "character varying(4)", true));
        Column(entity, nameof(McpClientConnection.PreviousTokenExpiresUtc), table).ShouldBe(("previous_token_expires_utc", "timestamp with time zone", true));
        Column(entity, nameof(McpClientConnection.Enabled), table).ShouldBe(("enabled", "boolean", false));
        Column(entity, nameof(McpClientConnection.ServerName), table).ShouldBe(("server_name", "character varying(100)", true));
        Column(entity, nameof(McpClientConnection.AcceptedServerName), table).ShouldBe(("accepted_server_name", "character varying(100)", true));
        Column(entity, nameof(McpClientConnection.AcceptedServerVersion), table).ShouldBe(("accepted_server_version", "character varying(50)", true));
        Column(entity, nameof(McpClientConnection.LastStatus), table).ShouldBe(("last_status", "smallint", false));
        entity.GetIndexes().Single().GetDatabaseName().ShouldBe("ux_mcp_client_connection_owner_id_key");
        entity.GetIndexes().Single().IsUnique.ShouldBeTrue();
        entity.GetCheckConstraints().Single().Name.ShouldBe("ck_mcp_client_connection_key");
    }

    [Test]
    public void Tool_names_and_types()
    {
        var entity = Entity<McpClientTool>();
        var table = StoreObjectIdentifier.Table("mcp_client_tool");

        Column(entity, nameof(McpClientTool.Name), table).ShouldBe(("name", "character varying(128)", false));
        Column(entity, nameof(McpClientTool.Description), table).ShouldBe(("description", "character varying(10000)", false));
        Column(entity, nameof(McpClientTool.InputSchema), table).ShouldBe(("input_schema", "jsonb", false));
        Column(entity, nameof(McpClientTool.AcceptedInputSchema), table).ShouldBe(("accepted_input_schema", "jsonb", true));
        Column(entity, nameof(McpClientTool.ReadOnlyHint), table).ShouldBe(("read_only_hint", "boolean", true));
        Column(entity, nameof(McpClientTool.SeenFingerprint), table).ShouldBe(("seen_fingerprint", "character(64)", false));
        Column(entity, nameof(McpClientTool.AcceptedFingerprint), table).ShouldBe(("accepted_fingerprint", "character(64)", true));
        Column(entity, nameof(McpClientTool.Policy), table).ShouldBe(("policy", "smallint", false));
        Column(entity, nameof(McpClientTool.UnusableReason), table).ShouldBe(("unusable_reason", "smallint", true));
        entity.GetIndexes().Single(index => index.IsUnique).GetDatabaseName().ShouldBe("ux_mcp_client_tool_connection_id_name");
        entity.GetForeignKeys().Single().DeleteBehavior.ShouldBe(DeleteBehavior.Cascade);
    }

    [Test]
    public void Audit_names_and_types()
    {
        var entity = Entity<McpClientCall>();
        var table = StoreObjectIdentifier.Table("mcp_client_call");

        Column(entity, nameof(McpClientCall.Id), table).ShouldBe(("id", "bigint", false));
        Column(entity, nameof(McpClientCall.OwnerId), table).ShouldBe(("owner_id", "integer", false));
        entity.GetIndexes().Single(index => index.GetDatabaseName() == "ix_mcp_client_call_owner_id_occurred_utc").ShouldNotBeNull();
        Column(entity, nameof(McpClientCall.Kind), table).ShouldBe(("kind", "smallint", false));
        Column(entity, nameof(McpClientCall.ConnectionName), table).ShouldBe(("connection_name", "character varying(60)", false));
        Column(entity, nameof(McpClientCall.Outcome), table).ShouldBe(("outcome", "smallint", false));
        Column(entity, nameof(McpClientCall.ArgumentsHmac), table).ShouldBe(("arguments_hmac", "character(64)", true));
        Column(entity, nameof(McpClientCall.ResultHmac), table).ShouldBe(("result_hmac", "character(64)", true));
        entity.GetIndexes().Single(index => !index.IsUnique && index.GetDatabaseName() == "ix_mcp_client_call_occurred_utc").ShouldNotBeNull();
        entity.GetForeignKeys().Single().DeleteBehavior.ShouldBe(DeleteBehavior.SetNull);
        Column(Entity<McpClientAuditKey>(), nameof(McpClientAuditKey.Id), StoreObjectIdentifier.Table("mcp_client_audit_key"))
            .ShouldBe(("id", "smallint", false));
    }

    [Test]
    public async Task Deleting_a_connection_deletes_its_tools_and_keeps_its_audit()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateMcpClientContext();
        var connection = new McpClientConnection
        {
            Id = Guid.NewGuid(), OwnerId = 1, Key = "peer", Name = "Peer", BaseUrl = "http://127.0.0.1:1/mcp", TokenProtected = "x",
            DisplaySuffix = "abcd", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, TokenSetUtc = DateTime.UtcNow,
        };
        context.Add(connection);
        context.Add(new McpClientTool
        {
            Id = Guid.NewGuid(), ConnectionId = connection.Id, Name = "t", InputSchema = "{}", SeenFingerprint = new string('a', 64),
            FirstSeenUtc = DateTime.UtcNow, LastSeenUtc = DateTime.UtcNow,
        });
        context.Add(new McpClientCall { OwnerId = 1, OccurredUtc = DateTime.UtcNow, ConnectionId = connection.Id, ConnectionName = "Peer" });
        await context.SaveChangesAsync();

        await context.Set<McpClientConnection>().Where(row => row.Id == connection.Id).ExecuteDeleteAsync();

        (await context.Set<McpClientTool>().CountAsync()).ShouldBe(0);
        var audit = await context.Set<McpClientCall>().AsNoTracking().SingleAsync();
        audit.ConnectionId.ShouldBeNull();
        audit.ConnectionName.ShouldBe("Peer");
    }

    [Test]
    public async Task A_key_outside_its_shape_is_refused_by_the_database()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateMcpClientContext();
        context.Add(new McpClientConnection
        {
            Id = Guid.NewGuid(), OwnerId = 1, Key = "Bad-Key", Name = "Peer", BaseUrl = "http://127.0.0.1:1/mcp", TokenProtected = "x",
            DisplaySuffix = "abcd",
        });

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Test]
    public void The_model_check_knows_the_mcp_client_tables()
    {
        using var with = TestDatabase.CreateMcpClientContext();
        using var without = new AuthOnlyTestDbContext(
            new DbContextOptionsBuilder<AuthOnlyTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

        CogiArtCommonModelCheck.Mismatches(with.Model, false, false, authEnabled: true, mcpClientEnabled: true).ShouldBeEmpty();
        CogiArtCommonModelCheck.Mismatches(with.Model, false, false, authEnabled: true, mcpClientEnabled: false)
            .ShouldBe([CogiArtCommonModelCheck.McpClientTablesWithoutAreaMessage]);
        CogiArtCommonModelCheck.Mismatches(without.Model, false, false, authEnabled: true, mcpClientEnabled: true)
            .ShouldBe([CogiArtCommonModelCheck.McpClientWithoutTablesMessage]);
    }

    private static IEntityType Entity<TEntity>()
    {
        using var context = TestDatabase.CreateMcpClientContext();
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(TEntity)).ShouldNotBeNull();
    }

    private static (string? Name, string? Type, bool Nullable) Column(IEntityType entity, string property, StoreObjectIdentifier table)
    {
        var column = entity.FindProperty(property).ShouldNotBeNull();
        return (column.GetColumnName(table), column.GetColumnType(), column.IsColumnNullable(table));
    }
}
