using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Buildings;

public static class BuildingEndpoints
{
    public static RouteGroupBuilder MapBuildingEndpoints(this RouteGroupBuilder group)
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

    private static async Task<IResult> GetLookup(AppDbContext db, ClaimsPrincipal user, int? orgId)
    {
        var query = db.Buildings.Where(b => b.IsActive).AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var userOrgId = user.GetOrgId();
            if (userOrgId.HasValue) query = query.Where(b => b.OrgId == userOrgId.Value);
            else return Results.Ok(Array.Empty<object>());
        }
        else if (orgId.HasValue)
        {
            query = query.Where(b => b.OrgId == orgId.Value);
        }

        var items = await query.OrderBy(b => b.Name)
            .Select(b => new { b.Id, b.Name, b.OrgId })
            .ToListAsync();
        return Results.Ok(items);
    }

    private static async Task<IResult> GetArchive(AppDbContext db, ClaimsPrincipal user, int page = 1, int pageSize = 20)
    {
        if (!user.IsGlobalAdmin())
            return Results.Forbid();

        var query = db.Buildings.IgnoreQueryFilters()
            .Include(b => b.Organization).ThenInclude(o => o.Type)
            .Where(b => b.IsDeleted)
            .AsQueryable();

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(b => b.DeletedDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            items.Select(b => ToDto(b)),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetAll(
        AppDbContext db, ClaimsPrincipal user,
        int? orgId, bool? activeOnly,
        int page = 1, int pageSize = 20)
    {
        var query = db.Buildings
            .Include(b => b.Organization).ThenInclude(o => o.Type)
            .Include(b => b.Rooms).ThenInclude(r => r.Sensors)
            .AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var userOrgId = user.GetOrgId();
            if (userOrgId.HasValue) query = query.Where(b => b.OrgId == userOrgId.Value);
            else return Results.Ok(new PagedResult<object>([], 0, page, pageSize, 0));
        }
        else if (orgId.HasValue)
        {
            query = query.Where(b => b.OrgId == orgId.Value);
        }

        if (activeOnly == true) query = query.Where(b => b.IsActive);

        var total     = await query.CountAsync();
        var buildings = await query.OrderBy(b => b.OrgId).ThenBy(b => b.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            buildings.Select(b => ToDto(b)),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var b = await db.Buildings
            .Include(b => b.Organization).ThenInclude(o => o.Type)
            .Include(b => b.Rooms).ThenInclude(r => r.Sensors)
            .FirstOrDefaultAsync(b => b.Id == id);

        return b is null ? Results.NotFound() : Results.Ok(ToDetailDto(b));
    }

    private static async Task<IResult> Create(CreateBuildingRequest req, AppDbContext db, ClaimsPrincipal user)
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
            CreatorId  = user.GetUserId() > 0 ? user.GetUserId() : null,
            CreatedDate = DateTime.UtcNow
        };

        db.Buildings.Add(building);
        await db.SaveChangesAsync();
        return Results.Created($"/api/buildings/{building.Id}", ToDto(building));
    }

    private static async Task<IResult> Update(int id, UpdateBuildingRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        var building = await db.Buildings.FindAsync(id);
        if (building is null) return Results.NotFound();

        if (req.Name      != null)   building.Name       = req.Name;
        if (req.Floors.HasValue)     building.Floors     = (short)req.Floors.Value;
        if (req.TotalRooms.HasValue) building.TotalRooms = (short)req.TotalRooms.Value;
        if (req.YearBuilt.HasValue)  building.YearBuilt  = (short)req.YearBuilt.Value;

        building.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        building.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(building));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var building = await db.Buildings
            .Include(b => b.Rooms)
                .ThenInclude(r => r.Sensors)
            .FirstOrDefaultAsync(b => b.Id == id);
        if (building is null) return Results.NotFound();

        var deletorId = user.GetUserId() > 0 ? (int?)user.GetUserId() : null;
        var now       = DateTime.UtcNow;

        building.IsDeleted   = true;
        building.DeletorId   = deletorId;
        building.DeletedDate = now;

        foreach (var r in building.Rooms)
        {
            r.IsDeleted = true; r.DeletorId = deletorId; r.DeletedDate = now;
            foreach (var s in r.Sensors)
                { s.IsDeleted = true; s.DeletorId = deletorId; s.DeletedDate = now; }
        }
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Restore(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var building = await db.Buildings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == id && b.IsDeleted);
        if (building is null) return Results.NotFound();

        building.IsDeleted   = false;
        building.DeletorId   = null;
        building.DeletedDate = null;
        building.EditorId    = user.GetUserId() > 0 ? user.GetUserId() : null;
        building.EditedDate  = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(building));
    }

    private static async Task<IResult> ToggleActive(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var building = await db.Buildings.FindAsync(id);
        if (building is null) return Results.NotFound();

        building.IsActive   = !building.IsActive;
        building.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        building.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(new { building.Id, building.IsActive });
    }

    // ── DTO helpers ───────────────────────────────────────────────
    private static object ToDto(Building b)
    {
        var totalSensors  = b.Rooms?.SelectMany(r => r.Sensors).Count() ?? 0;
        var activeSensors = b.Rooms?.SelectMany(r => r.Sensors)
            .Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                        DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5)) ?? 0;

        return new
        {
            b.Id, b.OrgId, b.Name, b.Floors, b.TotalRooms, b.YearBuilt,
            b.IsActive, b.IsDeleted, b.CreatedDate,
            Organization = b.Organization == null ? null : new
            {
                b.Organization.Id, b.Organization.Name,
                Type = new { b.Organization.Type?.Id, b.Organization.Type?.Name, b.Organization.Type?.Icon, b.Organization.Type?.Color }
            },
            RoomsCount    = b.Rooms?.Count ?? 0,
            TotalSensors  = totalSensors,
            ActiveSensors = activeSensors
        };
    }

    private static object ToDetailDto(Building b) => new
    {
        b.Id, b.OrgId, b.Name, b.Floors, b.TotalRooms, b.YearBuilt,
        b.IsActive, b.IsDeleted, b.CreatedDate,
        Organization = b.Organization == null ? null : new
        {
            b.Organization.Id, b.Organization.Name,
            Type = new { b.Organization.Type?.Id, b.Organization.Type?.Name, b.Organization.Type?.Icon, b.Organization.Type?.Color }
        },
        Rooms = b.Rooms?.Select(r => new
        {
            r.Id, r.Name, r.Floor, r.RoomNumber, r.RoomType, r.IsActive, r.IsDeleted,
            SensorsCount  = r.Sensors?.Count ?? 0,
            ActiveSensors = r.Sensors?.Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                            DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5)) ?? 0
        }) ?? []
    };
}

public record CreateBuildingRequest(int OrgId, string Name, int? Floors, int? TotalRooms, int? YearBuilt);
public record UpdateBuildingRequest(string? Name, int? Floors, int? TotalRooms, int? YearBuilt);
