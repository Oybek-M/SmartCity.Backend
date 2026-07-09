using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddObodonlashtirish : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cemeteries",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    district = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    lat = table.Column<double>(type: "double precision", precision: 10, scale: 6, nullable: true),
                    lon = table.Column<double>(type: "double precision", precision: 10, scale: 6, nullable: true),
                    area_ha = table.Column<double>(type: "double precision", precision: 8, scale: 2, nullable: true),
                    grave_count = table.Column<int>(type: "integer", nullable: true),
                    manager_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    manager_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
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
                    table.PrimaryKey("pk_cemeteries", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "obodon_projects",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "planned"),
                    progress = table.Column<int>(type: "integer", nullable: false),
                    budget = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: true),
                    spent = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: true),
                    location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    lat = table.Column<double>(type: "double precision", precision: 10, scale: 6, nullable: true),
                    lon = table.Column<double>(type: "double precision", precision: 10, scale: 6, nullable: true),
                    deadline = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    responsible = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("pk_obodon_projects", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "obodon_statistics",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    year = table.Column<int>(type: "integer", nullable: false),
                    irrigated_land_ha = table.Column<double>(type: "double precision", precision: 8, scale: 2, nullable: true),
                    tree_count = table.Column<long>(type: "bigint", nullable: true),
                    flower_count = table.Column<long>(type: "bigint", nullable: true),
                    vehicle_total = table.Column<int>(type: "integer", nullable: true),
                    vehicle_working = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("pk_obodon_statistics", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "protected_trees",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tree_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    age = table.Column<int>(type: "integer", nullable: true),
                    height_m = table.Column<double>(type: "double precision", nullable: true),
                    trunk_cm = table.Column<double>(type: "double precision", nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "healthy"),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    eco_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    lat = table.Column<double>(type: "double precision", precision: 10, scale: 6, nullable: true),
                    lon = table.Column<double>(type: "double precision", precision: 10, scale: 6, nullable: true),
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
                    table.PrimaryKey("pk_protected_trees", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "obodon_statistics",
                columns: new[] { "id", "created_date", "creator_id", "deleted_date", "deletor_id", "edited_date", "editor_id", "flower_count", "irrigated_land_ha", "is_active", "is_deleted", "tree_count", "vehicle_total", "vehicle_working", "year" },
                values: new object[] { 1, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, null, 340350000L, 67.900000000000006, true, false, 21250000L, 14, 10, 2026 });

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

            migrationBuilder.CreateIndex(
                name: "ix_cemeteries_district",
                table: "cemeteries",
                column: "district");

            migrationBuilder.CreateIndex(
                name: "ix_cemeteries_is_deleted",
                table: "cemeteries",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_obodon_projects_is_deleted",
                table: "obodon_projects",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_obodon_projects_status",
                table: "obodon_projects",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_obodon_statistics_year",
                table: "obodon_statistics",
                column: "year",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_protected_trees_is_deleted",
                table: "protected_trees",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_protected_trees_tree_type",
                table: "protected_trees",
                column: "tree_type");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cemeteries");

            migrationBuilder.DropTable(
                name: "obodon_projects");

            migrationBuilder.DropTable(
                name: "obodon_statistics");

            migrationBuilder.DropTable(
                name: "protected_trees");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 5, 30, 9, 33, 3, 121, DateTimeKind.Utc).AddTicks(970));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$QM9WIuQraj3qJH53PFJ/j.HvyqIy03sQ1ZxwVHqUHYZ0PTJK19xOK");
        }
    }
}
