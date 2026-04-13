using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeedOrganizationData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "organizations",
                columns: new[] { "id", "address", "created_at", "full_name", "is_active", "latitude", "longitude", "name", "phone", "responsible", "type_id" },
                values: new object[] { 1, "Andijon sh., Navoi ko'chasi 5", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Andijon 1-umumiy o'rta ta'lim maktabi", true, 40.7821, 72.344200000000001, "1-maktab", null, null, 2 });

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$DRmVEg.t.Exy0Sj6pdefTuzFLKj1wa43UlxW/LFdg7I2ujTzvM5Nu");

            migrationBuilder.InsertData(
                table: "buildings",
                columns: new[] { "id", "created_at", "floors", "is_active", "name", "org_id", "total_rooms", "year_built" },
                values: new object[] { 1, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), (short)3, true, "Asosiy bino", 1, null, null });

            migrationBuilder.InsertData(
                table: "rooms",
                columns: new[] { "id", "area_m2", "building_id", "capacity", "created_at", "floor", "is_active", "name", "room_number", "room_type" },
                values: new object[] { 1, null, 1, null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), (short)1, true, "1-sinf xonasi", "101", "classroom" });

            migrationBuilder.InsertData(
                table: "sensors",
                columns: new[] { "id", "firmware_ver", "installed_at", "is_active", "last_seen_at", "location_desc", "model", "room_id", "serial_number", "token" },
                values: new object[] { 1, null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), true, null, "Shimoliy devor", "DHT22", 1, "ESP32-TEST-001", "sk_test_smartcity_2026" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "rooms",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "buildings",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "organizations",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$TQe2JgHhMbxJ0BuwYB7zBOzgIucJcM2iNfGJg48a2xjEX4BIHESPq");
        }
    }
}
