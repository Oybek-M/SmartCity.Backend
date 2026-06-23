using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Obodonlashtirish;

public static class ObodonlashtirishEndpoints
{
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
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] string? district = null,
            CancellationToken ct = default) =>
        {
            var q = db.Cemeteries.AsQueryable();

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
                    c.Id, c.Name, c.District, c.Address,
                    c.Lat, c.Lon, c.AreaHa, c.GraveCount,
                    c.ManagerName, c.ManagerPhone, c.Notes
                })
                .ToListAsync(ct);

            return Results.Ok(new { total, page, pageSize, items });
        });

        group.MapGet("/qabristonlar/all-geo", async (AppDbContext db, CancellationToken ct) =>
        {
            var items = await db.Cemeteries
                .Where(c => c.Lat != null && c.Lon != null)
                .Select(c => new { c.Id, c.Name, c.District, c.Lat, c.Lon, c.AreaHa, c.GraveCount })
                .ToListAsync(ct);
            return Results.Ok(items);
        });

        group.MapGet("/qabristonlar/districts", async (AppDbContext db, CancellationToken ct) =>
        {
            var districts = await db.Cemeteries
                .Select(c => c.District)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync(ct);
            return Results.Ok(districts);
        });

        group.MapGet("/qabristonlar/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var c = await db.Cemeteries.FindAsync([id], ct);
            return c is null ? Results.NotFound() : Results.Ok(c);
        });

        group.MapPost("/qabristonlar", async (
            [FromBody] CemeteryUpsertDto dto,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var c = new Cemetery
            {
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
        }).RequireAuthorization("AdminUp");

        group.MapPut("/qabristonlar/{id:int}", async (
            int id,
            [FromBody] CemeteryUpsertDto dto,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var c = await db.Cemeteries.FindAsync([id], ct);
            if (c is null) return Results.NotFound();
            c.Name = dto.Name; c.District = dto.District ?? c.District;
            c.Address = dto.Address; c.Lat = dto.Lat; c.Lon = dto.Lon;
            c.AreaHa = dto.AreaHa; c.GraveCount = dto.GraveCount;
            c.ManagerName = dto.ManagerName; c.ManagerPhone = dto.ManagerPhone;
            c.Notes = dto.Notes; c.EditedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(c);
        }).RequireAuthorization("AdminUp");

        group.MapDelete("/qabristonlar/{id:int}", async (
            int id, AppDbContext db, CancellationToken ct) =>
        {
            var c = await db.Cemeteries.FindAsync([id], ct);
            if (c is null) return Results.NotFound();
            c.IsDeleted = true; c.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("AdminUp");

        // ── Loyihalar ─────────────────────────────────────────────────
        group.MapGet("/loyihalar", async (
            AppDbContext db,
            [FromQuery] string? status = null,
            CancellationToken ct = default) =>
        {
            var q = db.ObodonProjects.AsQueryable();
            if (!string.IsNullOrWhiteSpace(status))
                q = q.Where(p => p.Status == status);
            var items = await q.OrderByDescending(p => p.CreatedDate).ToListAsync(ct);
            return Results.Ok(items);
        });

        group.MapPost("/loyihalar", async (
            [FromBody] ObodonProject dto,
            AppDbContext db, CancellationToken ct) =>
        {
            dto.IsActive = true; dto.IsDeleted = false; dto.CreatedDate = DateTime.UtcNow;
            db.ObodonProjects.Add(dto);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/obodonlashtirish/loyihalar/{dto.Id}", dto);
        }).RequireAuthorization("AdminUp");

        // ── Daraxtlar ─────────────────────────────────────────────────
        group.MapGet("/daraxtlar", async (AppDbContext db, CancellationToken ct) =>
        {
            var items = await db.ProtectedTrees
                .OrderBy(t => t.TreeType)
                .ToListAsync(ct);
            return Results.Ok(items);
        });

        group.MapPost("/daraxtlar", async (
            [FromBody] ProtectedTree dto,
            AppDbContext db, CancellationToken ct) =>
        {
            dto.IsActive = true; dto.IsDeleted = false; dto.CreatedDate = DateTime.UtcNow;
            db.ProtectedTrees.Add(dto);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/obodonlashtirish/daraxtlar/{dto.Id}", dto);
        }).RequireAuthorization("AdminUp");

        return app;
    }
}

public record CemeteryUpsertDto(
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
