using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class MurojaatMfyTashkilot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "telegram_chat_id",
                table: "organizations",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deadline",
                table: "murojaatlar",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "mfy_id",
                table: "murojaatlar",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mfy_nomi",
                table: "murojaatlar",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tashkilot_id",
                table: "murojaatlar",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tashkilot_nomi",
                table: "murojaatlar",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "mfylar",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    district = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mfylar", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "mfylar",
                columns: new[] { "id", "district", "is_active", "name" },
                values: new object[,]
                {
                    { 1, "Andijon shahar", true, "Markaziy" },
                    { 2, "Andijon shahar", true, "Yangibozor" },
                    { 3, "Andijon shahar", true, "Bog'iston" },
                    { 4, "Andijon shahar", true, "Navoi" },
                    { 5, "Andijon shahar", true, "Yangiobod" },
                    { 6, "Andijon shahar", true, "Uy-qurilish" },
                    { 7, "Asaka tumani", true, "Asaka Markaziy" },
                    { 8, "Asaka tumani", true, "Yangi hayot" },
                    { 9, "Shahrixon tumani", true, "Shahrixon Markaziy" },
                    { 10, "Shahrixon tumani", true, "Guliston" },
                    { 11, "Jalaqudug' tumani", true, "Jalaqudug' Markaziy" },
                    { 12, "Boz tumani", true, "Boz MFY" },
                    { 13, "Xo'jaobod tumani", true, "Xo'jaobod MFY" },
                    { 14, "Buloqboshi tumani", true, "Bulоqboshi MFY" },
                    { 15, "Oltinko'l tumani", true, "Oltinko'l MFY" },
                    { 16, "Paxtaobod tumani", true, "Paxtaobod MFY" },
                    { 17, "Qo'rg'ontepa tumani", true, "Qo'rg'ontepa MFY" },
                    { 18, "Ulug'nor tumani", true, "Ulug'nor MFY" },
                    { 19, "Izboskan tumani", true, "Izboskan MFY" },
                    { 20, "Marhamat tumani", true, "Marhamat MFY" },
                    { 21, "Baliqchi tumani", true, "Baliqchi MFY" },
                    { 22, "Qo'shtepa tumani", true, "Qo'shtepa MFY" },
                    { 23, "Xonobod tumani", true, "Xonobod MFY" }
                });

            migrationBuilder.UpdateData(
                table: "organizations",
                keyColumn: "id",
                keyValue: 1,
                column: "telegram_chat_id",
                value: null);

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 6, 27, 10, 28, 47, 152, DateTimeKind.Utc).AddTicks(8683));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$wDAavSNSh3davSwZcvxWROnGRTZWCj7Axk3WBFc0trB5CXsHUt21a");

            migrationBuilder.CreateIndex(
                name: "ix_murojaatlar_mfy_id",
                table: "murojaatlar",
                column: "mfy_id");

            migrationBuilder.CreateIndex(
                name: "ix_murojaatlar_tashkilot_id",
                table: "murojaatlar",
                column: "tashkilot_id");

            migrationBuilder.CreateIndex(
                name: "ix_mfylar_district",
                table: "mfylar",
                column: "district");

            migrationBuilder.AddForeignKey(
                name: "fk_murojaatlar_mfylar_mfy_id",
                table: "murojaatlar",
                column: "mfy_id",
                principalTable: "mfylar",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_murojaatlar_organizations_tashkilot_id",
                table: "murojaatlar",
                column: "tashkilot_id",
                principalTable: "organizations",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_murojaatlar_mfylar_mfy_id",
                table: "murojaatlar");

            migrationBuilder.DropForeignKey(
                name: "fk_murojaatlar_organizations_tashkilot_id",
                table: "murojaatlar");

            migrationBuilder.DropTable(
                name: "mfylar");

            migrationBuilder.DropIndex(
                name: "ix_murojaatlar_mfy_id",
                table: "murojaatlar");

            migrationBuilder.DropIndex(
                name: "ix_murojaatlar_tashkilot_id",
                table: "murojaatlar");

            migrationBuilder.DropColumn(
                name: "telegram_chat_id",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "deadline",
                table: "murojaatlar");

            migrationBuilder.DropColumn(
                name: "mfy_id",
                table: "murojaatlar");

            migrationBuilder.DropColumn(
                name: "mfy_nomi",
                table: "murojaatlar");

            migrationBuilder.DropColumn(
                name: "tashkilot_id",
                table: "murojaatlar");

            migrationBuilder.DropColumn(
                name: "tashkilot_nomi",
                table: "murojaatlar");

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
        }
    }
}
