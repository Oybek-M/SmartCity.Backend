using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.FarovonHayot;

// ── DTOs ──────────────────────────────────────────────────────────────────────
// Med ko'rik holati Xodimlar jadvalidan avtomatik hisoblanadi: har bir faol xodim
// standart holatda "passed" hisoblanadi. MedCheckups jadvalidagi yozuv esa shu
// xodim uchun qo'lda kiritilgan ISTISNO (masalan "pending"/"expired") hisoblanadi —
// OrgId + FullName (case-insensitive) orqali moslashtiriladi.
record MedCheckupDto(
    int?      Id,          // Override yozuvi id'si — null bo'lsa hali qo'lda belgilanmagan (avtomatik "passed")
    int       EmployeeId,
    int       OrgId,
    string    OrgName,
    string    FullName,
    string    Position,
    DateTime? CheckupDate,
    DateTime? ExpiryDate,
    string    Status,
    string?   Notes,
    bool      IsAuto
);

record MedCheckupStatsDto(
    int Total,
    int Passed,
    int Expired,
    int Pending
);

record OrgMedSummaryDto(
    int    OrgId,
    string OrgName,
    string OrgType,
    string OrgTypeColor,
    int    Total,
    int    Passed,
    int    Expired,
    int    Pending
);

record CreateMedCheckupRequest(
    int       OrgId,
    string    FullName,
    string    Position,
    DateTime? CheckupDate,
    DateTime? ExpiryDate,
    string    Status,
    string?   Notes
);

record UpdateMedCheckupRequest(
    string    FullName,
    string    Position,
    DateTime? CheckupDate,
    DateTime? ExpiryDate,
    string    Status,
    string?   Notes
);

