using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Obodonlashtirish;

public static class ObodonlashtirishEndpoints
{
    // Frontend sana-picker'dan Kind=Unspecified DateTime keladi — Postgres "timestamptz" faqat UTC qabul qiladi.
    private static DateTime? ToUtc(DateTime? d) => d.HasValue ? DateTime.SpecifyKind(d.Value, DateTimeKind.Utc) : null;

    // Org-scoped foydalanuvchi uchun ruxsat etilgan OrgId'ni topadi (null = cheklovsiz global admin).
    // ok=false bo'lsa — foydalanuvchi hech qanday tashkilotga biriktirilmagan, hech narsa ko'rsatilmaydi.
    private static (bool ok, int? orgId) ResolveScope(ClaimsPrincipal user)
    {
        if (user.IsGlobalAdmin()) return (true, null);
        var orgId = user.GetOrgId();
        return (orgId.HasValue, orgId);
    }

    public static IEndpointRouteBuilder MapObodonlashtirishEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").RequireAuthorization("AllAuthenticated");

        // ── Statistika ───────────────────────────────────────────────
        group.MapGet("/statistika", async (AppDbContext db, CancellationToken ct) =>
        {
            var stat = await db.ObodonStatistics
                .OrderByDescending(s => s.Year)
                .FirstOrDefaultAsync(ct);
            return Results.Ok(stat);
        });

        // ── Qabristonlar ─────────────────────────────────────────────
        group.MapGet("/qabristonlar", async (
            AppDbContext db,
            ClaimsPrincipal user,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] string? district = null,
            [FromQuery] int? orgId = null,
            CancellationToken ct = default) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(new { total = 0, page, pageSize, items = Array.Empty<object>() });

