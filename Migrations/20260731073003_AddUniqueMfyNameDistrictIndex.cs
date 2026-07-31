using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueMfyNameDistrictIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 31, 7, 30, 2, 589, DateTimeKind.Utc).AddTicks(3562));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$3XtLV9BLB2/2APXlCg1a.Od/y9ZW1h/jbA1qZrZXH6oVhFF8mwy6W");

            migrationBuilder.CreateIndex(
                name: "ix_mfylar_name_district",
                table: "mfylar",
                columns: new[] { "name", "district" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_mfylar_name_district",
                table: "mfylar");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 25, 13, 27, 4, 76, DateTimeKind.Utc).AddTicks(5923));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$AGIHaPjsDYWIzK/RRDbHf.s640ebBZDnzaMo3eabi.Wc7WPxwrQuy");
        }
    }
}
