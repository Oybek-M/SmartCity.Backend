using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Import.Modules;

public class ProtectedTreeImportModule(IServiceScopeFactory scopeFactory) : IImportModule
{
    public string Key => "daraxt";

    public IReadOnlyList<FieldDef> Fields { get; } =
    [
        new("tur",        ["Tur", "Daraxt nomi", "Наименование", "tree_type"],                  FieldType.Text,   true),
        new("joylashuv",  ["Joylashuv", "Manzil", "Местоположение", "location"],               FieldType.Text,   false),
        new("yoshi",      ["Yoshi", "Возраст", "age"],                                          FieldType.Number, false),
        new("balandlik",  ["Balandlik (m)", "Balandlik", "Высота", "height"],                   FieldType.Number, false),
        new("qalinlik",   ["Qalinlik (sm)", "Qalinlik", "Диаметр", "trunk"],                    FieldType.Number, false),
        new("holati",     ["Holati", "Статус", "status"],                                       FieldType.Text,   false),
        new("gps",        ["GPS", "Koordinata", "Координаты", "lat_lon"],                       FieldType.Gps,    false),
        new("eko_raqam",  ["Eko raqam", "Eko №", "Экономический номер", "eco_number"],          FieldType.Text,   false),
        new("sabab",      ["Himoya sababi", "Sabab", "Причина охраны", "reason"],               FieldType.Text,   false),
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

        foreach (var row in rows)
        {
            var treeType = row.GetValueOrDefault("tur")?.Trim();
            if (string.IsNullOrWhiteSpace(treeType)) { skipped++; continue; }

            var ecoNum = row.GetValueOrDefault("eko_raqam")?.Trim();

            var existing = (ecoNum != null
                ? db.ProtectedTrees.Local.FirstOrDefault(t => t.EcoNumber == ecoNum && t.OrgId == orgId)
                    ?? await db.ProtectedTrees.FirstOrDefaultAsync(t => t.EcoNumber == ecoNum && t.OrgId == orgId, ct)
                : null)
                ?? db.ProtectedTrees.Local.FirstOrDefault(t => t.TreeType == treeType && t.OrgId == orgId)
                ?? await db.ProtectedTrees.FirstOrDefaultAsync(t => t.TreeType == treeType && t.OrgId == orgId, ct);

            ProtectedTree tree = existing ?? new ProtectedTree
            {
                OrgId = orgId,
                IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
            };

            tree.TreeType  = treeType;
            if (row.TryGetValue("holati",    out var holati))   tree.Status    = holati?.Trim() ?? tree.Status;
            if (row.TryGetValue("joylashuv", out var loc))      tree.Location  = loc?.Trim();
            if (row.TryGetValue("eko_raqam", out var eco))      tree.EcoNumber = eco?.Trim();
            if (row.TryGetValue("sabab",     out var reason))   tree.Reason    = reason?.Trim();

            if (row.TryGetValue("yoshi",     out var ageRaw) && ageRaw != null
                && int.TryParse(ageRaw, out var age))
                tree.Age = age;

            if (row.TryGetValue("balandlik", out var heightRaw) && heightRaw != null
                && double.TryParse(heightRaw, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var height))
                tree.HeightM = height;

            if (row.TryGetValue("qalinlik",  out var trunkRaw) && trunkRaw != null
                && double.TryParse(trunkRaw, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var trunk))
                tree.TrunkCm = trunk;

            if (row.TryGetValue("gps", out var gpsRaw) && gpsRaw != null)
            {
                var gps = GpsParser.TryParse(gpsRaw);
                if (gps != null) { tree.Lat = gps.Lat; tree.Lon = gps.Lon; }
            }

            if (existing == null) { db.ProtectedTrees.Add(tree); inserted++; }
            else { tree.EditedDate = DateTime.UtcNow; updated++; }
        }

        await db.SaveChangesAsync(ct);
        return new CommitResult(inserted, updated, skipped, errors);
    }
}
