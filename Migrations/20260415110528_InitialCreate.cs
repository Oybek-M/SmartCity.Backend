using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartCity.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "organization_types",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    icon = table.Column<string>(type: "text", nullable: true),
                    color = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_organization_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "organizations",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    type_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    full_name = table.Column<string>(type: "text", nullable: true),
                    address = table.Column<string>(type: "text", nullable: true),
                    latitude = table.Column<double>(type: "double precision", nullable: true),
                    longitude = table.Column<double>(type: "double precision", nullable: true),
                    phone = table.Column<string>(type: "text", nullable: true),
                    responsible = table.Column<string>(type: "text", nullable: true),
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
                    table.PrimaryKey("pk_organizations", x => x.id);
                    table.ForeignKey(
                        name: "fk_organizations_organization_types_type_id",
                        column: x => x.type_id,
                        principalTable: "organization_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "buildings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    org_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    floors = table.Column<short>(type: "smallint", nullable: false),
                    total_rooms = table.Column<short>(type: "smallint", nullable: true),
                    year_built = table.Column<short>(type: "smallint", nullable: true),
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
                    table.PrimaryKey("pk_buildings", x => x.id);
                    table.ForeignKey(
                        name: "fk_buildings_organizations_org_id",
                        column: x => x.org_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    org_id = table.Column<int>(type: "integer", nullable: true),
                    name = table.Column<string>(type: "text", nullable: false),
                    email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    telegram_chat_id = table.Column<string>(type: "text", nullable: true),
                    last_login_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("pk_users", x => x.id);
                    table.ForeignKey(
                        name: "fk_users_organizations_org_id",
                        column: x => x.org_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "rooms",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    building_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    floor = table.Column<short>(type: "smallint", nullable: false),
                    room_number = table.Column<string>(type: "text", nullable: true),
                    area_m2 = table.Column<decimal>(type: "numeric", nullable: true),
                    room_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    capacity = table.Column<short>(type: "smallint", nullable: true),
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
                    table.PrimaryKey("pk_rooms", x => x.id);
                    table.ForeignKey(
                        name: "fk_rooms_buildings_building_id",
                        column: x => x.building_id,
                        principalTable: "buildings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sensors",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    room_id = table.Column<int>(type: "integer", nullable: false),
                    serial_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    token = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    nvs_secret = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    location_desc = table.Column<string>(type: "text", nullable: true),
                    installed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    firmware_ver = table.Column<string>(type: "text", nullable: true),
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
                    table.PrimaryKey("pk_sensors", x => x.id);
                    table.ForeignKey(
                        name: "fk_sensors_rooms_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "alert_thresholds",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sensor_id = table.Column<int>(type: "integer", nullable: true),
                    org_type_id = table.Column<int>(type: "integer", nullable: true),
                    temp_min = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    temp_max = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    humidity_min = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    humidity_max = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    offline_after_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alert_thresholds", x => x.id);
                    table.ForeignKey(
                        name: "fk_alert_thresholds_organization_types_org_type_id",
                        column: x => x.org_type_id,
                        principalTable: "organization_types",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_alert_thresholds_sensors_sensor_id",
                        column: x => x.sensor_id,
                        principalTable: "sensors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "alerts",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sensor_id = table.Column<int>(type: "integer", nullable: false),
                    alert_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    value = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    threshold = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    message = table.Column<string>(type: "text", nullable: true),
                    severity = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    is_resolved = table.Column<bool>(type: "boolean", nullable: false),
                    resolved_by_id = table.Column<int>(type: "integer", nullable: true),
                    resolved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alerts", x => x.id);
                    table.ForeignKey(
                        name: "fk_alerts_sensors_sensor_id",
                        column: x => x.sensor_id,
                        principalTable: "sensors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_alerts_users_resolved_by_id",
                        column: x => x.resolved_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "sensor_readings",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sensor_id = table.Column<int>(type: "integer", nullable: false),
                    temperature = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    humidity = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    recorded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sensor_readings", x => x.id);
                    table.ForeignKey(
                        name: "fk_sensor_readings_sensors_sensor_id",
                        column: x => x.sensor_id,
                        principalTable: "sensors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "alert_thresholds",
                columns: new[] { "id", "humidity_max", "humidity_min", "is_active", "offline_after_minutes", "org_type_id", "sensor_id", "temp_max", "temp_min", "updated_at" },
                values: new object[] { 1, 80m, 30m, true, 5, null, null, 30m, 16m, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.InsertData(
                table: "organization_types",
                columns: new[] { "id", "color", "icon", "name" },
                values: new object[,]
                {
                    { 1, "#f59e0b", "baby", "Bog'cha" },
                    { 2, "#3b82f6", "school", "Maktab" },
                    { 3, "#8b5cf6", "building", "Davlat tashkiloti" }
                });

            migrationBuilder.InsertData(
                table: "users",
                columns: new[] { "id", "created_date", "creator_id", "deleted_date", "deletor_id", "edited_date", "editor_id", "email", "is_active", "is_deleted", "last_login_at", "name", "org_id", "password_hash", "role", "telegram_chat_id" },
                values: new object[] { 1, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, null, "oybek@gmail.com", true, false, null, "Oybek", null, "$2a$11$oyuE3jTVcgF0PyoPQROUEu1bTrkDV.enwfUcxk/7WTQ7XPAGSETrW", "developer", null });

            migrationBuilder.InsertData(
                table: "organizations",
                columns: new[] { "id", "address", "created_date", "creator_id", "deleted_date", "deletor_id", "edited_date", "editor_id", "full_name", "is_active", "is_deleted", "latitude", "longitude", "name", "phone", "responsible", "type_id" },
                values: new object[] { 1, "Andijon sh., Navoi ko'chasi 5", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, null, "Andijon 1-umumiy o'rta ta'lim maktabi", true, false, 40.7821, 72.344200000000001, "1-maktab", null, null, 2 });

            migrationBuilder.InsertData(
                table: "buildings",
                columns: new[] { "id", "created_date", "creator_id", "deleted_date", "deletor_id", "edited_date", "editor_id", "floors", "is_active", "is_deleted", "name", "org_id", "total_rooms", "year_built" },
                values: new object[] { 1, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, null, (short)3, true, false, "Asosiy bino", 1, null, null });

            migrationBuilder.InsertData(
                table: "rooms",
                columns: new[] { "id", "area_m2", "building_id", "capacity", "created_date", "creator_id", "deleted_date", "deletor_id", "edited_date", "editor_id", "floor", "is_active", "is_deleted", "name", "room_number", "room_type" },
                values: new object[] { 1, null, 1, null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, null, (short)1, true, false, "1-sinf xonasi", "101", "classroom" });

            migrationBuilder.InsertData(
                table: "sensors",
                columns: new[] { "id", "created_date", "creator_id", "deleted_date", "deletor_id", "edited_date", "editor_id", "firmware_ver", "installed_at", "is_active", "is_deleted", "last_seen_at", "location_desc", "model", "nvs_secret", "room_id", "serial_number", "token" },
                values: new object[] { 1, new DateTime(2026, 4, 15, 11, 5, 27, 964, DateTimeKind.Utc).AddTicks(4103), null, null, null, null, null, null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), true, false, null, "Shimoliy devor", "DHT22", "esp32_device_secret_2026", 1, "ESP32-TEST-001", "sk_test_smartcity_2026" });

            migrationBuilder.CreateIndex(
                name: "ix_alert_thresholds_org_type_id",
                table: "alert_thresholds",
                column: "org_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_alert_thresholds_sensor_id",
                table: "alert_thresholds",
                column: "sensor_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_alerts_is_resolved_created_at",
                table: "alerts",
                columns: new[] { "is_resolved", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_alerts_resolved_by_id",
                table: "alerts",
                column: "resolved_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_alerts_sensor_id",
                table: "alerts",
                column: "sensor_id");

            migrationBuilder.CreateIndex(
                name: "ix_buildings_is_deleted",
                table: "buildings",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_buildings_org_id",
                table: "buildings",
                column: "org_id");

            migrationBuilder.CreateIndex(
                name: "ix_organizations_is_deleted",
                table: "organizations",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_organizations_type_id",
                table: "organizations",
                column: "type_id");

            migrationBuilder.CreateIndex(
                name: "ix_rooms_building_id",
                table: "rooms",
                column: "building_id");

            migrationBuilder.CreateIndex(
                name: "ix_rooms_is_deleted",
                table: "rooms",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_sensor_readings_recorded_at",
                table: "sensor_readings",
                column: "recorded_at");

            migrationBuilder.CreateIndex(
                name: "ix_sensor_readings_sensor_id_recorded_at",
                table: "sensor_readings",
                columns: new[] { "sensor_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "ix_sensors_is_deleted",
                table: "sensors",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_sensors_room_id",
                table: "sensors",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "ix_sensors_serial_number",
                table: "sensors",
                column: "serial_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sensors_token",
                table: "sensors",
                column: "token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_org_id",
                table: "users",
                column: "org_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alert_thresholds");

            migrationBuilder.DropTable(
                name: "alerts");

            migrationBuilder.DropTable(
                name: "sensor_readings");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "sensors");

            migrationBuilder.DropTable(
                name: "rooms");

            migrationBuilder.DropTable(
                name: "buildings");

            migrationBuilder.DropTable(
                name: "organizations");

            migrationBuilder.DropTable(
                name: "organization_types");
        }
    }
}
