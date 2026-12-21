using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Common.Demo.Api.Migrations
{
    /// <inheritdoc />
    public partial class Speech : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "speech_glossary_entry",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    term = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    mishearings = table.Column<List<string>>(type: "text[]", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_speech_glossary_entry", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "speech_setting",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    engine = table.Column<int>(type: "integer", nullable: false),
                    spoken_replies = table.Column<bool>(type: "boolean", nullable: true),
                    reply_voice = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    ai_correction = table.Column<bool>(type: "boolean", nullable: true),
                    cleanup = table.Column<bool>(type: "boolean", nullable: true),
                    recognition_model = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_speech_setting", x => x.id);
                    table.CheckConstraint("ck_speech_setting_recognition_model", "recognition_model IN ('parakeet-tdt-0.6b-v3-int8', 'ribbon-1-int8', 'cloud-openai', 'cloud-mistral', 'cloud-groq')");
                    table.CheckConstraint("ck_speech_setting_reply_voice", "reply_voice IN ('supertonic:F1', 'supertonic:F2', 'supertonic:F3', 'supertonic:F4', 'supertonic:F5', 'supertonic:M1', 'supertonic:M2', 'supertonic:M3', 'supertonic:M4', 'supertonic:M5')");
                    table.CheckConstraint("ck_speech_setting_single_row", "id = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "speech_glossary_entry");

            migrationBuilder.DropTable(
                name: "speech_setting");
        }
    }
}
