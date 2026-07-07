using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Import.Modules;

public class EmployeeImportModule(IServiceScopeFactory scopeFactory) : IImportModule
{
    public string Key => "xodim";

    public IReadOnlyList<FieldDef> Fields { get; } =
    [
        new("fullname",  ["F.I.Sh.", "Ism Familiya", "ФИО", "full_name"],           FieldType.Text, true),
        new("lavozim",   ["Lavozim", "Должность", "position"],                      FieldType.Text, true),
        new("bolim",     ["Bo'lim", "Отдел", "department"],                         FieldType.Text, false),
        new("tugilgan",  ["Tug'ilgan sana", "Дата рождения", "birth_date"],         FieldType.Date, false),
        new("manzil",    ["Manzil", "Адрес", "address"],                            FieldType.Text, false),
        new("telefon",   ["Telefon", "Телефон", "phone"],                           FieldType.Text, false),
        new("kocha",     ["Biriktirilgan ko'cha", "Ko'cha", "Улица", "street"],      FieldType.Text, false),
        new("masofa",    ["Masofa (metr)", "Masofa", "Расстояние", "distance_m"],    FieldType.Number, false),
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
            var fullName = row.GetValueOrDefault("fullname")?.Trim();
            var position = row.GetValueOrDefault("lavozim")?.Trim();
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(position)) { skipped++; continue; }

            var existing = db.Employees.Local.FirstOrDefault(e => e.FullName == fullName && e.OrgId == orgId)
                        ?? await db.Employees.FirstOrDefaultAsync(e => e.FullName == fullName && e.OrgId == orgId, ct);

            Employee employee = existing ?? new Employee
            {
                OrgId = orgId,
                IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
            };

            employee.FullName = fullName;
            employee.Position = position;

            if (row.TryGetValue("bolim",   out var dept))    employee.Department  = dept?.Trim() ?? employee.Department;
            if (row.TryGetValue("manzil",  out var address)) employee.Address     = address?.Trim();
            if (row.TryGetValue("telefon", out var phone))   employee.PhoneNumber = phone?.Trim();

            if (row.TryGetValue("tugilgan", out var birthRaw) && birthRaw != null
                && DateTime.TryParse(birthRaw, out var birth))
                employee.BirthDate = birth;

            if (row.TryGetValue("kocha", out var street)) employee.AssignedStreet = street?.Trim();

            if (row.TryGetValue("masofa", out var distRaw) && distRaw != null
                && double.TryParse(distRaw, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var dist))
                employee.AssignedDistanceM = dist;

            if (existing == null) { db.Employees.Add(employee); inserted++; }
            else { employee.EditedDate = DateTime.UtcNow; updated++; }
        }

        await db.SaveChangesAsync(ct);
        return new CommitResult(inserted, updated, skipped, errors);
    }
}
