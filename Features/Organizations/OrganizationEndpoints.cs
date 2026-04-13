using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Organizations;

public static class OrganizationEndpoints
{
    public static RouteGroupBuilder MapOrganizationEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/types",      GetTypes).RequireAuthorization();
        group.MapGet("/",           GetAll).RequireAuthorization();
        group.MapGet("/{id:int}",   GetById).RequireAuthorization();
        group.MapPost("/",          Create).RequireAuthorization("AdminOnly");
        group.MapPut("/{id:int}",   Update).RequireAuthorization("AdminOnly");
        group.MapDelete("/{id:int}", Delete).RequireAuthorization("AdminOnly");
        return group;
    }

    private static async Task<IResult> GetTypes(AppDbContext db)
        => Results.Ok(await db.OrganizationTypes.ToListAsync());

    private static async Task<IResult> GetAll(
        AppDbContext db, int? typeId, string? search, bool? activeOnly)
    {
        var query = db.Organizations
            .Include(o => o.Type)
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .AsQueryable();

        if (typeId.HasValue)    query = query.Where(o => o.TypeId == typeId);
        if (!string.IsNullOrEmpty(search))
            query = query.Where(o => o.Name.ToLower().Contains(search.ToLower()));
        if (activeOnly == true) query = query.Where(o => o.IsActive);

        var orgs = await query.OrderBy(o => o.TypeId).ThenBy(o => o.Name).ToListAsync();
        return Results.Ok(orgs.Select(ToSummaryDto));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var org = await db.Organizations
            .Include(o => o.Type)
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .FirstOrDefaultAsync(o => o.Id == id);

        return org is null ? Results.NotFound() : Results.Ok(ToDetailDto(org));
    }

    private static async Task<IResult> Create(CreateOrgRequest req, AppDbContext db)
    {
        if (!await db.OrganizationTypes.AnyAsync(t => t.Id == req.TypeId))
            return Results.BadRequest(new { error = "Tashkilot turi topilmadi" });

        var org = new Organization
        {
            TypeId      = req.TypeId,
            Name        = req.Name,
            FullName    = req.FullName,
            Address     = req.Address,
            Latitude    = req.Latitude,
            Longitude   = req.Longitude,
            Phone       = req.Phone,
            Responsible = req.Responsible,
            IsActive    = true
        };
        db.Organizations.Add(org);
        await db.SaveChangesAsync();
        return Results.Created($"/api/organizations/{org.Id}", ToSummaryDto(org));
    }

    private static async Task<IResult> Update(int id, UpdateOrgRequest req, AppDbContext db)
    {
        var org = await db.Organizations.FindAsync(id);
        if (org is null) return Results.NotFound();

        if (req.Name        != null) org.Name        = req.Name;
        if (req.FullName    != null) org.FullName    = req.FullName;
        if (req.Address     != null) org.Address     = req.Address;
        if (req.Phone       != null) org.Phone       = req.Phone;
        if (req.Responsible != null) org.Responsible = req.Responsible;
        if (req.Latitude.HasValue)   org.Latitude    = req.Latitude;
        if (req.Longitude.HasValue)  org.Longitude   = req.Longitude;
        if (req.IsActive.HasValue)   org.IsActive    = req.IsActive.Value;

        await db.SaveChangesAsync();
        return Results.Ok(ToSummaryDto(org));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db)
    {
        var org = await db.Organizations.FindAsync(id);
        if (org is null) return Results.NotFound();
        org.IsActive = false;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // ── DTO helpers ───────────────────────────────────────────────
    private static object ToSummaryDto(Organization o)
    {
        var totalSensors  = o.Buildings.SelectMany(b => b.Rooms).SelectMany(r => r.Sensors).Count();
        var activeSensors = o.Buildings.SelectMany(b => b.Rooms).SelectMany(r => r.Sensors)
            .Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                        DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5));

        return new
        {
            o.Id, o.Name, o.FullName, o.Address, o.Phone, o.Responsible,
            o.Latitude, o.Longitude, o.IsActive, o.CreatedAt,
            Type = new { o.Type?.Id, o.Type?.Name, o.Type?.Icon, o.Type?.Color },
            BuildingsCount = o.Buildings.Count,
            TotalSensors   = totalSensors,
            ActiveSensors  = activeSensors,
        };
    }

    private static object ToDetailDto(Organization o) => new
    {
        o.Id, o.Name, o.FullName, o.Address, o.Phone, o.Responsible,
        o.Latitude, o.Longitude, o.IsActive, o.CreatedAt,
        Type = new { o.Type?.Id, o.Type?.Name, o.Type?.Icon, o.Type?.Color },
        Buildings = o.Buildings.Select(b => new
        {
            b.Id, b.Name, b.Floors, b.TotalRooms, b.IsActive,
            RoomsCount = b.Rooms.Count,
            SensorsCount = b.Rooms.SelectMany(r => r.Sensors).Count()
        })
    };
}

public record CreateOrgRequest(int TypeId, string Name, string? FullName, string? Address,
    double? Latitude, double? Longitude, string? Phone, string? Responsible);
public record UpdateOrgRequest(string? Name, string? FullName, string? Address,
    double? Latitude, double? Longitude, string? Phone, string? Responsible, bool? IsActive);
