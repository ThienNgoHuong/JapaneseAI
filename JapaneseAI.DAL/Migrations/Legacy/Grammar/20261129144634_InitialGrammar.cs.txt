using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JapaneseAI.DAL.Migrations.Grammar
{
    /// <inheritdoc />
    public partial class InitialGrammar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GrammarImportRuns",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SourceName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SourceRevision = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    InsertedPoints = table.Column<int>(type: "integer", nullable: false),
                    SkippedPoints = table.Column<int>(type: "integer", nullable: false),
                    ExampleCount = table.Column<int>(type: "integer", nullable: false),
                    ManifestJson = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarImportRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GrammarPoints",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    JlptLevel = table.Column<int>(type: "integer", nullable: false),
                    ShortExplanation = table.Column<string>(type: "text", nullable: false),
                    LongExplanation = table.Column<string>(type: "text", nullable: false),
                    Formation = table.Column<string>(type: "text", nullable: false),
                    Language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    SourceName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SourceKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SourceRevision = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarPoints", x => x.Id);
                    table.CheckConstraint("CK_GrammarPoints_JlptLevel", "\"JlptLevel\" BETWEEN 1 AND 5");
                });

            migrationBuilder.CreateTable(
                name: "GrammarExamples",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GrammarPointId = table.Column<int>(type: "integer", nullable: false),
                    Japanese = table.Column<string>(type: "text", nullable: false),
                    Romaji = table.Column<string>(type: "text", nullable: false),
                    EnglishTranslation = table.Column<string>(type: "text", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarExamples", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrammarExamples_GrammarPoints_GrammarPointId",
                        column: x => x.GrammarPointId,
                        principalTable: "GrammarPoints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GrammarExamples_GrammarPointId_SortOrder",
                table: "GrammarExamples",
                columns: new[] { "GrammarPointId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GrammarImportRuns_SourceRevision",
                table: "GrammarImportRuns",
                column: "SourceRevision");

            migrationBuilder.CreateIndex(
                name: "IX_GrammarPoints_JlptLevel_SortOrder",
                table: "GrammarPoints",
                columns: new[] { "JlptLevel", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_GrammarPoints_SourceKey",
                table: "GrammarPoints",
                column: "SourceKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GrammarExamples");

            migrationBuilder.DropTable(
                name: "GrammarImportRuns");

            migrationBuilder.DropTable(
                name: "GrammarPoints");
        }
    }
}
