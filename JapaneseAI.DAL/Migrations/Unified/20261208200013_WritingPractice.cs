using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JapaneseAI.DAL.Migrations.Unified
{
    /// <inheritdoc />
    public partial class WritingPractice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WritingAttempt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Script = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Symbol = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Mode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    DurationSeconds = table.Column<int>(type: "integer", nullable: false),
                    StrokeAttempts = table.Column<int>(type: "integer", nullable: false),
                    Hints = table.Column<int>(type: "integer", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LocalDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WritingAttempt", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WritingAttempt_OwnerId_OperationId",
                table: "WritingAttempt",
                columns: new[] { "OwnerId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WritingAttempt_OwnerId_Script_CompletedAt",
                table: "WritingAttempt",
                columns: new[] { "OwnerId", "Script", "CompletedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WritingAttempt");
        }
    }
}
