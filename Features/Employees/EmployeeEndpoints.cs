using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Employees;

public static class EmployeeEndpoints
{
    // Frontend sana-picker'dan Kind=Unspecified DateTime keladi — Postgres "timestamptz" faqat UTC qabul qiladi.
    private static DateTime? ToUtc(DateTime? d) => d.HasValue ? DateTime.SpecifyKind(d.Value, DateTimeKind.Utc) : null;

    // Obodonlashtirish tashkilotlari uchun Bo'lim qiymati tashkilotning DepartmentLabel
    // ro'yxatidan bo'lishi shart (erkin matnga yo'l qo'yilmaydi). Boshqa sektorlar cheklanmagan.
    private static async Task<string?> ValidateDepartmentAsync(int orgId, string? department, AppDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(department)) return null;

        var sector = await db.Organizations.Where(o => o.Id == orgId).Select(o => o.Type!.Sector).FirstOrDefaultAsync(ct);
        if (sector != "Obodonlashtirish") return null;

        var exists = await db.DepartmentLabels.AnyAsync(d => d.OrgId == orgId && d.Name == department, ct);
        return exists ? null : "Bo'lim nomi ro'yxatdagi qiymatlardan biri bo'lishi kerak";
    }

    public static IEndpointRouteBuilder MapEmployeeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").RequireAuthorization("AllAuthenticated");

        group.MapGet("/", async (
            AppDbContext db,
            ClaimsPrincipal user,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] string? department = null,
            [FromQuery] int? orgId = null,
            [FromQuery] string? sector = null,
            [FromQuery] string? district = null,
            [FromQuery] string? sortBy = null,
            [FromQuery] string? sortDir = null,
            CancellationToken ct = default) =>
        {
            // Xavfsizlik: page/pageSize kiritilgan qiymatlar cheksiz katta bo'lishi mumkin
            // (DoS/performance xatarini oldini olish uchun cheklovlar).
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var q = db.Employees.Include(e => e.Org).ThenInclude(o => o.Type).AsQueryable();

            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue) return Results.Ok(new { total = 0, page, pageSize, items = Array.Empty<object>() });
                q = q.Where(e => e.OrgId == myOrgId.Value);
            }
            else if (orgId.HasValue)
            {
                q = q.Where(e => e.OrgId == orgId.Value);
            }

            if (!string.IsNullOrWhiteSpace(sector))
                q = q.Where(e => e.Org.Type.Sector == sector);

            if (!string.IsNullOrWhiteSpace(district))
                q = q.Where(e => e.Org.District == district);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                q = q.Where(e =>
                    e.FullName.ToLower().Contains(s) ||
                    e.Position.ToLower().Contains(s) ||
                    e.Department.ToLower().Contains(s) ||
                    e.Org.Name.ToLower().Contains(s) ||
                    (e.PhoneNumber != null && e.PhoneNumber.ToLower().Contains(s)));
            }

            if (!string.IsNullOrWhiteSpace(department))
                q = q.Where(e => e.Department == department);

            var total = await q.CountAsync(ct);

            var desc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
            q = (sortBy?.ToLowerInvariant()) switch
            {
                "fullname"   => desc ? q.OrderByDescending(e => e.FullName)      : q.OrderBy(e => e.FullName),
                "position"   => desc ? q.OrderByDescending(e => e.Position)      : q.OrderBy(e => e.Position),
                "department" => desc ? q.OrderByDescending(e => e.Department)    : q.OrderBy(e => e.Department),
                "orgname"    => desc ? q.OrderByDescending(e => e.Org.Name)      : q.OrderBy(e => e.Org.Name),
                "birthdate"  => desc ? q.OrderByDescending(e => e.BirthDate)     : q.OrderBy(e => e.BirthDate),
                "phone"      => desc ? q.OrderByDescending(e => e.PhoneNumber)   : q.OrderBy(e => e.PhoneNumber),
                "address"    => desc ? q.OrderByDescending(e => e.Address)      : q.OrderBy(e => e.Address),
                _            => q.OrderBy(e => e.Department).ThenBy(e => e.FullName),
            };

            var items = await q
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(e => new
                {
                    e.Id, e.OrgId, OrgName = e.Org.Name,
                    e.FullName, e.Position, e.Department, e.BirthDate, e.Address, e.PhoneNumber,
                    e.AssignedStreet, e.AssignedDistanceM
                })
                .ToListAsync(ct);

            return Results.Ok(new { total, page, pageSize, items });
        });

        group.MapGet("/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var e = await db.Employees.Include(x => x.Org)
                .Where(x => x.Id == id)
                .Select(x => new { x.Id, x.OrgId, OrgName = x.Org.Name, x.FullName, x.Position, x.Department, x.BirthDate, x.Address, x.PhoneNumber })
                .FirstOrDefaultAsync(ct);
            if (e is null) return Results.NotFound();
            if (!user.CanAccessOrg(e.OrgId)) return Results.Forbid();
            return Results.Ok(e);
        });

        group.MapGet("/stats", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var q = db.Employees.AsQueryable();
            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue) return Results.Ok(new { total = 0, byDepartment = Array.Empty<object>() });
                q = q.Where(e => e.OrgId == myOrgId.Value);
            }

            var total = await q.CountAsync(ct);
            var byDept = await q
                .GroupBy(e => e.Department)
                .Select(g => new { department = g.Key, count = g.Count() })
                .ToListAsync(ct);
            return Results.Ok(new { total, byDepartment = byDept });
        });

        group.MapGet("/export", async (AppDbContext db, ClaimsPrincipal user, [FromQuery] int? orgId, CancellationToken ct) =>
        {
            var q = db.Employees.Include(e => e.Org).AsQueryable();
            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue) return Results.Forbid();
                q = q.Where(e => e.OrgId == myOrgId.Value);
            }
            else if (orgId.HasValue)
            {
                q = q.Where(e => e.OrgId == orgId.Value);
            }

            var items = await q.OrderBy(e => e.Department).ThenBy(e => e.FullName).ToListAsync(ct);
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Xodimlar");
            string[] hdrs = ["#", "Tashkilot", "F.I.Sh.", "Lavozim", "Bo'lim", "Tug'ilgan sana", "Manzil", "Telefon"];
            for (var i = 0; i < hdrs.Length; i++) ws.Cell(1, i + 1).Value = hdrs[i];
            ws.Row(1).Style.Font.Bold = true;
            for (var r = 0; r < items.Count; r++)
            {
                var e = items[r]; var row = r + 2;
                ws.Cell(row, 1).Value = r + 1; ws.Cell(row, 2).Value = e.Org?.Name ?? "";
                ws.Cell(row, 3).Value = e.FullName; ws.Cell(row, 4).Value = e.Position;
                ws.Cell(row, 5).Value = e.Department;
                ws.Cell(row, 6).Value = e.BirthDate?.ToString("yyyy-MM-dd");
                ws.Cell(row, 7).Value = e.Address ?? ""; ws.Cell(row, 8).Value = e.PhoneNumber ?? "";
            }
            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream(); wb.SaveAs(ms);
            const string xlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            return Results.File(ms.ToArray(), xlsxMime, "xodimlar.xlsx");
        });

        var write = app.MapGroup("").RequireAuthorization("OrgManage");

        write.MapPost("/", async (
            [FromBody] EmployeeUpsertDto dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!user.CanAccessOrg(dto.OrgId)) return Results.Forbid();
            if (!await db.Organizations.AnyAsync(o => o.Id == dto.OrgId, ct))
                return Results.BadRequest(new { error = "Tashkilot topilmadi" });
            var deptError = await ValidateDepartmentAsync(dto.OrgId, dto.Department, db, ct);
            if (deptError != null) return Results.BadRequest(new { error = deptError });
            if (!string.IsNullOrWhiteSpace(dto.PhoneNumber) &&
                await db.Employees.AnyAsync(x => x.PhoneNumber == dto.PhoneNumber, ct))
                return Results.Conflict(new { error = "Bu telefon raqami boshqa xodimda allaqachon mavjud" });

            var e = new Employee
            {
                OrgId = dto.OrgId,
                FullName = dto.FullName, Position = dto.Position, Department = dto.Department ?? "",
                BirthDate = ToUtc(dto.BirthDate), Address = dto.Address, PhoneNumber = dto.PhoneNumber,
                IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
            };
            db.Employees.Add(e);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/employees/{e.Id}", e);
        });

        write.MapPut("/{id:int}", async (
            int id, [FromBody] EmployeeUpsertDto dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var e = await db.Employees.FindAsync([id], ct);
            if (e is null) return Results.NotFound();
            if (!user.CanAccessOrg(e.OrgId)) return Results.Forbid();

            // Faqat global admin xodimni boshqa tashkilotga o'tkaza oladi
            if (user.IsGlobalAdmin() && dto.OrgId != e.OrgId)
            {
                if (!await db.Organizations.AnyAsync(o => o.Id == dto.OrgId, ct))
                    return Results.BadRequest(new { error = "Tashkilot topilmadi" });
                e.OrgId = dto.OrgId;
            }

            var deptError = await ValidateDepartmentAsync(e.OrgId, dto.Department, db, ct);
            if (deptError != null) return Results.BadRequest(new { error = deptError });
            if (!string.IsNullOrWhiteSpace(dto.PhoneNumber) &&
                await db.Employees.AnyAsync(x => x.PhoneNumber == dto.PhoneNumber && x.Id != id, ct))
                return Results.Conflict(new { error = "Bu telefon raqami boshqa xodimda allaqachon mavjud" });

            e.FullName = dto.FullName; e.Position = dto.Position; e.Department = dto.Department ?? "";
            e.BirthDate = ToUtc(dto.BirthDate); e.Address = dto.Address; e.PhoneNumber = dto.PhoneNumber;
            e.EditedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(e);
        });

        write.MapDelete("/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var e = await db.Employees.FindAsync([id], ct);
            if (e is null) return Results.NotFound();
            if (!user.CanAccessOrg(e.OrgId)) return Results.Forbid();

            e.IsDeleted = true; e.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }
}

public record EmployeeUpsertDto(
    int OrgId,
    string FullName,
    string Position,
    string Department,
    DateTime? BirthDate,
    string? Address,
    string? PhoneNumber
);
