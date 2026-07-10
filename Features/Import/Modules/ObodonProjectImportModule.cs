using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Import.Modules;

public class ObodonProjectImportModule(IServiceScopeFactory scopeFactory) : IImportModule
{
    public string Key => "loyiha";

    public IReadOnlyList<FieldDef> Fields { get; } =
    [
        new("nomi",       ["Loyiha nomi", "Nomi", "Название", "name"],                         FieldType.Text,   true),
        new("tur",        ["Tur", "Tип", "type"],                                               FieldType.Text,   false),
        new("holati",     ["Holati", "Статус", "status"],                                       FieldType.Text,   false),
        new("bajarildi",  ["Bajarildi (%)", "Bajarildi", "Процент", "progress"],               FieldType.Number, false),
        new("byudjet",    ["Byudjet", "Бюджет", "budget"],                                     FieldType.Number, false),
        new("sarflangan", ["Sarflangan", "Потрачено", "spent"],                                 FieldType.Number, false),
        new("joylashuv",  ["Joylashuv", "Manzil", "Местоположение", "location"],               FieldType.Text,   false),
        new("gps",        ["GPS", "Koordinata", "Координаты", "lat_lon"],                       FieldType.Gps,    false),
        new("muddat",     ["Muddat", "Срок", "Deadline", "deadline"],                           FieldType.Date,   false),
        new("masul",      ["Mas'ul", "Javobgar", "Ответственный", "responsible"],               FieldType.Text,   false),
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
            var name = row.GetValueOrDefault("nomi")?.Trim();
            if (string.IsNullOrWhiteSpace(name)) { skipped++; continue; }

            var existing = db.ObodonProjects.Local.FirstOrDefault(p => p.Name == name && p.OrgId == orgId)
                        ?? await db.ObodonProjects.FirstOrDefaultAsync(p => p.Name == name && p.OrgId == orgId, ct);

            ObodonProject project = existing ?? new ObodonProject
            {
                OrgId = orgId,
                IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
            };

            project.Name = name;

            if (row.TryGetValue("tur",        out var tur))        project.Type        = tur?.Trim();
            if (row.TryGetValue("holati",     out var holati))     project.Status      = holati?.Trim() ?? project.Status;
            if (row.TryGetValue("joylashuv",  out var loc))        project.Location    = loc?.Trim();
            if (row.TryGetValue("masul",      out var resp))       project.Responsible = resp?.Trim();

            if (row.TryGetValue("bajarildi",  out var progressRaw) && progressRaw != null
                && int.TryParse(progressRaw, out var pct))
                project.Progress = Math.Clamp(pct, 0, 100);

            if (row.TryGetValue("byudjet",    out var budgetRaw) && budgetRaw != null
                && decimal.TryParse(budgetRaw, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var budget))
                project.Budget = budget;

            if (row.TryGetValue("sarflangan", out var spentRaw) && spentRaw != null
                && decimal.TryParse(spentRaw, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var spent))
                project.Spent = spent;

            if (row.TryGetValue("gps", out var gpsRaw) && gpsRaw != null)
            {
                var gps = GpsParser.TryParse(gpsRaw);
                if (gps != null) { project.Lat = gps.Lat; project.Lon = gps.Lon; }
            }

            if (row.TryGetValue("muddat", out var deadlineRaw) && deadlineRaw != null
                && DateTime.TryParse(deadlineRaw, out var deadline))
                // Postgres "timestamptz" faqat Kind=Utc qabul qiladi — Excel'dan kelgan sana Unspecified bo'ladi.
                project.Deadline = DateTime.SpecifyKind(deadline, DateTimeKind.Utc);

            if (existing == null) { db.ObodonProjects.Add(project); inserted++; }
            else { project.EditedDate = DateTime.UtcNow; updated++; }
        }

        await db.SaveChangesAsync(ct);
        return new CommitResult(inserted, updated, skipped, errors);
    }
}
