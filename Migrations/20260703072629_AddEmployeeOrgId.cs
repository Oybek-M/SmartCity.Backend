using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeOrgId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Mavjud xodimlar hech qaysi tashkilotga bog'lanmagan edi (OrgId yo'q edi) —
            // jadval bo'shatiladi, tashkilotlar CRUD tayyor bo'lgach o'zlari qayta kiritadi.
            migrationBuilder.Sql("DELETE FROM employees;");

            migrationBuilder.AddColumn<int>(
                name: "org_id",
                table: "employees",
                type: "integer",
                nullable: false,
                defaultValue: 0);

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

            migrationBuilder.CreateIndex(
                name: "ix_employees_org_id",
                table: "employees",
                column: "org_id");

            migrationBuilder.AddForeignKey(
                name: "fk_employees_organizations_org_id",
                table: "employees",
                column: "org_id",
                principalTable: "organizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_employees_organizations_org_id",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_org_id",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "org_id",
                table: "employees");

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
        }
    }
}
