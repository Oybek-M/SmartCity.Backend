using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Organizations;

public static class OrganizationEndpoints
{
    public static RouteGroupBuilder MapOrganizationEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/types",                    GetTypes).RequireAuthorization("AllAuthenticated");
        group.MapPost("/types",                   CreateType).RequireAuthorization("AdminUp");
        group.MapPut("/types/{id:int}",           UpdateType).RequireAuthorization("AdminUp");
        group.MapDelete("/types/{id:int}",        DeleteType).RequireAuthorization("AdminUp");
        group.MapGet("/lookup",                   GetLookup).RequireAuthorization("AllAuthenticated");
        group.MapGet("/archive",                  GetArchive).RequireAuthorization("AdminUp");
        group.MapGet("/map-markers",              GetMapMarkers).RequireAuthorization("AllAuthenticated");
        group.MapGet("/",                         GetAll).RequireAuthorization("AllAuthenticated");
        group.MapGet("/{id:int}",                 GetById).RequireAuthorization("AllAuthenticated");
        group.MapPost("/",                        Create).RequireAuthorization("AdminUp");
        group.MapPut("/{id:int}",                 Update).RequireAuthorization("AdminUp");
        group.MapDelete("/{id:int}",              Delete).RequireAuthorization("AdminUp");
        group.MapPost("/{id:int}/restore",        Restore).RequireAuthorization("AdminUp");
        group.MapPatch("/{id:int}/toggle-active", ToggleActive).RequireAuthorization("AdminUp");
        group.MapGet("/{orgId:int}/department-labels",    GetDepartmentLabels).RequireAuthorization("AllAuthenticated");
        group.MapPost("/{orgId:int}/department-labels",   CreateDepartmentLabel).RequireAuthorization("OrgManage");
        group.MapDelete("/{orgId:int}/department-labels/{id:int}", DeleteDepartmentLabel).RequireAuthorization("OrgManage");
        return group;
    }

    private static async Task<IResult> GetDepartmentLabels(int orgId, AppDbContext db, ClaimsPrincipal user)
    {
        if (!user.CanAccessOrg(orgId)) return Results.Forbid();
        var items = await db.DepartmentLabels
            .Where(d => d.OrgId == orgId)
            .OrderBy(d => d.Name)
            .Select(d => new { d.Id, d.Name })
            .ToListAsync();
        return Results.Ok(items);
    }

    private static async Task<IResult> CreateDepartmentLabel(int orgId, CreateDepartmentLabelRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        if (!user.CanAccessOrg(orgId)) return Results.Forbid();
        if (string.IsNullOrWhiteSpace(req.Name))
            return Results.BadRequest(new { error = "Nomi majburiy" });
        if (!await db.Organizations.AnyAsync(o => o.Id == orgId))
            return Results.BadRequest(new { error = "Tashkilot topilmadi" });
        if (await db.DepartmentLabels.AnyAsync(d => d.OrgId == orgId && d.Name == req.Name))
            return Results.BadRequest(new { error = "Bu nom allaqachon mavjud" });

        var label = new DepartmentLabel
        {
            OrgId = orgId, Name = req.Name.Trim(),
            IsActive = true, IsDeleted = false, CreatedDate = DateTime.UtcNow
        };
        db.DepartmentLabels.Add(label);
        await db.SaveChangesAsync();
        return Results.Created($"/api/organizations/{orgId}/department-labels/{label.Id}", new { label.Id, label.Name });
    }

    private static async Task<IResult> DeleteDepartmentLabel(int orgId, int id, AppDbContext db, ClaimsPrincipal user)
    {
        if (!user.CanAccessOrg(orgId)) return Results.Forbid();
        var label = await db.DepartmentLabels.FirstOrDefaultAsync(d => d.Id == id && d.OrgId == orgId);
        if (label is null) return Results.NotFound();

        label.IsDeleted = true; label.DeletedDate = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> GetMapMarkers(AppDbContext db, ClaimsPrincipal user)
    {
        var cutoff = DateTime.UtcNow - TimeSpan.FromMinutes(5);

        var query = db.Organizations
            .Include(o => o.Type)
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .Where(o => o.IsActive && o.Latitude != null && o.Longitude != null)
            .AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var orgId = user.GetOrgId();
            if (orgId.HasValue) query = query.Where(o => o.Id == orgId.Value);
            else return Results.Ok(Array.Empty<object>());
        }

        var orgs = await query.OrderBy(o => o.Name).ToListAsync();

        var markers = orgs.Select(o =>
        {
            var allSensors    = o.Buildings.SelectMany(b => b.Rooms).SelectMany(r => r.Sensors).ToList();
            var totalSensors  = allSensors.Count;
            var onlineSensors = allSensors.Count(s => s.LastSeenAt.HasValue && s.LastSeenAt >= cutoff);

            var status = totalSensors == 0 ? "no-sensors"
                       : onlineSensors == totalSensors ? "ok"
                       : onlineSensors > 0             ? "warning"
                       :                                 "critical";

            return new
            {
                o.Id, o.Name, o.Latitude, o.Longitude,
                Type = new { o.Type?.Name, o.Type?.Icon, o.Type?.Color },
                TotalSensors  = totalSensors,
                OnlineSensors = onlineSensors,
                Status        = status,
            };
        });

        return Results.Ok(markers);
    }

    private static async Task<IResult> GetTypes(AppDbContext db)
        => Results.Ok(await db.OrganizationTypes.ToListAsync());

    private static async Task<IResult> CreateType(CreateOrgTypeRequest req, AppDbContext db)
    {
        // ── Validatsiya ─────
        if (string.IsNullOrWhiteSpace(req.Name))
            return Results.BadRequest(new { error = "Nomi majburiy" });

        if (await db.OrganizationTypes.AnyAsync(t => t.Name == req.Name.Trim()))
            return Results.BadRequest(new { error = "Bu nom allaqachon mavjud" });

        // ── Tashkilot turi yaratish ─────
        var type = new OrganizationType
        {
            Name = req.Name.Trim(),
            Icon = string.IsNullOrWhiteSpace(req.Icon) ? "building" : req.Icon.Trim(),
            Color = string.IsNullOrWhiteSpace(req.Color) ? "#8b5cf6" : req.Color.Trim(),
            IsCitizenFacing = req.IsCitizenFacing,
            Sector = string.IsNullOrWhiteSpace(req.Sector) ? "Boshqa" : req.Sector.Trim()
        };
        db.OrganizationTypes.Add(type);
        await db.SaveChangesAsync();

        return Results.Created($"/api/organizations/types/{type.Id}", type);
    }

    private static async Task<IResult> UpdateType(int id, UpdateOrgTypeRequest req, AppDbContext db)
    {
        var type = await db.OrganizationTypes.FindAsync(id);
        if (type is null) return Results.NotFound();

        // ── Name duplication tekshiring (agar yangilanayotgan bo'lsa) ─────
        if (!string.IsNullOrWhiteSpace(req.Name) && req.Name.Trim() != type.Name)
        {
            if (await db.OrganizationTypes.AnyAsync(t => t.Id != id && t.Name == req.Name.Trim()))
                return Results.BadRequest(new { error = "Bu nom boshqa turda allaqachon mavjud" });
            type.Name = req.Name.Trim();
        }

        // ── Partial update — faqat null bo'lmagan maydonlar ─────
        if (!string.IsNullOrWhiteSpace(req.Icon)) type.Icon = req.Icon.Trim();
        if (!string.IsNullOrWhiteSpace(req.Color)) type.Color = req.Color.Trim();
        if (req.IsCitizenFacing.HasValue) type.IsCitizenFacing = req.IsCitizenFacing.Value;
        if (!string.IsNullOrWhiteSpace(req.Sector)) type.Sector = req.Sector.Trim();

        await db.SaveChangesAsync();
        return Results.Ok(type);
    }

    private static async Task<IResult> DeleteType(int id, AppDbContext db)
    {
        var type = await db.OrganizationTypes.FindAsync(id);
        if (type is null) return Results.NotFound();

        // ── Bog'liqlik tekshiring: agar shu turga tegishli tashkilot bor ─────
        if (await db.Organizations.AnyAsync(o => o.TypeId == id))
            return Results.BadRequest(new { error = "Bu turga tegishli tashkilotlar bor, avval ularni boshqa turga o'tkazing" });

        db.OrganizationTypes.Remove(type);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> GetLookup(AppDbContext db, ClaimsPrincipal user)
    {
        var query = db.Organizations.Include(o => o.Type).Where(o => o.IsActive).AsQueryable();
        if (!user.IsGlobalAdmin())
        {
            var orgId = user.GetOrgId();
            if (orgId.HasValue) query = query.Where(o => o.Id == orgId.Value);
            else return Results.Ok(Array.Empty<object>());
        }
        var items = await query.OrderBy(o => o.Name)
            .Select(o => new
            {
                o.Id, o.Name, o.District,
                TypeId = o.TypeId, Sector = o.Type!.Sector
            })
            .ToListAsync();
        return Results.Ok(items);
    }

    private static async Task<IResult> GetArchive(AppDbContext db, ClaimsPrincipal user, int page = 1, int pageSize = 20)
    {
        if (!user.IsGlobalAdmin())
            return Results.Forbid();

        var query = db.Organizations.IgnoreQueryFilters()
            .Include(o => o.Type)
            .Where(o => o.IsDeleted)
            .AsQueryable();

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(o => o.DeletedDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            items.Select(ToSummaryDto),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetAll(
        AppDbContext db, ClaimsPrincipal user,
        int? typeId, string? district, string? search, bool? activeOnly,
        int page = 1, int pageSize = 20)
    {
        var query = db.Organizations
            .Include(o => o.Type)
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var orgId = user.GetOrgId();
            if (orgId.HasValue) query = query.Where(o => o.Id == orgId.Value);
            else return Results.Ok(new PagedResult<object>([], 0, page, pageSize, 0));
        }

        if (typeId.HasValue)    query = query.Where(o => o.TypeId == typeId);
        if (!string.IsNullOrWhiteSpace(district)) query = query.Where(o => o.District == district);
        if (activeOnly == true) query = query.Where(o => o.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(o => o.Name.ToLower().Contains(search.ToLower()) ||
                                     (o.FullName != null && o.FullName.ToLower().Contains(search.ToLower())));

        var total = await query.CountAsync();
        var orgs  = await query.OrderBy(o => o.TypeId).ThenBy(o => o.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            orgs.Select(ToSummaryDto),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var org = await db.Organizations
            .Include(o => o.Type)
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (org is null) return Results.NotFound();

        var employeesCount = await db.Employees.CountAsync(e => e.OrgId == id);
        return Results.Ok(ToDetailDto(org, employeesCount));
    }

    private static async Task<IResult> Create(CreateOrgRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        if (!await db.OrganizationTypes.AnyAsync(t => t.Id == req.TypeId))
            return Results.BadRequest(new { error = "Tashkilot turi topilmadi" });

        var org = new Organization
        {
            TypeId         = req.TypeId,
            Name           = req.Name,
            FullName       = req.FullName,
            District       = req.District,
            Address        = req.Address,
            Latitude       = req.Latitude,
            Longitude      = req.Longitude,
            Phone          = req.Phone,
            Responsible    = req.Responsible,
            TelegramChatId = req.TelegramChatId,
            CreatorId      = user.GetUserId() > 0 ? user.GetUserId() : null,
            CreatedDate    = DateTime.UtcNow
        };
        db.Organizations.Add(org);
        await db.SaveChangesAsync();
        return Results.Created($"/api/organizations/{org.Id}", ToSummaryDto(org));
    }

    private static async Task<IResult> Update(int id, UpdateOrgRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        var org = await db.Organizations.FindAsync(id);
        if (org is null) return Results.NotFound();

        if (req.Name        != null) org.Name        = req.Name;
        if (req.FullName    != null) org.FullName    = req.FullName;
        if (req.District    != null) org.District    = req.District;
        if (req.Address     != null) org.Address     = req.Address;
        if (req.Phone       != null) org.Phone       = req.Phone;
        if (req.Responsible != null) org.Responsible = req.Responsible;
        if (req.Latitude.HasValue)   org.Latitude    = req.Latitude;
        if (req.Longitude.HasValue)  org.Longitude   = req.Longitude;
        if (req.TelegramChatId.HasValue) org.TelegramChatId = req.TelegramChatId;

        org.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        org.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToSummaryDto(org));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var org = await db.Organizations
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (org is null) return Results.NotFound();

        var deletorId = user.GetUserId() > 0 ? (int?)user.GetUserId() : null;
        var now       = DateTime.UtcNow;

        org.IsDeleted   = true;
        org.DeletorId   = deletorId;
        org.DeletedDate = now;

        foreach (var b in org.Buildings)
        {
            b.IsDeleted = true; b.DeletorId = deletorId; b.DeletedDate = now;
            foreach (var r in b.Rooms)
            {
                r.IsDeleted = true; r.DeletorId = deletorId; r.DeletedDate = now;
                foreach (var s in r.Sensors)
                    { s.IsDeleted = true; s.DeletorId = deletorId; s.DeletedDate = now; }
            }
        }
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Restore(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var org = await db.Organizations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == id && o.IsDeleted);
        if (org is null) return Results.NotFound();

        org.IsDeleted   = false;
        org.DeletorId   = null;
        org.DeletedDate = null;
        org.EditorId    = user.GetUserId() > 0 ? user.GetUserId() : null;
        org.EditedDate  = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToSummaryDto(org));
    }

    private static async Task<IResult> ToggleActive(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var org = await db.Organizations.FindAsync(id);
        if (org is null) return Results.NotFound();

        org.IsActive   = !org.IsActive;
        org.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        org.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(new { org.Id, org.IsActive });
    }

    private static object ToSummaryDto(Organization o)
    {
        var totalSensors  = o.Buildings?.SelectMany(b => b.Rooms).SelectMany(r => r.Sensors).Count() ?? 0;
        var activeSensors = o.Buildings?.SelectMany(b => b.Rooms).SelectMany(r => r.Sensors)
            .Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                        DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5)) ?? 0;
        return new
        {
            o.Id, o.Name, o.FullName, o.District, o.Address, o.Phone, o.Responsible,
            o.Latitude, o.Longitude, o.IsActive, o.IsDeleted, o.CreatedDate,
            o.TelegramChatId,
            Type = new { o.Type?.Id, o.Type?.Name, o.Type?.Icon, o.Type?.Color },
            BuildingsCount = o.Buildings?.Count ?? 0,
            TotalSensors   = totalSensors,
            ActiveSensors  = activeSensors,
        };
    }

    private static object ToDetailDto(Organization o, int employeesCount = 0) => new
    {
        o.Id, o.Name, o.FullName, o.District, o.Address, o.Phone, o.Responsible,
        o.Latitude, o.Longitude, o.IsActive, o.IsDeleted, o.CreatedDate,
        EmployeesCount = employeesCount,
        Type = new { o.Type?.Id, o.Type?.Name, o.Type?.Icon, o.Type?.Color },
        Buildings = o.Buildings?.Select(b => new
        {
            b.Id, b.Name, b.Floors, b.TotalRooms, b.IsActive, b.IsDeleted,
            RoomsCount   = b.Rooms?.Count ?? 0,
            SensorsCount = b.Rooms?.SelectMany(r => r.Sensors).Count() ?? 0
        }) ?? []
    };
}

public record CreateOrgRequest(int TypeId, string Name, string? FullName, string? District, string? Address,
    double? Latitude, double? Longitude, string? Phone, string? Responsible, long? TelegramChatId);
public record UpdateOrgRequest(string? Name, string? FullName, string? District, string? Address,
    double? Latitude, double? Longitude, string? Phone, string? Responsible, long? TelegramChatId);
public record CreateOrgTypeRequest(string Name, string? Icon, string? Color, bool IsCitizenFacing, string? Sector);
public record UpdateOrgTypeRequest(string? Name, string? Icon, string? Color, bool? IsCitizenFacing, string? Sector);
public record CreateDepartmentLabelRequest(string Name);
