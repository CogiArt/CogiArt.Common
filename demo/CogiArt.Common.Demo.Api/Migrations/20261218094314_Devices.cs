using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class Devices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "device_event",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    device_id = table.Column<Guid>(type: "uuid", nullable: true),
                    device_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ip_hash = table.Column<string>(type: "character(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device_event", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "paired_device",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    label = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    os = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    arch = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    token_hash = table.Column<string>(type: "character(64)", maxLength: 64, nullable: false),
                    display_suffix = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    scope = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    origin = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    last_seen_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_paired_device", x => x.id);
                    table.CheckConstraint("ck_paired_device_arch", "arch IS NULL OR arch IN ('x86-64', 'x86-32', 'arm64', 'arm', 'mips64', 'mips', 'riscv64')");
                    table.CheckConstraint("ck_paired_device_os", "os IS NULL OR os IN ('win', 'mac', 'linux', 'cros', 'android', 'openbsd', 'fuchsia')");
                    table.CheckConstraint("ck_paired_device_scope", "scope <> ''");
                });

            migrationBuilder.CreateIndex(
                name: "ix_device_event_occurred_utc",
                table: "device_event",
                column: "occurred_utc");

            migrationBuilder.CreateIndex(
                name: "ix_paired_device_owner_id",
                table: "paired_device",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ux_paired_device_token_hash",
                table: "paired_device",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "device_event");

            migrationBuilder.DropTable(
                name: "paired_device");
        }
    }
}
