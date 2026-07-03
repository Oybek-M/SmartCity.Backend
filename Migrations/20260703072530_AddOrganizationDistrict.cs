using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationDistrict : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "district",
                table: "organizations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "organizations",
                keyColumn: "id",
                keyValue: 1,
                column: "district",
                value: null);

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 3, 7, 25, 29, 965, DateTimeKind.Utc).AddTicks(7334));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$0qc8McprQtWC/9MohVAsX.vNU8WHVZPqh.dDX1Xj2USe.BJbVkhyS");

            migrationBuilder.CreateIndex(
                name: "ix_organizations_district",
                table: "organizations",
                column: "district");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_organizations_district",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "district",
                table: "organizations");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 1, 9, 28, 21, 142, DateTimeKind.Utc).AddTicks(6575));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$3HNtlY4l6ZSADeka1Cxu3uuM6gnYpmYvbTD53E/hkYYl4uzBLP3Z2");
        }
    }
}
