using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <summary>
    /// Andijon tumani uchun 4 ta kommunal/ijtimoiy tashkilot turi va ularga mos
    /// tashkilotlar (mas'ul shaxslari bilan) qo'shiladi.
    ///
    /// DIQQAT: EF avtomatik scaffold qilgan UpdateData operatsiyalari ATAYLAB
    /// olib tashlandi — ular seed'dagi non-deterministik qiymatlar (BCrypt hash,
    /// DateTime.UtcNow) tufayli paydo bo'lgan va productiondagi admin foydalanuvchi
    /// parolini qayta yozib yuborar edi.
    ///
    /// SQL idempotent (NOT EXISTS) va aniq id ishlatmaydi — identity sequence
    /// buzilmaydi, qayta ishga tushirish xavfsiz.
    /// </summary>
    public partial class AddUtilityOrgTypesAndOrgs : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ── 1. Yangi tashkilot turlari ────────────────────────────────
            migrationBuilder.Sql(@"
INSERT INTO organization_types (name, icon, color, is_citizen_facing, sector)
SELECT v.name, v.icon, v.color, v.facing, v.sector
FROM (VALUES
    ('Gaz ta''minoti', 'flame',       '#ea580c', true, 'Kommunal'),
    ('Tibbiyot',       'stethoscope', '#dc2626', true, 'Sog''liqni saqlash'),
    ('Bandlik',        'briefcase',   '#2563eb', true, 'Ijtimoiy'),
    ('Suv ta''minoti', 'droplet',     '#0891b2', true, 'Kommunal')
) AS v(name, icon, color, facing, sector)
WHERE NOT EXISTS (
    SELECT 1 FROM organization_types t WHERE t.name = v.name
);");

            // ── 2. Andijon tumani uchun tashkilotlar ──────────────────────
            migrationBuilder.Sql(@"
INSERT INTO organizations
    (type_id, name, full_name, district, phone, responsible, is_active, is_deleted, created_date)
SELECT t.id, v.name, v.full_name, 'Andijon tumani', v.phone, v.responsible,
       true, false, (now() AT TIME ZONE 'utc')
FROM (VALUES
    ('Gaz ta''minoti', 'Tuman gaz', 'Andijon tumani gaz ta''minoti',
     '+998914826858', 'Dildora Djalilova'),
    ('Tibbiyot',       'Tibbiyot',  'Andijon tumani tibbiyot birlashmasi',
     '+998914814666', 'Shukurllayev Axmadillo'),
    ('Bandlik',        'Bandlik',   'Andijon tumani bandlikka ko''maklashish markazi',
     '+998930051570', 'Vahobov Otabek'),
    ('Suv ta''minoti', 'Suv',       'Andijon tumani suv ta''minoti',
     '+998932546646', 'Saidxonov Umidjon')
) AS v(type_name, name, full_name, phone, responsible)
JOIN organization_types t ON t.name = v.type_name
WHERE NOT EXISTS (
    SELECT 1 FROM organizations o
    WHERE o.name = v.name AND o.district = 'Andijon tumani' AND NOT o.is_deleted
);");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM organizations
WHERE district = 'Andijon tumani'
  AND name IN ('Tuman gaz', 'Tibbiyot', 'Bandlik', 'Suv');");

            migrationBuilder.Sql(@"
DELETE FROM organization_types
WHERE name IN ('Gaz ta''minoti', 'Tibbiyot', 'Bandlik', 'Suv ta''minoti')
  AND NOT EXISTS (
      SELECT 1 FROM organizations o WHERE o.type_id = organization_types.id
  );");
        }
    }
}
