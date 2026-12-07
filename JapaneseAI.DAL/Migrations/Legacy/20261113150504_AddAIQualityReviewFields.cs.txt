using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JapaneseAI.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddAIQualityReviewFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AIQualityStatus",
                table: "AITranslationRecords",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "NotReviewed");

            migrationBuilder.AddColumn<string>(
                name: "AIReviewJson",
                table: "AITranslationRecords",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AIReviewSourceHash",
                table: "AITranslationRecords",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AIReviewedAt",
                table: "AITranslationRecords",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AIQualityStatus",
                table: "AITranslationRecords");

            migrationBuilder.DropColumn(
                name: "AIReviewJson",
                table: "AITranslationRecords");

            migrationBuilder.DropColumn(
                name: "AIReviewSourceHash",
                table: "AITranslationRecords");

            migrationBuilder.DropColumn(
                name: "AIReviewedAt",
                table: "AITranslationRecords");
        }
    }
}
