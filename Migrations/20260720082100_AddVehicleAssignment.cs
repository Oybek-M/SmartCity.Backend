using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicleAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vehicle_assignments",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    wialon_vehicle_id = table.Column<int>(type: "integer", nullable: false),
                    vehicle_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    mfy_id = table.Column<int>(type: "integer", nullable: false),
                    kun = table.Column<int>(type: "integer", nullable: false),
                    boshlanish = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    tugash = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    izoh = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("pk_vehicle_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_assignments_mfylar_mfy_id",
                        column: x => x.mfy_id,
                        principalTable: "mfylar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_is_deleted",
                table: "vehicle_assignments",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_kun",
                table: "vehicle_assignments",
                column: "kun");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_mfy_id",
                table: "vehicle_assignments",
                column: "mfy_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_wialon_vehicle_id",
                table: "vehicle_assignments",
                column: "wialon_vehicle_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vehicle_assignments");
        }
    }
}
