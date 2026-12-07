using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JapaneseAI.DAL.Migrations.Scripts
{
    /// <inheritdoc />
    public partial class InitialScripts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScriptAudios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OriginalKey = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PlaybackKey = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    OriginalHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PlaybackHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    Duration = table.Column<double>(type: "double precision", nullable: false),
                    SourceUrl = table.Column<string>(type: "text", nullable: false),
                    SourceFile = table.Column<string>(type: "text", nullable: false),
                    SourceRevision = table.Column<string>(type: "text", nullable: false),
                    Author = table.Column<string>(type: "text", nullable: false),
                    License = table.Column<string>(type: "text", nullable: false),
                    LicenseUrl = table.Column<string>(type: "text", nullable: false),
                    QualityStatus = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScriptAudios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScriptImportRuns",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ManifestHash = table.Column<string>(type: "text", nullable: false),
                    AudioCount = table.Column<int>(type: "integer", nullable: false),
                    CharacterCount = table.Column<int>(type: "integer", nullable: false),
                    Inserted = table.Column<int>(type: "integer", nullable: false),
                    Updated = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScriptImportRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "KanaCharacters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Script = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Symbol = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    SoundKey = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Romaji = table.Column<string>(type: "text", nullable: false),
                    Group = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Row = table.Column<string>(type: "text", nullable: false),
                    RowOrder = table.Column<int>(type: "integer", nullable: false),
                    Column = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: false),
                    AudioId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KanaCharacters", x => x.Id);
                    table.CheckConstraint("CK_KanaCharacters_Column", "\"Column\" BETWEEN 0 AND 4");
                    table.CheckConstraint("CK_KanaCharacters_Script", "\"Script\" IN ('hiragana','katakana')");
                    table.ForeignKey(
                        name: "FK_KanaCharacters_ScriptAudios_AudioId",
                        column: x => x.AudioId,
                        principalTable: "ScriptAudios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KanaCharacters_AudioId",
                table: "KanaCharacters",
                column: "AudioId");

            migrationBuilder.CreateIndex(
                name: "IX_KanaCharacters_Script_Group_SortOrder",
                table: "KanaCharacters",
                columns: new[] { "Script", "Group", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_KanaCharacters_Script_Symbol",
                table: "KanaCharacters",
                columns: new[] { "Script", "Symbol" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScriptAudios_Key",
                table: "ScriptAudios",
                column: "Key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KanaCharacters");

            migrationBuilder.DropTable(
                name: "ScriptImportRuns");

            migrationBuilder.DropTable(
                name: "ScriptAudios");
        }
    }
}
