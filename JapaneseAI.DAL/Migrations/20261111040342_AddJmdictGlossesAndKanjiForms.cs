using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JapaneseAI.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddJmdictGlossesAndKanjiForms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "VocabularyReadings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "VocabularyGlosses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VocabularySenseId = table.Column<int>(type: "integer", nullable: false),
                    Language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Meaning = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularyGlosses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VocabularyGlosses_VocabularySenses_VocabularySenseId",
                        column: x => x.VocabularySenseId,
                        principalTable: "VocabularySenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VocabularyKanjiForms",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VocabularyId = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularyKanjiForms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VocabularyKanjiForms_Vocabularies_VocabularyId",
                        column: x => x.VocabularyId,
                        principalTable: "Vocabularies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyGlosses_VocabularySenseId_Language",
                table: "VocabularyGlosses",
                columns: new[] { "VocabularySenseId", "Language" });

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyKanjiForms_VocabularyId_SortOrder",
                table: "VocabularyKanjiForms",
                columns: new[] { "VocabularyId", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VocabularyGlosses");

            migrationBuilder.DropTable(
                name: "VocabularyKanjiForms");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "VocabularyReadings");
        }
    }
}
