using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class SignInAtHouse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "sign_in_at_house",
                table: "owner_account",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sign_in_at_house",
                table: "owner_account");
        }
    }
}
