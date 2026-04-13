using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeedTestData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$Se8rKnTh8aVCkT0ToOAY9O2ybkdVAIYWOL73jztLRbePUC5NEo2lS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$V2PXRCOUU.O8pp/y8BTOfuXzfXYek0kGlrL7AgsOyDj1.wSq00ZjS");
        }
    }
}
