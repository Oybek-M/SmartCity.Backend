using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.AuditLog;

public static class AuditEndpoints
{
    public static RouteGroupBuilder MapAuditEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetLogs).RequireAuthorization("AdminUp");
        return group;
    }

    private static async Task<IResult> GetLogs(
        AppDbContext db,
        int     page       = 1,
        int     pageSize   = 50,
        string? action     = null,
        string? userEmail  = null,
        string? from       = null,
        string? to         = null)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(action))
            query = query.Where(x => x.Action == action);
        if (!string.IsNullOrEmpty(userEmail))
            query = query.Where(x => x.UserEmail != null && x.UserEmail.Contains(userEmail));
        if (DateTime.TryParse(from, out var fromDate))
            query = query.Where(x => x.CreatedAt >= fromDate.ToUniversalTime());
        if (DateTime.TryParse(to, out var toDate))
            query = query.Where(x => x.CreatedAt <= toDate.ToUniversalTime());

        var total = await query.CountAsync();
        var totalPages = (int)Math.Ceiling((double)total / pageSize);

        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id, x.UserId, x.UserEmail, x.Action,
                x.EntityType, x.EntityId, x.Details,
                x.IpAddress, x.CreatedAt
            })
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            Items:      items.Cast<object>(),
            TotalCount: total,
            Page:       page,
            PageSize:   pageSize,
            TotalPages: totalPages));
    }
}
