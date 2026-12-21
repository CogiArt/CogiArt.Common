using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class Auth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auth_throttle",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    window_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    locked_until_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    lock_level = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auth_throttle", x => x.key);
                    table.CheckConstraint("ck_auth_throttle_counts", "failures >= 0 AND lock_level >= 0");
                });

            migrationBuilder.CreateTable(
                name: "owner_account",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    password_changed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    protected_totp_secret = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    totp_last_step = table.Column<long>(type: "bigint", nullable: true),
                    totp_enrolled_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_account", x => x.id);
                    table.CheckConstraint("ck_owner_account_single_row", "id = 1");
                    table.CheckConstraint("ck_owner_account_totp", "(protected_totp_secret IS NULL AND totp_enrolled_utc IS NULL AND totp_last_step IS NULL) OR (protected_totp_secret IS NOT NULL AND totp_enrolled_utc IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "sign_in_event",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    outcome = table.Column<short>(type: "smallint", nullable: false),
                    method = table.Column<short>(type: "smallint", nullable: true),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    device_platform = table.Column<short>(type: "smallint", nullable: false),
                    device_browser = table.Column<short>(type: "smallint", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sign_in_event", x => x.id);
                    table.CheckConstraint("ck_sign_in_event_device_browser", "device_browser IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("ck_sign_in_event_device_platform", "device_platform IN (0, 1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("ck_sign_in_event_kind", "kind >= 0");
                    table.CheckConstraint("ck_sign_in_event_method", "method IS NULL OR method >= 0");
                    table.CheckConstraint("ck_sign_in_event_outcome", "outcome >= 0");
                });

            migrationBuilder.CreateTable(
                name: "owner_recovery_code",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    code_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_recovery_code", x => x.id);
                    table.ForeignKey(
                        name: "fk_owner_recovery_code_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "owner_session",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", maxLength: 64, nullable: false),
                    auth_method = table.Column<short>(type: "smallint", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    authenticated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    idle_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    absolute_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    device_platform = table.Column<short>(type: "smallint", nullable: false),
                    device_browser = table.Column<short>(type: "smallint", nullable: false),
                    created_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_session", x => x.id);
                    table.CheckConstraint("ck_owner_session_auth_method", "auth_method >= 0");
                    table.CheckConstraint("ck_owner_session_device_browser", "device_browser IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("ck_owner_session_device_platform", "device_platform IN (0, 1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("ck_owner_session_expiry", "idle_expires_utc > created_utc AND absolute_expires_utc > created_utc");
                    table.CheckConstraint("ck_owner_session_token_hash", "token_hash ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_owner_session_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_owner_recovery_code_owner_id",
                table: "owner_recovery_code",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_owner_session_owner_id",
                table: "owner_session",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_owner_session_token_hash",
                table: "owner_session",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sign_in_event_occurred_utc",
                table: "sign_in_event",
                column: "occurred_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auth_throttle");

            migrationBuilder.DropTable(
                name: "owner_recovery_code");

            migrationBuilder.DropTable(
                name: "owner_session");

            migrationBuilder.DropTable(
                name: "sign_in_event");

            migrationBuilder.DropTable(
                name: "owner_account");
        }
    }
}
