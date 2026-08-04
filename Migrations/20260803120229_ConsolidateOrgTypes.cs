using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartCity.Api.Migrations
{
    /// <summary>
    /// Tashkilot turlarini umumiylashtirilgan 8 ta toifaga keltiradi:
    /// Organ, Kamunal, Iqtisod, Obodon, Tibbiyot, Hokimyat, Maktab, Boxcha.
    ///
    /// DIQQAT: EF avtomatik scaffold qilgan UpdateData operatsiyalari ATAYLAB
    /// olib tashlandi (created_date/password_hash non-deterministic seed'lar) —
    /// AddUtilityOrgTypesAndOrgs migratsiyasidagi bilan bir xil sabab.
    ///
    /// SQL nom bo'yicha ishlaydi va idempotent — qayta ishga tushirish xavfsiz.
    /// </summary>
    public partial class ConsolidateOrgTypes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ── 1. Mavjud turlarni yangi nomlarga o'zgartirish ────────────
            migrationBuilder.Sql(@"
UPDATE organization_types SET name = 'Boxcha'   WHERE name = 'Bog''cha';
UPDATE organization_types SET name = 'Hokimyat' WHERE name = 'Davlat tashkiloti';
UPDATE organization_types SET name = 'Obodon'   WHERE name = 'Obodonlashtirish boshqarmasi';
UPDATE organization_types SET name = 'Kamunal'  WHERE name = 'Gaz ta''minoti';
UPDATE organization_types SET name = 'Iqtisod'  WHERE name = 'Bandlik';
");

            // ── 2. 'Suv ta'minoti' ni 'Kamunal' bilan birlashtirish ───────
            migrationBuilder.Sql(@"
UPDATE organizations
SET type_id = (SELECT id FROM organization_types WHERE name = 'Kamunal')
WHERE type_id = (SELECT id FROM organization_types WHERE name = 'Suv ta''minoti');

DELETE FROM organization_types WHERE name = 'Suv ta''minoti';
");

            // ── 3. Yangi 'Organ' turini qo'shish (agar hali bo'lmasa) ─────
            migrationBuilder.Sql(@"
INSERT INTO organization_types (name, icon, color, is_citizen_facing, sector)
SELECT 'Organ', 'landmark', '#475569', true, 'Boshqa'
WHERE NOT EXISTS (SELECT 1 FROM organization_types WHERE name = 'Organ');
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM organization_types
WHERE name = 'Organ'
  AND NOT EXISTS (SELECT 1 FROM organizations o WHERE o.type_id = organization_types.id);

UPDATE organization_types SET name = 'Bog''cha'                     WHERE name = 'Boxcha';
UPDATE organization_types SET name = 'Davlat tashkiloti'            WHERE name = 'Hokimyat';
UPDATE organization_types SET name = 'Obodonlashtirish boshqarmasi' WHERE name = 'Obodon';
UPDATE organization_types SET name = 'Gaz ta''minoti'               WHERE name = 'Kamunal';
UPDATE organization_types SET name = 'Bandlik'                      WHERE name = 'Iqtisod';

INSERT INTO organization_types (name, icon, color, is_citizen_facing, sector)
SELECT 'Suv ta''minoti', 'droplet', '#0891b2', true, 'Kommunal'
WHERE NOT EXISTS (SELECT 1 FROM organization_types WHERE name = 'Suv ta''minoti');
");
        }
    }
}
