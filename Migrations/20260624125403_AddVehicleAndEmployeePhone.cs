using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicleAndEmployeePhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "phone_number",
                table: "employees",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "vehicles",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    manufacture_year = table.Column<int>(type: "integer", nullable: true),
                    is_working = table.Column<bool>(type: "boolean", nullable: false),
                    plate_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    creator_id = table.Column<int>(type: "integer", nullable: true),
                    created_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    editor_id = table.Column<int>(type: "integer", nullable: true),
                    edited_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deletor_id = table.Column<int>(type: "integer", nullable: true),
                    deleted_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicles", x => x.id);
                });

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 6, 24, 12, 54, 2, 481, DateTimeKind.Utc).AddTicks(5319));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$ze8DyBeh3ozxq2qYFvLnweZ0t9uXV9UelcoTLqICcPXJYPYYhv7hW");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_category",
                table: "vehicles",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_is_deleted",
                table: "vehicles",
                column: "is_deleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vehicles");

            migrationBuilder.DropColumn(
                name: "phone_number",
                table: "employees");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 6, 23, 11, 34, 35, 592, DateTimeKind.Utc).AddTicks(1747));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$JEXqz6AaF7I9PgHpTvHLbO8RTjqg9sAPydOwxe0Mj4iVQCPdcqKuW");
        }
    }
}
