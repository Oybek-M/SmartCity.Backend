using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Features.AuditLog;
using SmartCity.Api.Services;
using System.Security.Claims;

namespace SmartCity.Api.Features.Auth;

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/login",   Login).AllowAnonymous();
        group.MapPost("/refresh", Refresh).RequireAuthorization("AllAuthenticated");
        return group;
    }

    private static async Task<IResult> Login(
        LoginRequest    req,
        AppDbContext    db,
        JwtService      jwt,
        LoginRateLimiter rateLimiter,
        AuditService    audit,
        HttpContext      http)
    {
        var ip = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        if (rateLimiter.IsBlocked(ip))
        {
            await audit.LogAsync("login_blocked", details: req.Email, ipAddress: ip);
            return Results.Json(
                new { message = "Juda ko'p urinish. 15 daqiqadan so'ng qayta urining." },
                statusCode: 429);
        }

        var user = await db.Users
            .Include(u => u.UserModules)
            .Include(u => u.UserDistricts)
            .FirstOrDefaultAsync(u => u.Email == req.Email && u.IsActive && !u.IsDeleted);

        if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
        {
            rateLimiter.RecordFailure(ip);
            await audit.LogAsync("login_failed", details: req.Email, ipAddress: ip);
            return Results.Unauthorized();
        }

        rateLimiter.Reset(ip);
        user.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await audit.LogAsync("login", userId: user.Id, userEmail: user.Email, ipAddress: ip);

        var modules   = user.UserModules.Select(m => m.ModuleKey).ToArray();
        var districts = user.UserDistricts.Select(d => d.District).ToArray();

        return Results.Ok(new LoginResponse(
            Token:     jwt.Generate(user, modules, districts),
            UserId:    user.Id,
            Name:      user.Name,
            Email:     user.Email,
            Role:      user.Role,
            OrgId:     user.OrgId,
            Modules:   modules,
            Districts: districts,
            CanViewAttenxPii: user.CanViewAttenxPii
        ));
    }

    // Yangi token olish — mavjud valid token bilan (sessiyani uzaytirish)
    private static async Task<IResult> Refresh(
        ClaimsPrincipal principal, AppDbContext db, JwtService jwt)
    {
        var idClaim = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? principal.FindFirstValue("sub");
        if (!int.TryParse(idClaim, out var userId))
            return Results.Unauthorized();

        var user = await db.Users
            .Include(u => u.UserModules)
            .Include(u => u.UserDistricts)
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive && !u.IsDeleted);
        if (user is null)
            return Results.Unauthorized();

        user.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var modules   = user.UserModules.Select(m => m.ModuleKey).ToArray();
        var districts = user.UserDistricts.Select(d => d.District).ToArray();

        return Results.Ok(new LoginResponse(
            Token:     jwt.Generate(user, modules, districts),
            UserId:    user.Id,
            Name:      user.Name,
            Email:     user.Email,
            Role:      user.Role,
            OrgId:     user.OrgId,
            Modules:   modules,
            Districts: districts,
            CanViewAttenxPii: user.CanViewAttenxPii
        ));
    }
}

public record LoginRequest(string Email, string Password);
public record LoginResponse(string Token, int UserId, string Name, string Email, string Role, int? OrgId, string[] Modules, string[] Districts, bool CanViewAttenxPii);
