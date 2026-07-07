using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class FixAndijonDistrictsList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "mfylar",
                keyColumn: "id",
                keyValue: 12,
                columns: new[] { "district", "name" },
                values: new object[] { "Bo'ston tumani", "Bo'ston MFY" });

            migrationBuilder.UpdateData(
                table: "mfylar",
                keyColumn: "id",
                keyValue: 22,
                column: "district",
                value: "Oltinko'l tumani");

            migrationBuilder.InsertData(
                table: "mfylar",
                columns: new[] { "id", "district", "is_active", "name" },
                values: new object[] { 24, "Andijon tumani", true, "Andijon tumani Markaziy" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "mfylar",
                keyColumn: "id",
                keyValue: 24);

            migrationBuilder.UpdateData(
                table: "mfylar",
                keyColumn: "id",
                keyValue: 12,
                columns: new[] { "district", "name" },
                values: new object[] { "Boz tumani", "Boz MFY" });

            migrationBuilder.UpdateData(
                table: "mfylar",
                keyColumn: "id",
                keyValue: 22,
                column: "district",
                value: "Qo'shtepa tumani");
        }
    }
}
