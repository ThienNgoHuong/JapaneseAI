using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JapaneseAI.DAL.Migrations.Unified
{
    /// <inheritdoc />
    public partial class AiUsageLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiUsageEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: true),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    Attempt = table.Column<int>(type: "integer", nullable: false),
                    Feature = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Model = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ProviderRequestId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ErrorCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    HttpStatus = table.Column<int>(type: "integer", nullable: true),
                    InputTokens = table.Column<long>(type: "bigint", nullable: true),
                    OutputTokens = table.Column<long>(type: "bigint", nullable: true),
                    ThinkingTokens = table.Column<long>(type: "bigint", nullable: true),
                    CachedTokens = table.Column<long>(type: "bigint", nullable: true),
                    CostUsd = table.Column<decimal>(type: "numeric(20,10)", precision: 20, scale: 10, nullable: true),
                    CostSource = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUsageEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageEntries_CreatedAt_Id",
                table: "AiUsageEntries",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageEntries_Feature_CreatedAt",
                table: "AiUsageEntries",
                columns: new[] { "Feature", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageEntries_RequestId_Attempt",
                table: "AiUsageEntries",
                columns: new[] { "RequestId", "Attempt" },
                unique: true);

            migrationBuilder.Sql("""
                INSERT INTO public."AiUsageEntries" ("Id","RequestId","JobId","OwnerId","Attempt","Feature","Provider","Model","Status","ErrorCode","InputTokens","OutputTokens","ThinkingTokens","CostSource","CreatedAt","DurationMs")
                SELECT u."Id", u."JobId", u."JobId", j."OwnerId",
                  (row_number() OVER (PARTITION BY u."JobId" ORDER BY u."CreatedAt",u."Id"))::integer,
                  'Dokkai','Gemini',u."Model",
                  CASE WHEN u."Status"='Succeeded' THEN 'Succeeded' WHEN u."Status"='Cancelled' THEN 'Cancelled' ELSE 'Failed' END,
                  CASE WHEN u."Status" IN ('Succeeded','Cancelled') THEN NULL ELSE 'LegacyFailure' END,
                  u."InputTokens",u."OutputTokens",u."ThinkingTokens",'Unknown',u."CreatedAt",u."DurationMs"
                FROM public."DokkaiUsage" u LEFT JOIN public."DokkaiJobs" j ON j."Id"=u."JobId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiUsageEntries");
        }
    }
}
