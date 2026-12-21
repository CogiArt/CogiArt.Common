using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class Llm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "llm_model_sync_log",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    synced_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    new_models_count = table.Column<int>(type: "integer", nullable: false),
                    failed_models_count = table.Column<int>(type: "integer", nullable: false),
                    deactivated_models_count = table.Column<int>(type: "integer", nullable: false),
                    new_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    failed_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    deactivated_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    model_test_results = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_model_sync_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "llm_provider_setting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    protected_api_key = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    base_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    api_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    requires_api_key = table.Column<bool>(type: "boolean", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_provider_setting", x => x.id);
                    table.UniqueConstraint("ak_llm_provider_setting_provider_id", x => x.provider_id);
                });

            migrationBuilder.CreateTable(
                name: "llm_model_setting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    api_model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    added_by_sync = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_model_setting", x => x.id);
                    table.ForeignKey(
                        name: "fk_llm_model_setting_llm_provider_setting_provider_id",
                        column: x => x.provider_id,
                        principalTable: "llm_provider_setting",
                        principalColumn: "provider_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "llm_task_model",
                columns: table => new
                {
                    task_key = table.Column<string>(type: "text", nullable: false),
                    model_setting_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_task_model", x => x.task_key);
                    table.ForeignKey(
                        name: "fk_llm_task_model_llm_model_setting_model_setting_id",
                        column: x => x.model_setting_id,
                        principalTable: "llm_model_setting",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_is_default",
                table: "llm_model_setting",
                column: "is_default",
                unique: true,
                filter: "\"is_default\" = true");

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_model_id",
                table: "llm_model_setting",
                column: "model_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_provider_id",
                table: "llm_model_setting",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_sync_log_synced_utc",
                table: "llm_model_sync_log",
                column: "synced_utc");

            migrationBuilder.CreateIndex(
                name: "ix_llm_provider_setting_provider_id",
                table: "llm_provider_setting",
                column: "provider_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_llm_task_model_model_setting_id",
                table: "llm_task_model",
                column: "model_setting_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "llm_model_sync_log");

            migrationBuilder.DropTable(
                name: "llm_task_model");

            migrationBuilder.DropTable(
                name: "llm_model_setting");

            migrationBuilder.DropTable(
                name: "llm_provider_setting");
        }
    }
}
