using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace JapaneseAI.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddExampleSentenceIndices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExampleSentenceIndices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ExampleSentenceId = table.Column<int>(type: "integer", nullable: false),
                    BaseForm = table.Column<string>(type: "text", nullable: false),
                    Reading = table.Column<string>(type: "text", nullable: true),
                    SurfaceForm = table.Column<string>(type: "text", nullable: true),
                    SenseNumber = table.Column<string>(type: "text", nullable: true),
                    RawToken = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExampleSentenceIndices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExampleSentenceIndices_ExampleSentences_ExampleSentenceId",
                        column: x => x.ExampleSentenceId,
                        principalTable: "ExampleSentences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExampleSentenceIndices_BaseForm",
                table: "ExampleSentenceIndices",
                column: "BaseForm");

            migrationBuilder.CreateIndex(
                name: "IX_ExampleSentenceIndices_ExampleSentenceId",
                table: "ExampleSentenceIndices",
                column: "ExampleSentenceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExampleSentenceIndices");
        }
    }
}
