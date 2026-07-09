using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Import.Modules;

public class QabristonImportModule(IServiceScopeFactory scopeFactory) : IImportModule
{
    public string Key => "qabriston";

    public IReadOnlyList<FieldDef> Fields { get; } =
    [
        new("nomi",      ["Nomi", "Nom", "Название", "name"],                             FieldType.Text,   true),
        new("tuman",     ["Tuman", "Район", "district"],                                  FieldType.Text,   true),
        new("gps",       ["GPS", "Koordinata", "Координаты", "lat_lon", "location"],       FieldType.Gps,    false),
        new("maydoni",   ["Maydoni (ga)", "Maydon", "Площадь", "area"],                    FieldType.Number, false),
        new("qabrlar",   ["Qabrlar soni", "Qabrlar", "Количество могил", "graves"],        FieldType.Number, false),
        new("mas_ism",   ["Mas'ul ismi", "Mas'ul", "Ответственный", "manager"],            FieldType.Text,   false),
        new("mas_tel",   ["Mas'ul telefon", "Telefon", "Телефон", "phone"],                FieldType.Text,   false),
        new("izoh",      ["Izoh", "Eslatma", "Примечание", "note"],                        FieldType.Text,   false),
    ];

    public async Task<CommitResult> CommitAsync(
        IReadOnlyList<Dictionary<string, string?>> rows,
        CommitOptions options,
        int orgId,
        CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        int inserted = 0, updated = 0, skipped = 0;
        var errors = new List<RowError>();

        foreach (var (row, i) in rows.Select((r, i) => (r, i)))
        {
            var name = row.GetValueOrDefault("nomi")?.Trim();
            if (string.IsNullOrWhiteSpace(name)) { skipped++; continue; }

            var existing = db.Cemeteries.Local.FirstOrDefault(c => c.Name == name && c.OrgId == orgId)
                        ?? await db.Cemeteries.FirstOrDefaultAsync(c => c.Name == name && c.OrgId == orgId, ct);

            Cemetery cemetery = existing ?? new Cemetery
            {
                OrgId = orgId,
                IsActive = true, IsDeleted = false,
                CreatedDate = DateTime.UtcNow
            };

            cemetery.Name     = name;
            cemetery.District = row.GetValueOrDefault("tuman")?.Trim() ?? "";

            if (row.TryGetValue("gps", out var gpsRaw) && gpsRaw != null)
            {
                var gps = GpsParser.TryParse(gpsRaw);
                if (gps != null) { cemetery.Lat = gps.Lat; cemetery.Lon = gps.Lon; }
            }

            if (row.TryGetValue("maydoni", out var areaRaw) && areaRaw != null
                && double.TryParse(areaRaw, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var area))
                cemetery.AreaHa = area;

            if (row.TryGetValue("qabrlar", out var gravesRaw) && gravesRaw != null
                && int.TryParse(gravesRaw, out var graves))
                cemetery.GraveCount = graves;

            if (row.TryGetValue("mas_ism", out var mgrName)) cemetery.ManagerName  = mgrName?.Trim();
            if (row.TryGetValue("mas_tel", out var mgrTel))  cemetery.ManagerPhone = mgrTel?.Trim();
            if (row.TryGetValue("izoh",    out var notes))   cemetery.Notes        = notes?.Trim();

            if (existing == null)
            {
                db.Cemeteries.Add(cemetery);
                inserted++;
            }
            else
            {
                cemetery.EditedDate = DateTime.UtcNow;
                updated++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new CommitResult(inserted, updated, skipped, errors);
    }
}
