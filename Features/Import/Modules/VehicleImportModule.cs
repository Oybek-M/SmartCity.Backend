using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Import.Modules;

public class VehicleImportModule(IServiceScopeFactory scopeFactory) : IImportModule
{
    public string Key => "transport";

    public IReadOnlyList<FieldDef> Fields { get; } =
    [
        new("toifa",   ["Toifasi", "Toifa", "Категория", "category"],                            FieldType.Text,   true),
        new("nomi",    ["Nomi", "Транспорт", "name"],                                            FieldType.Text,   true),
        new("modeli",  ["Modeli", "Model", "Марка/Модель", "model"],                             FieldType.Text,   false),
        new("yili",    ["Yili", "Ishlab chiqarilgan yil", "Год выпуска", "year"],                FieldType.Number, false),
        new("raqami",  ["Davlat raqami", "Raqam", "Госномер", "plate"],                          FieldType.Text,   false),
        new("holati",  ["Holati", "Ишлайдими", "Статус", "working"],                             FieldType.Text,   false),
        new("izoh",    ["Izoh", "Eslatma", "Примечание", "note"],                                FieldType.Text,   false),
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
            var name     = row.GetValueOrDefault("nomi")?.Trim();
            var category = row.GetValueOrDefault("toifa")?.Trim();
            if (string.IsNullOrWhiteSpace(name)) { skipped++; continue; }

            var plate = row.GetValueOrDefault("raqami")?.Trim();

            var existing = (plate != null
                ? db.Vehicles.Local.FirstOrDefault(v => v.PlateNumber == plate && v.OrgId == orgId)
                    ?? await db.Vehicles.FirstOrDefaultAsync(v => v.PlateNumber == plate && v.OrgId == orgId, ct)
                : null)
                ?? db.Vehicles.Local.FirstOrDefault(v => v.Name == name && v.Category == category && v.OrgId == orgId)
                ?? await db.Vehicles.FirstOrDefaultAsync(v => v.Name == name && v.Category == category && v.OrgId == orgId, ct);

            Vehicle vehicle = existing ?? new Vehicle
            {
                OrgId = orgId,
                IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
            };

            vehicle.Name     = name;
            vehicle.Category = category ?? vehicle.Category;

            if (row.TryGetValue("modeli", out var model)) vehicle.Model       = model?.Trim() ?? vehicle.Model;
            if (row.TryGetValue("raqami", out var pNum))  vehicle.PlateNumber = pNum?.Trim();
            if (row.TryGetValue("izoh",   out var notes)) vehicle.Notes       = notes?.Trim();

            if (row.TryGetValue("yili",   out var yearRaw) && yearRaw != null
                && int.TryParse(yearRaw, out var year))
                vehicle.ManufactureYear = year;

            if (row.TryGetValue("holati", out var workingRaw) && workingRaw != null)
            {
                var w = workingRaw.Trim().ToLowerInvariant();
                vehicle.IsWorking = w is "ha" or "yes" or "true" or "1" or "ishlamoqda" or "работает";
            }

            if (existing == null) { db.Vehicles.Add(vehicle); inserted++; }
            else { vehicle.EditedDate = DateTime.UtcNow; updated++; }
        }

        await db.SaveChangesAsync(ct);
        return new CommitResult(inserted, updated, skipped, errors);
    }
}
