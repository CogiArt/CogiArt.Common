using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class McpClientReachesOutside : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "speech_pause_ms",
                table: "speech_setting",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "reaches_outside",
                table: "mcp_client_connection",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_shared",
                table: "llm_provider_setting",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "llm_provider_setting",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "speech_pause_ms",
                table: "speech_setting");

            migrationBuilder.DropColumn(
                name: "reaches_outside",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "is_shared",
                table: "llm_provider_setting");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "llm_provider_setting");
        }
    }
}
