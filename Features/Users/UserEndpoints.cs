using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Users;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/",                         GetAll).RequireAuthorization("AdminUp");
        group.MapGet("/{id:int}",                 GetById).RequireAuthorization("AdminUp");
        group.MapGet("/archive",                  GetArchive).RequireAuthorization("AdminUp");
        group.MapPost("/",                        Create).RequireAuthorization("AdminUp");
        group.MapPut("/{id:int}",                 Update).RequireAuthorization("AdminUp");
        group.MapDelete("/{id:int}",              Delete).RequireAuthorization("AdminUp");
        group.MapPost("/{id:int}/restore",        Restore).RequireAuthorization("AdminUp");
        group.MapPatch("/{id:int}/toggle-active", ToggleActive).RequireAuthorization("AdminUp");
        group.MapPost("/{id:int}/set-password",   SetPassword).RequireAuthorization("AdminUp");
        group.MapPut("/{id:int}/modules",         SetModules).RequireAuthorization("AdminUp");
        group.MapPut("/{id:int}/districts",       SetDistricts).RequireAuthorization("AdminUp");
        return group;
    }

    private static async Task<IResult> GetAll(
        AppDbContext db, ClaimsPrincipal user,
        string? search, bool? activeOnly, int? orgId, string? role,
        int page = 1, int pageSize = 20)
    {
        var query = db.Users
            .Include(u => u.Organization)
            .Include(u => u.UserModules)
            .Include(u => u.UserDistricts)
            .AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var claimOrgId = user.GetOrgId();
            if (claimOrgId.HasValue) query = query.Where(u => u.OrgId == claimOrgId.Value);
            else return Results.Ok(new PagedResult<object>([], 0, page, pageSize, 0));
        }
        else if (orgId.HasValue)
        {
            query = query.Where(u => u.OrgId == orgId.Value);
        }

        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => u.Role == role);
        if (activeOnly == true) query = query.Where(u => u.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u => u.Name.ToLower().Contains(search.ToLower()) ||
                                     u.Email.ToLower().Contains(search.ToLower()));

        var total = await query.CountAsync();
        var users = await query.OrderBy(u => u.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            users.Select(ToDto),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var u = await db.Users
            .Include(x => x.Organization)
            .Include(x => x.UserModules)
            .Include(x => x.UserDistricts)
            .FirstOrDefaultAsync(x => x.Id == id);
        return u is null ? Results.NotFound() : Results.Ok(ToDto(u));
    }

    private static async Task<IResult> GetArchive(AppDbContext db, ClaimsPrincipal user, int page = 1, int pageSize = 20)
    {
        if (!user.IsAdminUp()) return Results.Forbid();
        var query = db.Users.IgnoreQueryFilters()
            .Include(u => u.Organization)
            .Include(u => u.UserModules)
            .Include(u => u.UserDistricts)
            .Where(u => u.IsDeleted);

        var total = await query.CountAsync();
        var users = await query.OrderByDescending(u => u.DeletedDate)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return Results.Ok(new PagedResult<object>(
            users.Select(ToDto),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    private static async Task<IResult> Create(CreateUserRequest req, AppDbContext db, ClaimsPrincipal actor)
    {
        if (await db.Users.AnyAsync(u => u.Email == req.Email))
            return Results.Conflict(new { error = "Bu email allaqachon mavjud" });

        if (req.Role == "orgresponsible" && !(req.OrgId > 0))
            return Results.BadRequest(new { error = "Mas'ul rolida tashkilot tanlash majburiy" });

        var u = new User
        {
            OrgId        = req.OrgId,
            Name         = req.Name,
            Email        = req.Email,
            Role         = req.Role,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            CreatorId    = actor.GetUserId() > 0 ? actor.GetUserId() : null,
            CreatedDate  = DateTime.UtcNow
        };
        db.Users.Add(u);
        await db.SaveChangesAsync();
        return Results.Created($"/api/users/{u.Id}", ToDto(u));
    }

    private static async Task<IResult> Update(int id, UpdateUserRequest req, AppDbContext db, ClaimsPrincipal actor)
    {
        var u = await db.Users.FindAsync(id);
        if (u is null) return Results.NotFound();

        if (req.Name  != null) u.Name  = req.Name;
        if (req.Email != null) u.Email = req.Email;
        if (req.Role  != null) u.Role  = req.Role;
        if (req.OrgId.HasValue) u.OrgId = req.OrgId == 0 ? null : req.OrgId;
        if (req.CanViewAttenxPii.HasValue) u.CanViewAttenxPii = req.CanViewAttenxPii.Value;

        if (u.Role == "orgresponsible" && !(u.OrgId > 0))
            return Results.BadRequest(new { error = "Mas'ul rolida tashkilot tanlash majburiy" });

        u.EditorId   = actor.GetUserId() > 0 ? actor.GetUserId() : null;
        u.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(u));
    }

    private static async Task<IResult> Delete(int id, AppDbContext db, ClaimsPrincipal actor)
    {
        var u = await db.Users.FindAsync(id);
        if (u is null) return Results.NotFound();

        u.IsDeleted   = true;
        u.DeletorId   = actor.GetUserId() > 0 ? actor.GetUserId() : null;
        u.DeletedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Restore(int id, AppDbContext db, ClaimsPrincipal actor)
    {
        var u = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id && x.IsDeleted);
        if (u is null) return Results.NotFound();

        u.IsDeleted   = false;
        u.DeletorId   = null;
        u.DeletedDate = null;
        u.EditorId    = actor.GetUserId() > 0 ? actor.GetUserId() : null;
        u.EditedDate  = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(u));
    }

    private static async Task<IResult> ToggleActive(int id, AppDbContext db, ClaimsPrincipal actor)
    {
        var u = await db.Users.FindAsync(id);
        if (u is null) return Results.NotFound();

        u.IsActive   = !u.IsActive;
        u.EditorId   = actor.GetUserId() > 0 ? actor.GetUserId() : null;
        u.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(new { u.Id, u.IsActive });
    }

    private static async Task<IResult> SetPassword(int id, SetPasswordRequest req, AppDbContext db, ClaimsPrincipal actor)
    {
        if (string.IsNullOrWhiteSpace(req.NewPassword) || req.NewPassword.Length < 6)
            return Results.BadRequest(new { error = "Parol kamida 6 ta belgidan iborat bo'lishi kerak" });

        var u = await db.Users.FindAsync(id);
        if (u is null) return Results.NotFound();

        u.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword);
        u.EditorId     = actor.GetUserId() > 0 ? actor.GetUserId() : null;
        u.EditedDate   = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(new { message = "Parol yangilandi" });
    }

    private static async Task<IResult> SetModules(int id, SetModulesRequest req, AppDbContext db)
    {
        var user = await db.Users.Include(u => u.UserModules).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return Results.NotFound();

        db.UserModules.RemoveRange(user.UserModules);

        foreach (var key in req.Modules.Distinct())
            db.UserModules.Add(new UserModule { UserId = id, ModuleKey = key });

        await db.SaveChangesAsync();
        return Results.Ok(new { userId = id, modules = req.Modules.Distinct().ToArray() });
    }

    private static async Task<IResult> SetDistricts(int id, SetDistrictsRequest req, AppDbContext db)
    {
        var user = await db.Users.Include(u => u.UserDistricts).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return Results.NotFound();

        db.UserDistricts.RemoveRange(user.UserDistricts);

        foreach (var district in req.Districts.Distinct())
            db.UserDistricts.Add(new UserDistrict { UserId = id, District = district });

        await db.SaveChangesAsync();
        return Results.Ok(new { userId = id, districts = req.Districts.Distinct().ToArray() });
    }

    private static object ToDto(User u) => new
    {
        u.Id, u.OrgId, u.Name, u.Email, u.Role, u.CanViewAttenxPii,
        u.IsActive, u.IsDeleted, u.CreatedDate, u.LastLoginAt,
        OrgName = u.Organization?.Name,
        Modules   = u.UserModules.Select(m => m.ModuleKey).ToArray(),
        Districts = u.UserDistricts.Select(d => d.District).ToArray(),
    };
}

public record CreateUserRequest(string Name, string Email, string Password, string Role, int? OrgId);
public record UpdateUserRequest(string? Name, string? Email, string? Role, int? OrgId, bool? CanViewAttenxPii);
public record SetPasswordRequest(string NewPassword);
public record SetModulesRequest(string[] Modules);
public record SetDistrictsRequest(string[] Districts);
