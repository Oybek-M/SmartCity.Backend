using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.FarovonHayot;

// ── DTOs ──────────────────────────────────────────────────────────────────────
record MedCheckupDto(
    int       Id,
    int       OrgId,
    string    OrgName,
    string    FullName,
    string    Position,
    DateTime? CheckupDate,
    DateTime? ExpiryDate,
    string    Status,
    string?   Notes,
    DateTime  CreatedDate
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
    public static void MapMedCheckupEndpoints(this IEndpointRouteBuilder app)
    {
        // GET /api/med-checkups/stats
        app.MapGet("/stats", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var now = DateTime.UtcNow;
            var q = db.MedCheckups.AsNoTracking().AsQueryable();

            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue) return Results.Ok(new MedCheckupStatsDto(0, 0, 0, 0));
                q = q.Where(x => x.OrgId == myOrgId.Value);
            }

            var all = await q.ToListAsync(ct);

            // Auto-expire: agar ExpiryDate o'tgan va status hali "passed" bo'lsa
            var stats = new MedCheckupStatsDto(
                Total:   all.Count,
                Passed:  all.Count(x => x.Status == "passed" && (x.ExpiryDate == null || x.ExpiryDate > now)),
                Expired: all.Count(x => x.Status == "expired" || (x.ExpiryDate != null && x.ExpiryDate <= now)),
                Pending: all.Count(x => x.Status == "pending" && (x.ExpiryDate == null || x.ExpiryDate > now))
            );
            return Results.Ok(stats);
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

            var checkups = await db.MedCheckups
                .AsNoTracking()
                .Where(c => orgs.Select(o => o.Id).Contains(c.OrgId))
                .ToListAsync(ct);

            var grouped = checkups.GroupBy(c => c.OrgId).ToDictionary(g => g.Key, g => g.ToList());

            var result = orgs.Select(org =>
            {
                var list = grouped.GetValueOrDefault(org.Id, []);
                return new OrgMedSummaryDto(
                    OrgId:        org.Id,
                    OrgName:      org.Name,
                    OrgType:      org.Type.Name,
                    OrgTypeColor: org.Type.Color ?? "#6b7280",
                    Total:        list.Count,
                    Passed:       list.Count(x => x.Status == "passed" && (x.ExpiryDate == null || x.ExpiryDate > now)),
                    Expired:      list.Count(x => x.Status == "expired" || (x.ExpiryDate != null && x.ExpiryDate <= now)),
                    Pending:      list.Count(x => x.Status == "pending" && (x.ExpiryDate == null || x.ExpiryDate > now))
                );
            }).OrderBy(x => x.OrgType).ThenBy(x => x.OrgName).ToList();

            return Results.Ok(result);
        }).RequireAuthorization("OperatorUp");

        // GET /api/med-checkups?orgId=&status=&search=&page=&pageSize=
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
            var query = db.MedCheckups
                .AsNoTracking()
                .Include(x => x.Org)
                .AsQueryable();

            if (!user.IsGlobalAdmin())
            {
                var myOrgId = user.GetOrgId();
                if (!myOrgId.HasValue)
                    return Results.Ok(new { items = Array.Empty<MedCheckupDto>(), total = 0, page, pageSize, totalPages = 0 });
                query = query.Where(x => x.OrgId == myOrgId.Value);
            }
            else if (orgId.HasValue)
            {
                query = query.Where(x => x.OrgId == orgId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(x => x.Status == status);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(x =>
                    x.FullName.Contains(search) ||
                    x.Position.Contains(search));

            var total = await query.CountAsync(ct);

            var items = await query
                .OrderBy(x => x.OrgId)
                .ThenBy(x => x.FullName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new MedCheckupDto(
                    x.Id,
                    x.OrgId,
                    x.Org.Name,
                    x.FullName,
                    x.Position,
                    x.CheckupDate,
                    x.ExpiryDate,
                    x.Status,
                    x.Notes,
                    x.CreatedDate
                ))
                .ToListAsync(ct);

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

            string status = "pending";
            if (req.CheckupDate.HasValue)
            {
                status = req.ExpiryDate.HasValue && req.ExpiryDate <= DateTime.UtcNow
                    ? "expired"
                    : "passed";
            }

            var record = new MedCheckup
            {
                OrgId       = req.OrgId,
                FullName    = req.FullName.Trim(),
                Position    = req.Position.Trim(),
                CheckupDate = req.CheckupDate,
                ExpiryDate  = req.ExpiryDate,
                Status      = status,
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
