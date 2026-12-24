using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class AppConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "previous_display_suffix",
                table: "mcp_client_connection",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "previous_token_expires_utc",
                table: "mcp_client_connection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "previous_token_protected",
                table: "mcp_client_connection",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "remote_token_id",
                table: "mcp_client_connection",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "token_renewal_failed_utc",
                table: "mcp_client_connection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "token_renewed_utc",
                table: "mcp_client_connection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "issued_for",
                table: "mcp_access_token",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "renewal_expires_utc",
                table: "mcp_access_token",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "renewal_hash",
                table: "mcp_access_token",
                type: "character(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "renewal_set_utc",
                table: "mcp_access_token",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "renewal_suffix",
                table: "mcp_access_token",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "renewed_utc",
                table: "mcp_access_token",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_mcp_access_token_issued_for",
                table: "mcp_access_token",
                column: "issued_for",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_mcp_access_token_renewal_hash",
                table: "mcp_access_token",
                column: "renewal_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_mcp_access_token_issued_for",
                table: "mcp_access_token");

            migrationBuilder.DropIndex(
                name: "ux_mcp_access_token_renewal_hash",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "previous_display_suffix",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "previous_token_expires_utc",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "previous_token_protected",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "remote_token_id",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "token_renewal_failed_utc",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "token_renewed_utc",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "issued_for",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_expires_utc",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_hash",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_set_utc",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewal_suffix",
                table: "mcp_access_token");

            migrationBuilder.DropColumn(
                name: "renewed_utc",
                table: "mcp_access_token");
        }
    }
}
