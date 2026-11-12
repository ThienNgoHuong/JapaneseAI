using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JapaneseAI.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddExampleSentences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExampleSentences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TatoebaId = table.Column<int>(type: "integer", nullable: false),
                    JapaneseText = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExampleSentences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExampleTranslations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ExampleSentenceId = table.Column<int>(type: "integer", nullable: false),
                    TatoebaId = table.Column<int>(type: "integer", nullable: false),
                    VietnameseText = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExampleTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExampleTranslations_ExampleSentences_ExampleSentenceId",
                        column: x => x.ExampleSentenceId,
                        principalTable: "ExampleSentences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExampleSentences_TatoebaId",
                table: "ExampleSentences",
                column: "TatoebaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExampleTranslations_ExampleSentenceId_TatoebaId",
                table: "ExampleTranslations",
                columns: new[] { "ExampleSentenceId", "TatoebaId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExampleTranslations");

            migrationBuilder.DropTable(
                name: "ExampleSentences");
        }
    }
}
