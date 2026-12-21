using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "owner_preference",
                columns: table => new
                {
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    theme = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    ui_language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_preference", x => x.owner_id);
                    table.CheckConstraint("ck_owner_preference_theme", "theme IS NULL OR theme IN ('light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed')");
                    table.CheckConstraint("ck_owner_preference_ui_language", "ui_language IS NULL OR ui_language IN ('de', 'en', 'fr', 'it')");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "owner_preference");
        }
    }
}
