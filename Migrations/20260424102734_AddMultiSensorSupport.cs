using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiSensorSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "model",
                table: "sensors");

            migrationBuilder.AddColumn<int>(
                name: "sensor_type",
                table: "sensors",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "gas_level",
                table: "sensor_readings",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "soil_moisture",
                table: "sensor_readings",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "water_temperature",
                table: "sensor_readings",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "gas_level_max",
                table: "alert_thresholds",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "soil_moisture_max",
                table: "alert_thresholds",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "soil_moisture_min",
                table: "alert_thresholds",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "water_temp_max",
                table: "alert_thresholds",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "water_temp_min",
                table: "alert_thresholds",
                type: "numeric",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "alert_thresholds",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "gas_level_max", "soil_moisture_max", "soil_moisture_min", "water_temp_max", "water_temp_min" },
                values: new object[] { 1000m, 80m, 20m, 45m, 5m });

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                column: "created_date",
                value: new DateTime(2026, 4, 24, 10, 27, 33, 521, DateTimeKind.Utc).AddTicks(6195));

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$LlDbKXDpkURJTRTr1XGG7uXcucK5G4M.vf6oaiiSPquDfic7ASbA.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sensor_type",
                table: "sensors");

            migrationBuilder.DropColumn(
                name: "gas_level",
                table: "sensor_readings");

            migrationBuilder.DropColumn(
                name: "soil_moisture",
                table: "sensor_readings");

            migrationBuilder.DropColumn(
                name: "water_temperature",
                table: "sensor_readings");

            migrationBuilder.DropColumn(
                name: "gas_level_max",
                table: "alert_thresholds");

            migrationBuilder.DropColumn(
                name: "soil_moisture_max",
                table: "alert_thresholds");

            migrationBuilder.DropColumn(
                name: "soil_moisture_min",
                table: "alert_thresholds");

            migrationBuilder.DropColumn(
                name: "water_temp_max",
                table: "alert_thresholds");

            migrationBuilder.DropColumn(
                name: "water_temp_min",
                table: "alert_thresholds");

            migrationBuilder.AddColumn<string>(
                name: "model",
                table: "sensors",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "sensors",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "created_date", "model" },
                values: new object[] { new DateTime(2026, 4, 21, 8, 41, 29, 426, DateTimeKind.Utc).AddTicks(8469), "DHT22" });

            migrationBuilder.UpdateData(
                table: "users",
                keyColumn: "id",
                keyValue: 1,
                column: "password_hash",
                value: "$2a$11$/J1KZF4CFVFcLDbxH.RkmOOh0ZwLR35Fhdx61wzx.cPBffw.JJsbW");
        }
    }
}
