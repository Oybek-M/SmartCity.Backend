using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOrgTypeIsCitizenFacingAndObodonlashtirish : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_citizen_facing",
                table: "organization_types",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 1,
                column: "is_citizen_facing",
                value: false);

            migrationBuilder.UpdateData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 2,
                column: "is_citizen_facing",
                value: false);

            migrationBuilder.UpdateData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 3,
                column: "is_citizen_facing",
                value: true);

            migrationBuilder.InsertData(
                table: "organization_types",
                columns: new[] { "id", "color", "icon", "is_citizen_facing", "name" },
                values: new object[] { 4, "#16a34a", "tree", true, "Obodonlashtirish boshqarmasi" });

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 7, 10, 30, 15, 753, DateTimeKind.Utc).AddTicks(4115));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$QaWFrNkHkjUa55H4ZEjZ.uXoaDF2vu8BcK4KgqaAL8jnl.G3466Kq");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "organization_types",
                keyColumn: "id",
                keyValue: 4);

            migrationBuilder.DropColumn(
                name: "is_citizen_facing",
                table: "organization_types");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 3, 12, 20, 59, 685, DateTimeKind.Utc).AddTicks(6760));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$Dp1YO1PrxYBtdOO3t0qd/.Eruxt4DE/N/mcLMhJyoICOVpMQ/Or4y");
        }
    }
}
