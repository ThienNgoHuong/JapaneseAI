using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JapaneseAI.DAL.Migrations.Unified
{
    /// <inheritdoc />
    public partial class BilingualTatoebaExamples : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "VietnameseText",
                table: "ExampleTranslations",
                newName: "Text");

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "ExampleTranslations",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "vie");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Language",
                table: "ExampleTranslations");

            migrationBuilder.RenameColumn(
                name: "Text",
                table: "ExampleTranslations",
                newName: "VietnameseText");
        }
    }
}
