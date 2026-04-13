using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Rooms;

public static class RoomEndpoints
{
    public static RouteGroupBuilder MapRoomEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/",           GetAll).RequireAuthorization();
        group.MapGet("/{id:int}",   GetById).RequireAuthorization();
        group.MapPost("/",          Create).RequireAuthorization("AdminOnly");
        group.MapPut("/{id:int}",   Update).RequireAuthorization("AdminOnly");
        group.MapDelete("/{id:int}", Delete).RequireAuthorization("AdminOnly");
        return group;
    }

    private static async Task<IResult> GetAll(
        AppDbContext db, int? buildingId, int? orgId, bool? activeOnly)
    {
        var query = db.Rooms
            .Include(r => r.Building).ThenInclude(b => b.Organization)
            .Include(r => r.Sensors)
            .AsQueryable();

        if (buildingId.HasValue) query = query.Where(r => r.BuildingId == buildingId);
        if (orgId.HasValue)      query = query.Where(r => r.Building.OrgId == orgId);
        if (activeOnly == true)  query = query.Where(r => r.IsActive);

        var rooms = await query.OrderBy(r => r.BuildingId).ThenBy(r => r.Floor).ThenBy(r => r.Name).ToListAsync();
        return Results.Ok(rooms.Select(ToDto));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var r = await db.Rooms
            .Include(r => r.Building).ThenInclude(b => b.Organization)
            .Include(r => r.Sensors).ThenInclude(s => s.Threshold)
            .FirstOrDefaultAsync(r => r.Id == id);

        return r is null ? Results.NotFound() : Results.Ok(ToDetailDto(r));
    }

    private static async Task<IResult> Create(CreateRoomRequest req, AppDbContext db)
    {
        if (!await db.Buildings.AnyAsync(b => b.Id == req.BuildingId))
            return Results.BadRequest(new { error = "Bino topilmadi" });

        var room = new Room
        {
            BuildingId  = req.BuildingId,
            Name        = req.Name,
            Floor       = (short)(req.Floor ?? 1),
            RoomNumber  = req.RoomNumber,
            AreaM2      = req.AreaM2,
            RoomType    = req.RoomType ?? "classroom",
            Capacity    = req.Capacity.HasValue ? (short?)req.Capacity.Value : null,
            IsActive    = true
        };

        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return Results.Created($"/api/rooms/{room.Id}", ToDto(room));
    }

    private static async Task<IResult> Update(int id, UpdateRoomRequest req, AppDbContext db)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return Results.NotFound();

        if (req.Name        != null)   room.Name       = req.Name;
        if (req.Floor.HasValue)        room.Floor      = (short)req.Floor.Value;
        if (req.RoomNumber  != null)   room.RoomNumber = req.RoomNumber;
        if (req.AreaM2.HasValue)       room.AreaM2     = req.AreaM2;
        if (req.RoomType    != null)   room.RoomType   = req.RoomType;
        if (req.Capacity.HasValue)     room.Capacity   = (short)req.Capacity.Value;
        if (req.IsActive.HasValue)     room.IsActive   = req.IsActive.Value;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(room));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return Results.NotFound();
        room.IsActive = false;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // ── DTO helpers ───────────────────────────────────────────────
    private static object ToDto(Room r) => new
    {
        r.Id, r.BuildingId, r.Name, r.Floor, r.RoomNumber,
        r.AreaM2, r.RoomType, r.Capacity, r.IsActive,
        Building = r.Building == null ? null : new
        {
            r.Building.Id, r.Building.Name,
            OrgName = r.Building.Organization?.Name
        },
        SensorsCount  = r.Sensors.Count,
        ActiveSensors = r.Sensors.Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                        DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5))
    };

    private static object ToDetailDto(Room r) => new
    {
        r.Id, r.BuildingId, r.Name, r.Floor, r.RoomNumber,
        r.AreaM2, r.RoomType, r.Capacity, r.IsActive,
        Building = r.Building == null ? null : new
        {
            r.Building.Id, r.Building.Name, r.Building.Floors,
            OrgId   = r.Building.Organization?.Id,
            OrgName = r.Building.Organization?.Name
        },
        Sensors = r.Sensors.Select(s => new
        {
            s.Id, s.SerialNumber, s.Model, s.IsActive,
            s.LocationDesc, s.LastSeenAt,
            IsOnline = s.IsActive && s.LastSeenAt.HasValue &&
                       DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5),
            Threshold = s.Threshold == null ? null : new
            {
                s.Threshold.TempMin, s.Threshold.TempMax,
                s.Threshold.HumidityMin, s.Threshold.HumidityMax
            }
        })
    };
}

public record CreateRoomRequest(
    int BuildingId, string Name, int? Floor, string? RoomNumber,
    decimal? AreaM2, string? RoomType, int? Capacity);

public record UpdateRoomRequest(
    string? Name, int? Floor, string? RoomNumber,
    decimal? AreaM2, string? RoomType, int? Capacity, bool? IsActive);