// ── Endpoints ─────────────────────────────────────────────────────────────────
public static class MedCheckupEndpoints
{
    // MedCheckups jadvalidan (org, ism) → eng so'nggi override yozuvi xaritasi.
    private static Dictionary<(int OrgId, string Name), MedCheckup> BuildOverrideMap(List<MedCheckup> overrides) =>
        overrides
            .GroupBy(o => (o.OrgId, Name: o.FullName.Trim().ToLowerInvariant()))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());

    // Override mavjud bo'lsa uning holatini (auto-expire bilan), aks holda "passed" qaytaradi.
    private static string EffectiveStatus(MedCheckup? ov, DateTime now)
    {
        if (ov is null) return "passed";
        return ov.Status == "passed" && ov.ExpiryDate.HasValue && ov.ExpiryDate.Value <= now
            ? "expired" : ov.Status;
    }

    public static void MapMedCheckupEndpoints(this IEndpointRouteBuilder app)
    {
        // GET /api/med-checkups/stats
        app.MapGet("/stats", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var now = DateTime.UtcNow;
            var empQuery = db.Employees.AsNoTracking().AsQueryable();
            var ovrQuery = db.MedCheckups.AsNoTracking().AsQueryable();

            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue) return Results.Ok(new MedCheckupStatsDto(0, 0, 0, 0));
                empQuery = empQuery.Where(e => e.OrgId == myOrgId.Value);
                ovrQuery = ovrQuery.Where(x => x.OrgId == myOrgId.Value);
            }

            var employees = await empQuery.Select(e => new { e.OrgId, e.FullName }).ToListAsync(ct);
            var overrideMap = BuildOverrideMap(await ovrQuery.ToListAsync(ct));

            int passed = 0, expired = 0, pending = 0;
            foreach (var e in employees)
            {
                overrideMap.TryGetValue((e.OrgId, e.FullName.Trim().ToLowerInvariant()), out var ov);
                switch (EffectiveStatus(ov, now))
                {
                    case "expired": expired++; break;
                    case "pending": pending++; break;
                    default:        passed++;  break;
                }
            }

            return Results.Ok(new MedCheckupStatsDto(employees.Count, passed, expired, pending));
        }).RequireAuthorization("OperatorUp");

        // GET /api/med-checkups/by-org — har bir tashkilot uchun summary
        app.MapGet("/by-org", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var now = DateTime.UtcNow;
            var orgsQuery = db.Organizations.AsNoTracking().Include(o => o.Type).Where(o => o.IsActive).AsQueryable();

            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue) return Results.Ok(Array.Empty<OrgMedSummaryDto>());
                orgsQuery = orgsQuery.Where(o => o.Id == myOrgId.Value);
            }

            var orgs = await orgsQuery.ToListAsync(ct);
            var orgIds = orgs.Select(o => o.Id).ToList();

            var employees = await db.Employees.AsNoTracking()
                .Where(e => orgIds.Contains(e.OrgId))
                .Select(e => new { e.OrgId, e.FullName })
                .ToListAsync(ct);
            var empByOrg = employees.GroupBy(e => e.OrgId).ToDictionary(g => g.Key, g => g.ToList());

            var overrideMap = BuildOverrideMap(await db.MedCheckups.AsNoTracking()
                .Where(x => orgIds.Contains(x.OrgId))
                .ToListAsync(ct));

            var result = orgs.Select(org =>
            {
                var list = empByOrg.GetValueOrDefault(org.Id, []);
                int passed = 0, expired = 0, pending = 0;
                foreach (var e in list)
                {
                    overrideMap.TryGetValue((org.Id, e.FullName.Trim().ToLowerInvariant()), out var ov);
                    switch (EffectiveStatus(ov, now))
                    {
                        case "expired": expired++; break;
                        case "pending": pending++; break;
                        default:        passed++;  break;
                    }
                }
                return new OrgMedSummaryDto(
                    OrgId:        org.Id,
                    OrgName:      org.Name,
                    OrgType:      org.Type.Name,
                    OrgTypeColor: org.Type.Color ?? "#6b7280",
                    Total:        list.Count,
                    Passed:       passed,
                    Expired:      expired,
                    Pending:      pending
                );
            }).OrderBy(x => x.OrgType).ThenBy(x => x.OrgName).ToList();

            return Results.Ok(result);
        }).RequireAuthorization("OperatorUp");

        // GET /api/med-checkups?orgId=&status=&search=&page=&pageSize=
        // Ro'yxat Xodimlar jadvalidan hosil qilinadi: har bir faol xodim — bitta qator.
        // MedCheckups'dagi mos yozuv (agar bo'lsa) shu xodimning holatini override qiladi.
        app.MapGet("/", async (
            AppDbContext db,
            ClaimsPrincipal user,
            int? orgId,
            string? status,
            string? search,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default) =>
        {
            var now = DateTime.UtcNow;
            var empQuery = db.Employees.AsNoTracking().Include(e => e.Org).AsQueryable();

            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue)
                    return Results.Ok(new { items = Array.Empty<MedCheckupDto>(), total = 0, page, pageSize, totalPages = 0 });
                empQuery = empQuery.Where(e => e.OrgId == myOrgId.Value);
            }
            else if (orgId.HasValue)
            {
                empQuery = empQuery.Where(e => e.OrgId == orgId.Value);
            }

            var employees = await empQuery
                .Select(e => new { e.Id, e.OrgId, OrgName = e.Org.Name, e.FullName, e.Position })
                .ToListAsync(ct);

            var empOrgIds = employees.Select(e => e.OrgId).Distinct().ToList();
            var overrideMap = BuildOverrideMap(await db.MedCheckups.AsNoTracking()
                .Where(x => empOrgIds.Contains(x.OrgId))
                .ToListAsync(ct));

            var merged = employees.Select(e =>
            {
                overrideMap.TryGetValue((e.OrgId, e.FullName.Trim().ToLowerInvariant()), out var ov);
                return new MedCheckupDto(
                    Id:           ov?.Id,
                    EmployeeId:   e.Id,
                    OrgId:        e.OrgId,
                    OrgName:      e.OrgName,
                    FullName:     e.FullName,
                    Position:     e.Position,
                    CheckupDate:  ov?.CheckupDate,
                    ExpiryDate:   ov?.ExpiryDate,
                    Status:       EffectiveStatus(ov, now),
                    Notes:        ov?.Notes,
                    IsAuto:       ov is null
                );
            }).AsEnumerable();

            if (!string.IsNullOrWhiteSpace(status))
                merged = merged.Where(x => x.Status == status);
            if (!string.IsNullOrWhiteSpace(search))
                merged = merged.Where(x =>
                    x.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    x.Position.Contains(search, StringComparison.OrdinalIgnoreCase));

            var list  = merged.OrderBy(x => x.FullName).ToList();
            var total = list.Count;
            var items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            return Results.Ok(new { items, total, page, pageSize, totalPages = (int)Math.Ceiling((double)total / pageSize) });
        }).RequireAuthorization("OperatorUp");

        // POST /api/med-checkups
        app.MapPost("/", async (
            AppDbContext db,
            ClaimsPrincipal user,
            CreateMedCheckupRequest req,
            CancellationToken ct) =>
        {
            if (!user.CanAccessOrg(req.OrgId)) return Results.Forbid();

            var orgExists = await db.Organizations.AnyAsync(o => o.Id == req.OrgId, ct);
            if (!orgExists)
                return Results.BadRequest(new { message = "Tashkilot topilmadi" });

            var validStatus = new[] { "passed", "pending", "expired" };
            if (!validStatus.Contains(req.Status))
                return Results.BadRequest(new { message = "Noto'g'ri holat" });

            var record = new MedCheckup
            {
                OrgId       = req.OrgId,
                FullName    = req.FullName.Trim(),
                Position    = req.Position.Trim(),
                CheckupDate = req.CheckupDate,
                ExpiryDate  = req.ExpiryDate,
                Status      = req.Status,
                Notes       = req.Notes?.Trim(),
            };

            db.MedCheckups.Add(record);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/med-checkups/{record.Id}", new { id = record.Id });
        }).RequireAuthorization("OrgManage");

        // PUT /api/med-checkups/{id}
        app.MapPut("/{id:int}", async (
            AppDbContext db,
            ClaimsPrincipal user,
            int id,
            UpdateMedCheckupRequest req,
            CancellationToken ct) =>
        {
            var record = await db.MedCheckups.FindAsync([id], ct);
            if (record is null) return Results.NotFound();
            if (!user.CanAccessOrg(record.OrgId)) return Results.Forbid();

            var validStatus = new[] { "passed", "pending", "expired" };
            if (!validStatus.Contains(req.Status))
                return Results.BadRequest(new { message = "Noto'g'ri holat" });

            record.FullName    = req.FullName.Trim();
            record.Position    = req.Position.Trim();
            record.CheckupDate = req.CheckupDate;
            record.ExpiryDate  = req.ExpiryDate;
            record.Status      = req.Status;
            record.Notes       = req.Notes?.Trim();
            record.EditedDate  = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("OrgManage");

        // DELETE /api/med-checkups/{id}
        app.MapDelete("/{id:int}", async (
            AppDbContext db,
            ClaimsPrincipal user,
            int id,
            CancellationToken ct) =>
        {
            var record = await db.MedCheckups.FindAsync([id], ct);
            if (record is null) return Results.NotFound();
            if (!user.CanAccessOrg(record.OrgId)) return Results.Forbid();

            record.IsDeleted   = true;
            record.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("OrgManage");
    }
}
