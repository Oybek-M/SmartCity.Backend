using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Buildings;

public static class BuildingEndpoints
{
    public static RouteGroupBuilder MapBuildingEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/",           GetAll).RequireAuthorization();
        group.MapGet("/{id:int}",   GetById).RequireAuthorization();
        group.MapPost("/",          Create).RequireAuthorization("AdminOnly");
        group.MapPut("/{id:int}",   Update).RequireAuthorization("AdminOnly");
        group.MapDelete("/{id:int}", Delete).RequireAuthorization("AdminOnly");
        return group;
    }

    private static async Task<IResult> GetAll(
        AppDbContext db, int? orgId, bool? activeOnly)
    {
        var query = db.Buildings
            .Include(b => b.Organization).ThenInclude(o => o.Type)
            .Include(b => b.Rooms).ThenInclude(r => r.Sensors)
            .AsQueryable();

        if (orgId.HasValue)     query = query.Where(b => b.OrgId == orgId);
        if (activeOnly == true) query = query.Where(b => b.IsActive);

        var buildings = await query.OrderBy(b => b.OrgId).ThenBy(b => b.Name).ToListAsync();
        return Results.Ok(buildings.Select(ToDto));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var b = await db.Buildings
            .Include(b => b.Organization).ThenInclude(o => o.Type)
            .Include(b => b.Rooms).ThenInclude(r => r.Sensors)
            .FirstOrDefaultAsync(b => b.Id == id);

        return b is null ? Results.NotFound() : Results.Ok(ToDetailDto(b));
    }

    private static async Task<IResult> Create(CreateBuildingRequest req, AppDbContext db)
    {
        if (!await db.Organizations.AnyAsync(o => o.Id == req.OrgId))
            return Results.BadRequest(new { error = "Tashkilot topilmadi" });

        var building = new Building
        {
            OrgId      = req.OrgId,
            Name       = req.Name,
            Floors     = (short)(req.Floors ?? 1),
            TotalRooms = req.TotalRooms.HasValue ? (short?)req.TotalRooms.Value : null,
            YearBuilt  = req.YearBuilt.HasValue ? (short?)req.YearBuilt.Value : null,
            IsActive   = true
        };

        db.Buildings.Add(building);
        await db.SaveChangesAsync();
        return Results.Created($"/api/buildings/{building.Id}", ToDto(building));
    }

    private static async Task<IResult> Update(int id, UpdateBuildingRequest req, AppDbContext db)
    {
        var building = await db.Buildings.FindAsync(id);
        if (building is null) return Results.NotFound();

        if (req.Name        != null)   building.Name       = req.Name;
        if (req.Floors.HasValue)       building.Floors     = (short)req.Floors.Value;
        if (req.TotalRooms.HasValue)   building.TotalRooms = (short)req.TotalRooms.Value;
        if (req.YearBuilt.HasValue)    building.YearBuilt  = (short)req.YearBuilt.Value;
        if (req.IsActive.HasValue)     building.IsActive   = req.IsActive.Value;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(building));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db)
    {
        var building = await db.Buildings.FindAsync(id);
        if (building is null) return Results.NotFound();
        building.IsActive = false;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // ── DTO helpers ───────────────────────────────────────────────
    private static object ToDto(Building b)
    {
        var totalSensors  = b.Rooms.SelectMany(r => r.Sensors).Count();
        var activeSensors = b.Rooms.SelectMany(r => r.Sensors)
            .Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                        DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5));

        return new
        {
            b.Id, b.OrgId, b.Name, b.Floors, b.TotalRooms, b.YearBuilt, b.IsActive,
            Organization = b.Organization == null ? null : new
            {
                b.Organization.Id, b.Organization.Name,
                Type = new { b.Organization.Type?.Id, b.Organization.Type?.Name, b.Organization.Type?.Icon, b.Organization.Type?.Color }
            },
            RoomsCount    = b.Rooms.Count,
            TotalSensors  = totalSensors,
            ActiveSensors = activeSensors
        };
    }

    private static object ToDetailDto(Building b) => new
    {
        b.Id, b.OrgId, b.Name, b.Floors, b.TotalRooms, b.YearBuilt, b.IsActive,
        Organization = b.Organization == null ? null : new
        {
            b.Organization.Id, b.Organization.Name,
            Type = new { b.Organization.Type?.Id, b.Organization.Type?.Name, b.Organization.Type?.Icon, b.Organization.Type?.Color }
        },
        Rooms = b.Rooms.Select(r => new
        {
            r.Id, r.Name, r.Floor, r.RoomNumber, r.RoomType, r.IsActive,
            SensorsCount = r.Sensors.Count,
            ActiveSensors = r.Sensors.Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                            DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5))
        })
    };
}

public record CreateBuildingRequest(int OrgId, string Name, int? Floors, int? TotalRooms, int? YearBuilt);
public record UpdateBuildingRequest(string? Name, int? Floors, int? TotalRooms, int? YearBuilt, bool? IsActive);
