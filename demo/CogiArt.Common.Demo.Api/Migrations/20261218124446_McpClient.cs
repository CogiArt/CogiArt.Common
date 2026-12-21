using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class McpClient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mcp_client_audit_key",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    protected_key = table.Column<string>(type: "text", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_audit_key", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_connection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    key = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    base_url = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    token_protected = table.Column<string>(type: "text", nullable: false),
                    display_suffix = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    token_set_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    server_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    server_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    accepted_server_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    accepted_server_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    protocol_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    scopes_seen = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    last_checked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_status = table.Column<short>(type: "smallint", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_connection", x => x.id);
                    table.CheckConstraint("ck_mcp_client_connection_key", "key ~ '^[a-z][a-z0-9]{0,11}$'");
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_call",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: true),
                    connection_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    tool_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    outcome = table.Column<short>(type: "smallint", nullable: false),
                    policy = table.Column<short>(type: "smallint", nullable: true),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    request_bytes = table.Column<int>(type: "integer", nullable: true),
                    response_bytes = table.Column<int>(type: "integer", nullable: true),
                    arguments_hmac = table.Column<string>(type: "character(64)", maxLength: 64, nullable: true),
                    result_hmac = table.Column<string>(type: "character(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_call", x => x.id);
                    table.ForeignKey(
                        name: "fk_mcp_client_call_mcp_client_connection_connection_id",
                        column: x => x.connection_id,
                        principalTable: "mcp_client_connection",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_tool",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    description = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    input_schema = table.Column<string>(type: "jsonb", nullable: false),
                    read_only_hint = table.Column<bool>(type: "boolean", nullable: true),
                    destructive_hint = table.Column<bool>(type: "boolean", nullable: true),
                    idempotent_hint = table.Column<bool>(type: "boolean", nullable: true),
                    open_world_hint = table.Column<bool>(type: "boolean", nullable: true),
                    seen_fingerprint = table.Column<string>(type: "character(64)", maxLength: 64, nullable: false),
                    accepted_fingerprint = table.Column<string>(type: "character(64)", maxLength: 64, nullable: true),
                    accepted_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    accepted_description = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                    accepted_input_schema = table.Column<string>(type: "jsonb", nullable: true),
                    accepted_read_only_hint = table.Column<bool>(type: "boolean", nullable: true),
                    policy = table.Column<short>(type: "smallint", nullable: false),
                    unusable_reason = table.Column<short>(type: "smallint", nullable: true),
                    first_seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    accepted_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    gone_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_tool", x => x.id);
                    table.ForeignKey(
                        name: "fk_mcp_client_tool_mcp_client_connection_connection_id",
                        column: x => x.connection_id,
                        principalTable: "mcp_client_connection",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_mcp_client_call_connection_id",
                table: "mcp_client_call",
                column: "connection_id");

            migrationBuilder.CreateIndex(
                name: "ix_mcp_client_call_occurred_utc",
                table: "mcp_client_call",
                column: "occurred_utc");

            migrationBuilder.CreateIndex(
                name: "ix_mcp_client_call_owner_id_occurred_utc",
                table: "mcp_client_call",
                columns: new[] { "owner_id", "occurred_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_mcp_client_connection_owner_id_key",
                table: "mcp_client_connection",
                columns: new[] { "owner_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_mcp_client_tool_connection_id_name",
                table: "mcp_client_tool",
                columns: new[] { "connection_id", "name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mcp_client_audit_key");

            migrationBuilder.DropTable(
                name: "mcp_client_call");

            migrationBuilder.DropTable(
                name: "mcp_client_tool");

            migrationBuilder.DropTable(
                name: "mcp_client_connection");
        }
    }
}
