using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOrgIdToObodonEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Mavjud Obodonlashtirish ma'lumotlari (107 qabriston, loyihalar, daraxtlar, transport)
            // hech qaysi tashkilotga bog'lanmagan global seed edi — jadval bo'shatiladi,
            // har bir tashkilot (filial) o'z ma'lumotlarini qo'lda yoki Excel import orqali qayta kiritadi.
            migrationBuilder.Sql("DELETE FROM cemeteries;");
            migrationBuilder.Sql("DELETE FROM obodon_projects;");
            migrationBuilder.Sql("DELETE FROM protected_trees;");
            migrationBuilder.Sql("DELETE FROM vehicles;");

            migrationBuilder.AddColumn<int>(
                name: "org_id",
                table: "vehicles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "org_id",
                table: "protected_trees",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "org_id",
                table: "obodon_projects",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "org_id",
                table: "cemeteries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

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

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_org_id",
                table: "vehicles",
                column: "org_id");

            migrationBuilder.CreateIndex(
                name: "ix_protected_trees_org_id",
                table: "protected_trees",
                column: "org_id");

            migrationBuilder.CreateIndex(
                name: "ix_obodon_projects_org_id",
                table: "obodon_projects",
                column: "org_id");

            migrationBuilder.CreateIndex(
                name: "ix_cemeteries_org_id",
                table: "cemeteries",
                column: "org_id");

            migrationBuilder.AddForeignKey(
                name: "fk_cemeteries_organizations_org_id",
                table: "cemeteries",
                column: "org_id",
                principalTable: "organizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_obodon_projects_organizations_org_id",
                table: "obodon_projects",
                column: "org_id",
                principalTable: "organizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_protected_trees_organizations_org_id",
                table: "protected_trees",
                column: "org_id",
                principalTable: "organizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_vehicles_organizations_org_id",
                table: "vehicles",
                column: "org_id",
                principalTable: "organizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_cemeteries_organizations_org_id",
                table: "cemeteries");

            migrationBuilder.DropForeignKey(
                name: "fk_obodon_projects_organizations_org_id",
                table: "obodon_projects");

            migrationBuilder.DropForeignKey(
                name: "fk_protected_trees_organizations_org_id",
                table: "protected_trees");

            migrationBuilder.DropForeignKey(
                name: "fk_vehicles_organizations_org_id",
                table: "vehicles");

            migrationBuilder.DropIndex(
                name: "ix_vehicles_org_id",
                table: "vehicles");

            migrationBuilder.DropIndex(
                name: "ix_protected_trees_org_id",
                table: "protected_trees");

            migrationBuilder.DropIndex(
                name: "ix_obodon_projects_org_id",
                table: "obodon_projects");

            migrationBuilder.DropIndex(
                name: "ix_cemeteries_org_id",
                table: "cemeteries");

            migrationBuilder.DropColumn(
                name: "org_id",
                table: "vehicles");

            migrationBuilder.DropColumn(
                name: "org_id",
                table: "protected_trees");

            migrationBuilder.DropColumn(
                name: "org_id",
                table: "obodon_projects");

            migrationBuilder.DropColumn(
                name: "org_id",
                table: "cemeteries");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 3, 7, 26, 28, 493, DateTimeKind.Utc).AddTicks(4246));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$AzgXAKjrT4JDEXe3TsCQeO132puV62AHArmpZnYmePyWyvHF7a5ka");
        }
    }
}
