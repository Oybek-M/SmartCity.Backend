using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationTypeSector : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "sector",
                table: "organization_types",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "assigned_distance_m",
                table: "employees",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "assigned_street",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 1,
                column: "sector",
                value: "Ta'lim");

            migrationBuilder.UpdateData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 2,
                column: "sector",
                value: "Ta'lim");

            migrationBuilder.UpdateData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 3,
                column: "sector",
                value: "Boshqa");

            migrationBuilder.UpdateData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 4,
                column: "sector",
                value: "Obodonlashtirish");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sector",
                table: "organization_types");

            migrationBuilder.DropColumn(
                name: "assigned_distance_m",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "assigned_street",
                table: "employees");
        }
    }
}
