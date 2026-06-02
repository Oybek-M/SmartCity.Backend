using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMurojaatlar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "knowledge_resources",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    resource_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    author = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    published_year = table.Column<int>(type: "integer", nullable: true),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    tags = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("pk_knowledge_resources", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "murojaatlar",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    bot_chat_id = table.Column<long>(type: "bigint", nullable: true),
                    ism_familiya = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    telefon = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    matn = table.Column<string>(type: "text", nullable: false),
                    kategoriya = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    holat = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    javob_matni = table.Column<string>(type: "text", nullable: true),
                    javob_vaqti = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    javob_bergan_id = table.Column<int>(type: "integer", nullable: true),
                    kirim_vaqti = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_murojaatlar", x => x.id);
                });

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

            migrationBuilder.CreateIndex(
                name: "ix_knowledge_resources_category",
                table: "knowledge_resources",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "ix_knowledge_resources_is_deleted",
                table: "knowledge_resources",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_murojaatlar_holat",
                table: "murojaatlar",
                column: "holat");

            migrationBuilder.CreateIndex(
                name: "ix_murojaatlar_is_deleted",
                table: "murojaatlar",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_murojaatlar_kirim_vaqti",
                table: "murojaatlar",
                column: "kirim_vaqti");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "knowledge_resources");

            migrationBuilder.DropTable(
                name: "murojaatlar");

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 5, 26, 8, 38, 27, 966, DateTimeKind.Utc).AddTicks(5873));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$2zl2.PE7ODHGiqHWOHXWnO3BEkDmAXvsQswnPLnF1AYxERDUtdGH.");
        }
    }
}
