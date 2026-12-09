using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JapaneseAI.DAL.Migrations.Unified
{
    /// <inheritdoc />
    public partial class AdminAccountStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDisabled",
                schema: "auth",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsDisabled",
                schema: "auth",
                table: "AspNetUsers");
        }
    }
}
