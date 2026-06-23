using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLicenseSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "license_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    last_seq = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_license_settings", x => x.id);
                });

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 6, 23, 6, 5, 47, 430, DateTimeKind.Utc).AddTicks(2946));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$W6X9YZRqoVdElNb48qbAqeDMS4zGfCl2olnOUTgwjb7Ul9Uz67rZW");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "license_settings");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 6, 22, 19, 23, 41, 460, DateTimeKind.Utc).AddTicks(1045));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$tVGyNhpxSAu3InBdxhTtEeNOx0pdqAB9mJtIPUFlKkvjKV4Gwvhhm");
        }
    }
}