            var q = db.Cemeteries.Include(c => c.Org).AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(c => c.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(c => c.OrgId == orgId.Value);

            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(c => c.Name.Contains(search) || (c.District != null && c.District.Contains(search)));

            if (!string.IsNullOrWhiteSpace(district))
                q = q.Where(c => c.District == district);

            var total = await q.CountAsync(ct);
            var items = await q
                .OrderBy(c => c.District).ThenBy(c => c.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new
                {
                    c.Id, c.OrgId, OrgName = c.Org.Name, c.Name, c.District, c.Address,
                    c.Lat, c.Lon, c.AreaHa, c.GraveCount,
                    c.ManagerName, c.ManagerPhone, c.Notes
                })
                .ToListAsync(ct);

            return Results.Ok(new { total, page, pageSize, items });
        });

        group.MapGet("/qabristonlar/all-geo", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(Array.Empty<object>());

            var q = db.Cemeteries.Where(c => c.Lat != null && c.Lon != null).AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(c => c.OrgId == scopeOrgId.Value);

            var items = await q
                .Select(c => new { c.Id, c.Name, c.District, c.Lat, c.Lon, c.AreaHa, c.GraveCount })
                .ToListAsync(ct);
            return Results.Ok(items);
        });

        group.MapGet("/qabristonlar/districts", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(Array.Empty<string>());

            var q = db.Cemeteries.AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(c => c.OrgId == scopeOrgId.Value);

            var districts = await q
                .Select(c => c.District)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync(ct);
            return Results.Ok(districts);
        });

        group.MapGet("/qabristonlar/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var c = await db.Cemeteries.FindAsync([id], ct);
            if (c is null) return Results.NotFound();
            if (!user.CanAccessOrg(c.OrgId)) return Results.Forbid();
            return Results.Ok(c);
        });

        group.MapPost("/qabristonlar", async (
            [FromBody] CemeteryUpsertDto dto,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            if (!user.CanAccessOrg(dto.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.Name))
                return Results.BadRequest(new { error = "Nomi majburiy" });
            if (!await db.Organizations.AnyAsync(o => o.Id == dto.OrgId, ct))
                return Results.BadRequest(new { error = "Tashkilot topilmadi" });

            var c = new Cemetery
            {
                OrgId = dto.OrgId,
                Name = dto.Name, District = dto.District ?? "",
                Address = dto.Address, Lat = dto.Lat, Lon = dto.Lon,
                AreaHa = dto.AreaHa, GraveCount = dto.GraveCount,
                ManagerName = dto.ManagerName, ManagerPhone = dto.ManagerPhone,
                Notes = dto.Notes,
                IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
            };
            db.Cemeteries.Add(c);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/obodonlashtirish/qabristonlar/{c.Id}", c);
        }).RequireAuthorization("OrgManage");

        group.MapPut("/qabristonlar/{id:int}", async (
            int id,
            [FromBody] CemeteryUpsertDto dto,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var c = await db.Cemeteries.FindAsync([id], ct);
            if (c is null) return Results.NotFound();
            if (!user.CanAccessOrg(c.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.Name))
                return Results.BadRequest(new { error = "Nomi majburiy" });

            c.Name = dto.Name; c.District = dto.District ?? c.District;
            c.Address = dto.Address; c.Lat = dto.Lat; c.Lon = dto.Lon;
            c.AreaHa = dto.AreaHa; c.GraveCount = dto.GraveCount;
            c.ManagerName = dto.ManagerName; c.ManagerPhone = dto.ManagerPhone;
            c.Notes = dto.Notes; c.EditedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(c);
        }).RequireAuthorization("OrgManage");

        group.MapDelete("/qabristonlar/{id:int}", async (
            int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var c = await db.Cemeteries.FindAsync([id], ct);
            if (c is null) return Results.NotFound();
            if (!user.CanAccessOrg(c.OrgId)) return Results.Forbid();

            c.IsDeleted = true; c.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("OrgManage");

        // ── Loyihalar ─────────────────────────────────────────────────
        group.MapGet("/loyihalar", async (
            AppDbContext db,
            ClaimsPrincipal user,
            [FromQuery] string? status = null,
            [FromQuery] int? orgId = null,
            CancellationToken ct = default) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(Array.Empty<object>());

            var q = db.ObodonProjects.Include(p => p.Org).AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(p => p.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(p => p.OrgId == orgId.Value);

            if (!string.IsNullOrWhiteSpace(status))
                q = q.Where(p => p.Status == status);
            var items = await q.OrderByDescending(p => p.CreatedDate).ToListAsync(ct);
            return Results.Ok(items);
        });

        group.MapPost("/loyihalar", async (
            [FromBody] ObodonProject dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!user.CanAccessOrg(dto.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.Name))
                return Results.BadRequest(new { error = "Loyiha nomi majburiy" });
            if (!await db.Organizations.AnyAsync(o => o.Id == dto.OrgId, ct))
                return Results.BadRequest(new { error = "Tashkilot topilmadi" });

            dto.IsActive = true; dto.IsDeleted = false; dto.CreatedDate = DateTime.UtcNow;
            dto.Deadline = ToUtc(dto.Deadline);
            db.ObodonProjects.Add(dto);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/obodonlashtirish/loyihalar/{dto.Id}", dto);
        }).RequireAuthorization("OrgManage");

        group.MapPut("/loyihalar/{id:int}", async (
            int id, [FromBody] ObodonProject dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var p = await db.ObodonProjects.FindAsync([id], ct);
            if (p is null) return Results.NotFound();
            if (!user.CanAccessOrg(p.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.Name))
                return Results.BadRequest(new { error = "Loyiha nomi majburiy" });

            p.Name = dto.Name; p.Status = dto.Status; p.Progress = dto.Progress;
            p.Budget = dto.Budget; p.Spent = dto.Spent;
            p.Location = dto.Location; p.Lat = dto.Lat; p.Lon = dto.Lon;
            p.Deadline = ToUtc(dto.Deadline); p.Responsible = dto.Responsible;
            p.EditedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(p);
        }).RequireAuthorization("OrgManage");

        group.MapDelete("/loyihalar/{id:int}", async (
            int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var p = await db.ObodonProjects.FindAsync([id], ct);
            if (p is null) return Results.NotFound();
            if (!user.CanAccessOrg(p.OrgId)) return Results.Forbid();

            p.IsDeleted = true; p.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("OrgManage");

        // ── Daraxtlar ─────────────────────────────────────────────────
        group.MapGet("/daraxtlar", async (AppDbContext db, ClaimsPrincipal user, [FromQuery] int? orgId = null, CancellationToken ct = default) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(Array.Empty<object>());

            var q = db.ProtectedTrees.Include(t => t.Org).AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(t => t.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(t => t.OrgId == orgId.Value);

            var items = await q.OrderBy(t => t.TreeType).ToListAsync(ct);
            return Results.Ok(items);
        });

        group.MapPost("/daraxtlar", async (
            [FromBody] ProtectedTree dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!user.CanAccessOrg(dto.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.TreeType))
                return Results.BadRequest(new { error = "Daraxt turi majburiy" });
            if (!await db.Organizations.AnyAsync(o => o.Id == dto.OrgId, ct))
                return Results.BadRequest(new { error = "Tashkilot topilmadi" });

            dto.IsActive = true; dto.IsDeleted = false; dto.CreatedDate = DateTime.UtcNow;
            db.ProtectedTrees.Add(dto);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/obodonlashtirish/daraxtlar/{dto.Id}", dto);
        }).RequireAuthorization("OrgManage");

        group.MapPut("/daraxtlar/{id:int}", async (
            int id, [FromBody] ProtectedTree dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var t = await db.ProtectedTrees.FindAsync([id], ct);
            if (t is null) return Results.NotFound();
            if (!user.CanAccessOrg(t.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.TreeType))
                return Results.BadRequest(new { error = "Daraxt turi majburiy" });

            t.TreeType = dto.TreeType; t.Status = dto.Status; t.Location = dto.Location;
            t.Age = dto.Age; t.HeightM = dto.HeightM; t.TrunkCm = dto.TrunkCm;
            t.Lat = dto.Lat; t.Lon = dto.Lon; t.EcoNumber = dto.EcoNumber; t.Reason = dto.Reason;
            t.EditedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(t);
        }).RequireAuthorization("OrgManage");

        group.MapDelete("/daraxtlar/{id:int}", async (
            int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var t = await db.ProtectedTrees.FindAsync([id], ct);
            if (t is null) return Results.NotFound();
            if (!user.CanAccessOrg(t.OrgId)) return Results.Forbid();

            t.IsDeleted = true; t.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("OrgManage");

        // ── Transport (Vehicles) ──────────────────────────────────────
        group.MapGet("/transport", async (
            AppDbContext db,
            ClaimsPrincipal user,
            [FromQuery] string? category = null,
            [FromQuery] int? orgId = null,
            CancellationToken ct = default) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(Array.Empty<object>());

            var q = db.Vehicles.Include(v => v.Org).AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(v => v.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(v => v.OrgId == orgId.Value);

            if (!string.IsNullOrWhiteSpace(category))
                q = q.Where(v => v.Category == category);
            var items = await q.OrderBy(v => v.Category).ThenBy(v => v.Name).ToListAsync(ct);
            return Results.Ok(items);
        });

        group.MapGet("/transport/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var v = await db.Vehicles.FindAsync([id], ct);
            if (v is null) return Results.NotFound();
            if (!user.CanAccessOrg(v.OrgId)) return Results.Forbid();
            return Results.Ok(v);
        });

        group.MapPost("/transport", async (
            [FromBody] VehicleUpsertDto dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!user.CanAccessOrg(dto.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.Category) || string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Model))
                return Results.BadRequest(new { error = "Toifa, nomi va modeli majburiy" });
            if (!await db.Organizations.AnyAsync(o => o.Id == dto.OrgId, ct))
                return Results.BadRequest(new { error = "Tashkilot topilmadi" });

            var v = new Vehicle
            {
                OrgId = dto.OrgId,
                Category = dto.Category, Name = dto.Name, Model = dto.Model,
                ManufactureYear = dto.ManufactureYear, IsWorking = dto.IsWorking,
                PlateNumber = dto.PlateNumber, Notes = dto.Notes,
                IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
            };
            db.Vehicles.Add(v);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/obodonlashtirish/transport/{v.Id}", v);
        }).RequireAuthorization("OrgManage");

        group.MapPut("/transport/{id:int}", async (
            int id, [FromBody] VehicleUpsertDto dto,
            AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var v = await db.Vehicles.FindAsync([id], ct);
            if (v is null) return Results.NotFound();
            if (!user.CanAccessOrg(v.OrgId)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(dto.Category) || string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Model))
                return Results.BadRequest(new { error = "Toifa, nomi va modeli majburiy" });

            v.Category = dto.Category; v.Name = dto.Name; v.Model = dto.Model;
            v.ManufactureYear = dto.ManufactureYear; v.IsWorking = dto.IsWorking;
            v.PlateNumber = dto.PlateNumber; v.Notes = dto.Notes;
            v.EditedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(v);
        }).RequireAuthorization("OrgManage");

        group.MapDelete("/transport/{id:int}", async (
            int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var v = await db.Vehicles.FindAsync([id], ct);
            if (v is null) return Results.NotFound();
            if (!user.CanAccessOrg(v.OrgId)) return Results.Forbid();

            v.IsDeleted = true; v.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("OrgManage");

        // ── Excel exports ─────────────────────────────────────────────
        const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        group.MapGet("/qabristonlar/export", async (AppDbContext db, ClaimsPrincipal user, [FromQuery] int? orgId, CancellationToken ct) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Forbid();

            var q = db.Cemeteries.AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(c => c.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(c => c.OrgId == orgId.Value);
            var items = await q.OrderBy(c => c.District).ThenBy(c => c.Name).ToListAsync(ct);
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Qabristonlar");
            string[] hdrs = ["#", "Nomi", "Tuman", "Manzil", "Maydon (ga)", "Qabrlar", "Lat", "Lon", "Mas'ul", "Telefon", "Eslatma"];
            for (var i = 0; i < hdrs.Length; i++) ws.Cell(1, i + 1).Value = hdrs[i];
            ws.Row(1).Style.Font.Bold = true;
            for (var r = 0; r < items.Count; r++)
            {
                var c = items[r]; var row = r + 2;
                ws.Cell(row, 1).Value = r + 1; ws.Cell(row, 2).Value = c.Name; ws.Cell(row, 3).Value = c.District ?? "";
                ws.Cell(row, 4).Value = c.Address ?? ""; ws.Cell(row, 5).Value = c.AreaHa; ws.Cell(row, 6).Value = c.GraveCount;
                ws.Cell(row, 7).Value = c.Lat; ws.Cell(row, 8).Value = c.Lon;
                ws.Cell(row, 9).Value = c.ManagerName ?? ""; ws.Cell(row, 10).Value = c.ManagerPhone ?? ""; ws.Cell(row, 11).Value = c.Notes ?? "";
            }
            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream(); wb.SaveAs(ms);
            return Results.File(ms.ToArray(), XlsxMime, "qabristonlar.xlsx");
        });

        group.MapGet("/loyihalar/export", async (AppDbContext db, ClaimsPrincipal user, [FromQuery] int? orgId, CancellationToken ct) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Forbid();

            var q = db.ObodonProjects.AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(p => p.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(p => p.OrgId == orgId.Value);
            var items = await q.OrderByDescending(p => p.CreatedDate).ToListAsync(ct);
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Loyihalar");
            string[] hdrs = ["#", "Loyiha nomi", "Tur", "Holati", "Bajarildi (%)", "Byudjet", "Sarflangan", "Joylashuv", "Muddat", "Mas'ul"];
            for (var i = 0; i < hdrs.Length; i++) ws.Cell(1, i + 1).Value = hdrs[i];
            ws.Row(1).Style.Font.Bold = true;
            for (var r = 0; r < items.Count; r++)
            {
                var p = items[r]; var row = r + 2;
                ws.Cell(row, 1).Value = r + 1; ws.Cell(row, 2).Value = p.Name; ws.Cell(row, 3).Value = p.Type ?? "";
                ws.Cell(row, 4).Value = p.Status; ws.Cell(row, 5).Value = p.Progress;
                ws.Cell(row, 6).Value = p.Budget; ws.Cell(row, 7).Value = p.Spent; ws.Cell(row, 8).Value = p.Location ?? "";
                ws.Cell(row, 9).Value = p.Deadline?.ToString("yyyy-MM-dd"); ws.Cell(row, 10).Value = p.Responsible ?? "";
            }
            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream(); wb.SaveAs(ms);
            return Results.File(ms.ToArray(), XlsxMime, "loyihalar.xlsx");
        });

        group.MapGet("/daraxtlar/export", async (AppDbContext db, ClaimsPrincipal user, [FromQuery] int? orgId, CancellationToken ct) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Forbid();

            var q = db.ProtectedTrees.AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(t => t.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(t => t.OrgId == orgId.Value);
            var items = await q.OrderBy(t => t.TreeType).ToListAsync(ct);
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Daraxtlar");
            string[] hdrs = ["#", "Tur (nomi)", "Holati", "Joylashuv", "Yoshi", "Balandlik (m)", "Qalinlik (sm)", "Eko raqam", "Himoya sababi"];
            for (var i = 0; i < hdrs.Length; i++) ws.Cell(1, i + 1).Value = hdrs[i];
            ws.Row(1).Style.Font.Bold = true;
            for (var r = 0; r < items.Count; r++)
            {
                var t = items[r]; var row = r + 2;
                ws.Cell(row, 1).Value = r + 1; ws.Cell(row, 2).Value = t.TreeType; ws.Cell(row, 3).Value = t.Status;
                ws.Cell(row, 4).Value = t.Location ?? ""; ws.Cell(row, 5).Value = t.Age;
                ws.Cell(row, 6).Value = t.HeightM; ws.Cell(row, 7).Value = t.TrunkCm;
                ws.Cell(row, 8).Value = t.EcoNumber ?? ""; ws.Cell(row, 9).Value = t.Reason ?? "";
            }
            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream(); wb.SaveAs(ms);
            return Results.File(ms.ToArray(), XlsxMime, "daraxtlar.xlsx");
        });

        group.MapGet("/transport/export", async (AppDbContext db, ClaimsPrincipal user, [FromQuery] int? orgId, CancellationToken ct) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Forbid();

            var q = db.Vehicles.AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(v => v.OrgId == scopeOrgId.Value);
            else if (orgId.HasValue) q = q.Where(v => v.OrgId == orgId.Value);
            var items = await q.OrderBy(v => v.Category).ThenBy(v => v.Name).ToListAsync(ct);
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Transport");
            string[] hdrs = ["#", "Toifasi", "Nomi", "Modeli", "Yili", "Raqami", "Holati", "Eslatma"];
            for (var i = 0; i < hdrs.Length; i++) ws.Cell(1, i + 1).Value = hdrs[i];
            ws.Row(1).Style.Font.Bold = true;
            for (var r = 0; r < items.Count; r++)
            {
                var v = items[r]; var row = r + 2;
                ws.Cell(row, 1).Value = r + 1; ws.Cell(row, 2).Value = v.Category; ws.Cell(row, 3).Value = v.Name;
                ws.Cell(row, 4).Value = v.Model; ws.Cell(row, 5).Value = v.ManufactureYear;
                ws.Cell(row, 6).Value = v.PlateNumber ?? ""; ws.Cell(row, 7).Value = v.IsWorking ? "Ishlamoqda" : "Ta'mirda";
                ws.Cell(row, 8).Value = v.Notes ?? "";
            }
            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream(); wb.SaveAs(ms);
            return Results.File(ms.ToArray(), XlsxMime, "transport.xlsx");
        });

        return app;
    }
}

public record VehicleUpsertDto(
    int OrgId,
    string Category,
    string Name,
    string Model,
    int? ManufactureYear,
    bool IsWorking,
    string? PlateNumber,
    string? Notes
);

public record CemeteryUpsertDto(
    int OrgId,
    string Name,
    string? District,
    string? Address,
    double? Lat,
    double? Lon,
    double? AreaHa,
    int? GraveCount,
    string? ManagerName,
    string? ManagerPhone,
    string? Notes
);
