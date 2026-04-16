using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Services;

namespace SmartCity.Api.Features.Auth;

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/login", Login).AllowAnonymous();
        return group;
    }

    private static async Task<IResult> Login(
        LoginRequest req, AppDbContext db, JwtService jwt)
    {
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Email == req.Email && u.IsActive && !u.IsDeleted);

        if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Results.Unauthorized();

        user.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return Results.Ok(new LoginResponse(
            Token:    jwt.Generate(user),
            UserId:   user.Id,
            Name:     user.Name,
            Email:    user.Email,
            Role:     user.Role,
            OrgId:    user.OrgId
        ));
    }
}

public record LoginRequest(string Email, string Password);
public record LoginResponse(string Token, int UserId, string Name, string Email, string Role, int? OrgId);
