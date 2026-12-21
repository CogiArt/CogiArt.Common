using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class McpClientEndpointVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "endpoint_version",
                table: "mcp_client_connection",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "endpoint_version",
                table: "mcp_client_connection");
        }
    }
}
