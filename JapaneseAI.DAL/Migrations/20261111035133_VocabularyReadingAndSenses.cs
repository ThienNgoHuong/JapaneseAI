using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JapaneseAI.DAL.Migrations
{
    /// <inheritdoc />
    public partial class VocabularyReadingAndSenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "JmdictEntryId",
                table: "Vocabularies",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VocabularyReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VocabularyId = table.Column<int>(type: "integer", nullable: false),
                    Reading = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    isPrimary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularyReadings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VocabularyReadings_Vocabularies_VocabularyId",
                        column: x => x.VocabularyId,
                        principalTable: "Vocabularies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VocabularySenses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VocabularyId = table.Column<int>(type: "integer", nullable: false),
                    Meaning = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularySenses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VocabularySenses_Vocabularies_VocabularyId",
                        column: x => x.VocabularyId,
                        principalTable: "Vocabularies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vocabularies_JmdictEntryId",
                table: "Vocabularies",
                column: "JmdictEntryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyReadings_VocabularyId",
                table: "VocabularyReadings",
                column: "VocabularyId");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularySenses_VocabularyId",
                table: "VocabularySenses",
                column: "VocabularyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VocabularyReadings");

            migrationBuilder.DropTable(
                name: "VocabularySenses");

            migrationBuilder.DropIndex(
                name: "IX_Vocabularies_JmdictEntryId",
                table: "Vocabularies");

            migrationBuilder.DropColumn(
                name: "JmdictEntryId",
                table: "Vocabularies");
        }
    }
}
