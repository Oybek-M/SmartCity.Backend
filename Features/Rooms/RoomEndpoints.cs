using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Rooms;

public static class RoomEndpoints
{
    public static RouteGroupBuilder MapRoomEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/lookup",                   GetLookup).RequireAuthorization("AllAuthenticated");
        group.MapGet("/archive",                  GetArchive).RequireAuthorization("AdminUp");
        group.MapGet("/",                         GetAll).RequireAuthorization("AllAuthenticated");
        group.MapGet("/{id:int}",                 GetById).RequireAuthorization("AllAuthenticated");
        group.MapPost("/",                        Create).RequireAuthorization("AdminUp");
        group.MapPut("/{id:int}",                 Update).RequireAuthorization("AdminUp");
        group.MapDelete("/{id:int}",              Delete).RequireAuthorization("AdminUp");
        group.MapPost("/{id:int}/restore",        Restore).RequireAuthorization("AdminUp");
        group.MapPatch("/{id:int}/toggle-active", ToggleActive).RequireAuthorization("AdminUp");
        return group;
    }

    private static async Task<IResult> GetLookup(AppDbContext db, ClaimsPrincipal user, int? buildingId)
    {
        var query = db.Rooms
            .Include(r => r.Building)
            .Where(r => r.IsActive)
            .AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var userOrgId = user.GetOrgId();
            if (userOrgId.HasValue) query = query.Where(r => r.Building.OrgId == userOrgId.Value);
            else return Results.Ok(Array.Empty<object>());
        }

        if (buildingId.HasValue)
            query = query.Where(r => r.BuildingId == buildingId.Value);

        var items = await query.OrderBy(r => r.Name)
            .Select(r => new { r.Id, r.Name, r.BuildingId, OrgId = r.Building.OrgId })
            .ToListAsync();
        return Results.Ok(items);
    }

    private static async Task<IResult> GetArchive(AppDbContext db, ClaimsPrincipal user, int page = 1, int pageSize = 20)
    {
        if (!user.IsGlobalAdmin())
            return Results.Forbid();

        var query = db.Rooms.IgnoreQueryFilters()
            .Include(r => r.Building).ThenInclude(b => b.Organization)
            .Where(r => r.IsDeleted)
            .AsQueryable();

        var total = await query.CountAsync();
        var rooms = await query.OrderByDescending(r => r.DeletedDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            rooms.Select(ToDto),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetAll(
        AppDbContext db, ClaimsPrincipal user,
        int? buildingId, int? orgId, bool? activeOnly,
        int page = 1, int pageSize = 20)
    {
        var query = db.Rooms
            .Include(r => r.Building).ThenInclude(b => b.Organization)
            .Include(r => r.Sensors)
            .AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var userOrgId = user.GetOrgId();
            if (userOrgId.HasValue) query = query.Where(r => r.Building.OrgId == userOrgId.Value);
            else return Results.Ok(new PagedResult<object>([], 0, page, pageSize, 0));
        }
        else if (orgId.HasValue)
        {
            query = query.Where(r => r.Building.OrgId == orgId.Value);
        }

        if (buildingId.HasValue) query = query.Where(r => r.BuildingId == buildingId.Value);
        if (activeOnly == true)  query = query.Where(r => r.IsActive);

        var total = await query.CountAsync();
        var rooms = await query.OrderBy(r => r.BuildingId).ThenBy(r => r.Floor).ThenBy(r => r.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            rooms.Select(ToDto),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var r = await db.Rooms
            .Include(r => r.Building).ThenInclude(b => b.Organization)
            .Include(r => r.Sensors).ThenInclude(s => s.Threshold)
            .FirstOrDefaultAsync(r => r.Id == id);

        return r is null ? Results.NotFound() : Results.Ok(ToDetailDto(r));
    }

    private static async Task<IResult> Create(CreateRoomRequest req, AppDbContext db, ClaimsPrincipal user)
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
            CreatorId   = user.GetUserId() > 0 ? user.GetUserId() : null,
            CreatedDate = DateTime.UtcNow
        };

        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return Results.Created($"/api/rooms/{room.Id}", ToDto(room));
    }

    private static async Task<IResult> Update(int id, UpdateRoomRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return Results.NotFound();

        if (req.Name      != null)   room.Name       = req.Name;
        if (req.Floor.HasValue)      room.Floor      = (short)req.Floor.Value;
        if (req.RoomNumber != null)  room.RoomNumber = req.RoomNumber;
        if (req.AreaM2.HasValue)     room.AreaM2     = req.AreaM2;
        if (req.RoomType  != null)   room.RoomType   = req.RoomType;
        if (req.Capacity.HasValue)   room.Capacity   = (short)req.Capacity.Value;

        room.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        room.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(room));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var room = await db.Rooms
            .Include(r => r.Sensors)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (room is null) return Results.NotFound();

        var deletorId = user.GetUserId() > 0 ? (int?)user.GetUserId() : null;
        var now       = DateTime.UtcNow;

        room.IsDeleted   = true;
        room.DeletorId   = deletorId;
        room.DeletedDate = now;

        foreach (var s in room.Sensors)
            { s.IsDeleted = true; s.DeletorId = deletorId; s.DeletedDate = now; }

        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Restore(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var room = await db.Rooms.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == id && r.IsDeleted);
        if (room is null) return Results.NotFound();

        room.IsDeleted   = false;
        room.DeletorId   = null;
        room.DeletedDate = null;
        room.EditorId    = user.GetUserId() > 0 ? user.GetUserId() : null;
        room.EditedDate  = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(room));
    }

    private static async Task<IResult> ToggleActive(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return Results.NotFound();

        room.IsActive   = !room.IsActive;
        room.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        room.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(new { room.Id, room.IsActive });
    }

    // ── DTO helpers ───────────────────────────────────────────────
    private static object ToDto(Room r) => new
    {
        r.Id, r.BuildingId, r.Name, r.Floor, r.RoomNumber,
        r.AreaM2, r.RoomType, r.Capacity, r.IsActive, r.IsDeleted, r.CreatedDate,
        Building = r.Building == null ? null : new
        {
            r.Building.Id, r.Building.Name,
            OrgId   = r.Building.OrgId,
            OrgName = r.Building.Organization?.Name
        },
        SensorsCount  = r.Sensors?.Count ?? 0,
        ActiveSensors = r.Sensors?.Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                        DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5)) ?? 0
    };

    private static object ToDetailDto(Room r) => new
    {
        r.Id, r.BuildingId, r.Name, r.Floor, r.RoomNumber,
        r.AreaM2, r.RoomType, r.Capacity, r.IsActive, r.IsDeleted, r.CreatedDate,
        Building = r.Building == null ? null : new
        {
            r.Building.Id, r.Building.Name, r.Building.Floors,
            OrgId   = r.Building.OrgId,
            OrgName = r.Building.Organization?.Name
        },
        Sensors = r.Sensors?.Select(s => new
        {
            s.Id, s.SerialNumber, SensorType = s.SensorType.ToString(), s.IsActive,
            s.LocationDesc, s.LastSeenAt,
            IsOnline = s.IsActive && s.LastSeenAt.HasValue &&
                       DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5),
            Threshold = s.Threshold == null ? null : new
            {
                s.Threshold.TempMin, s.Threshold.TempMax,
                s.Threshold.HumidityMin, s.Threshold.HumidityMax
            }
        }) ?? []
    };
}

public record CreateRoomRequest(
    int BuildingId, string Name, int? Floor, string? RoomNumber,
    decimal? AreaM2, string? RoomType, int? Capacity);

public record UpdateRoomRequest(
    string? Name, int? Floor, string? RoomNumber,
    decimal? AreaM2, string? RoomType, int? Capacity);
