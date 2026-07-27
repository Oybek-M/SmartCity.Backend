using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddFuqaroYordam : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fuqaro_yordamlar",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    org_id = table.Column<int>(type: "integer", nullable: false),
                    ism_familiya = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    mfy_id = table.Column<int>(type: "integer", nullable: false),
                    kocha = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    tel_raqam = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    tavsif = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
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
                    table.PrimaryKey("pk_fuqaro_yordamlar", x => x.id);
                    table.ForeignKey(
                        name: "fk_fuqaro_yordamlar_mfylar_mfy_id",
                        column: x => x.mfy_id,
                        principalTable: "mfylar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fuqaro_yordamlar_organizations_org_id",
                        column: x => x.org_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "fuqaro_yordam_rasmlari",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    fuqaro_yordam_id = table.Column<int>(type: "integer", nullable: false),
                    file_path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fuqaro_yordam_rasmlari", x => x.id);
                    table.ForeignKey(
                        name: "fk_fuqaro_yordam_rasmlari_fuqaro_yordamlar_fuqaro_yordam_id",
                        column: x => x.fuqaro_yordam_id,
                        principalTable: "fuqaro_yordamlar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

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

            migrationBuilder.CreateIndex(
                name: "ix_fuqaro_yordam_rasmlari_fuqaro_yordam_id",
                table: "fuqaro_yordam_rasmlari",
                column: "fuqaro_yordam_id");

            migrationBuilder.CreateIndex(
                name: "ix_fuqaro_yordamlar_created_date",
                table: "fuqaro_yordamlar",
                column: "created_date");

            migrationBuilder.CreateIndex(
                name: "ix_fuqaro_yordamlar_is_deleted",
                table: "fuqaro_yordamlar",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_fuqaro_yordamlar_mfy_id",
                table: "fuqaro_yordamlar",
                column: "mfy_id");

            migrationBuilder.CreateIndex(
                name: "ix_fuqaro_yordamlar_org_id",
                table: "fuqaro_yordamlar",
                column: "org_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fuqaro_yordam_rasmlari");

            migrationBuilder.DropTable(
                name: "fuqaro_yordamlar");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 7, 8, 8, 29, 13, 757, DateTimeKind.Utc).AddTicks(6059));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$5srJFSPN4/BafgFfQ7Txx.0X.RfxJ5QXMzNb2lsT9L.Lgcooq9cB6");
        }
    }
}
