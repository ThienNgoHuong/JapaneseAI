using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace JapaneseAI.DAL.Migrations;

[DbContext(typeof(JapaneseAIDbContext))]
[Migration("20261114160000_AddHumanReviewEvidence")]
public sealed class AddHumanReviewEvidence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>(
            name: "HumanReviewJson", table: "AITranslationRecords", type: "text", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "HumanReviewJson", table: "AITranslationRecords");
}
