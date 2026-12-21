using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class Mcp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mcp_access_token",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", maxLength: 64, nullable: false),
                    display_suffix = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    scope = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_access_token", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_mcp_access_token_owner_id",
                table: "mcp_access_token",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ux_mcp_access_token_token_hash",
                table: "mcp_access_token",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mcp_access_token");
        }
    }
}
