using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JapaneseAI.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddExampleSentenceFurigana : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FuriganaJson",
                table: "ExampleSentences",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FuriganaJson",
                table: "ExampleSentences");
        }
    }
}
