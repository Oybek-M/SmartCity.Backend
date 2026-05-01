using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.Alerts;

public static class AlertEndpoints
{
    public static RouteGroupBuilder MapAlertEndpoints(this RouteGroupBuilder group)
    {
        // Alerts
        group.MapGet("/",                       GetAll).RequireAuthorization("AllAuthenticated");
        group.MapGet("/{id:long}",              GetById).RequireAuthorization("AllAuthenticated");
        group.MapPost("/{id:long}/resolve",     Resolve).RequireAuthorization("OperatorUp");

        // Thresholds
        group.MapGet("/thresholds",             GetThresholds).RequireAuthorization("AllAuthenticated");
        group.MapGet("/thresholds/{id:int}",    GetThresholdById).RequireAuthorization("AllAuthenticated");
        group.MapPost("/thresholds",            CreateThreshold).RequireAuthorization("AdminUp");
        group.MapPut("/thresholds/{id:int}",    UpdateThreshold).RequireAuthorization("AdminUp");
        group.MapDelete("/thresholds/{id:int}", DeleteThreshold).RequireAuthorization("AdminUp");

        return group;
    }

    // ── Alertlar ro'yxati ─────────────────────────────────────────
    private static async Task<IResult> GetAll(
        AppDbContext db,
        int? sensorId, int? orgId, string? alertType,
        bool? unresolvedOnly, int page = 1, int pageSize = 50)
    {
        pageSize = Math.Min(pageSize, 200);
        var skip = (page - 1) * pageSize;

        var query = db.Alerts
            .Include(a => a.Sensor)
                .ThenInclude(s => s.Room)
                    .ThenInclude(r => r.Building)
                        .ThenInclude(b => b.Organization)
            .AsQueryable();

        if (sensorId.HasValue)        query = query.Where(a => a.SensorId == sensorId);
        if (orgId.HasValue)           query = query.Where(a => a.Sensor.Room.Building.OrgId == orgId);
        if (!string.IsNullOrEmpty(alertType)) query = query.Where(a => a.AlertType == alertType);
        if (unresolvedOnly == true)   query = query.Where(a => !a.IsResolved);

        var total = await query.CountAsync();
        var alerts = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip(skip).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new
        {
            Total    = total,
            Page     = page,
            PageSize = pageSize,
            Items    = alerts.Select(ToDto)
        });
    }

    private static async Task<IResult> GetById(long id, AppDbContext db)
    {
        var alert = await db.Alerts
            .Include(a => a.Sensor).ThenInclude(s => s.Room)
            .FirstOrDefaultAsync(a => a.Id == id);

        return alert is null ? Results.NotFound() : Results.Ok(ToDto(alert));
    }

    // ── Alertni yopish ────────────────────────────────────────────
    private static async Task<IResult> Resolve(long id, AppDbContext db, ClaimsPrincipal user)
    {
        var alert = await db.Alerts.FindAsync(id);
        if (alert is null) return Results.NotFound();
        if (alert.IsResolved) return Results.BadRequest(new { error = "Alert allaqachon yopilgan" });

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        alert.IsResolved   = true;
        alert.ResolvedAt   = DateTime.UtcNow;
        alert.ResolvedById = userId != null ? int.Parse(userId) : null;

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(alert));
    }

    // ── Thresholds ────────────────────────────────────────────────
    private static async Task<IResult> GetThresholds(AppDbContext db)
    {
        var thresholds = await db.AlertThresholds
            .Include(t => t.Sensor)
            .OrderBy(t => t.SensorId)
            .ToListAsync();

        return Results.Ok(thresholds.Select(t => new
        {
            t.Id, t.SensorId, t.OrgTypeId, t.IsActive,
            t.TempMin, t.TempMax, t.HumidityMin, t.HumidityMax, t.OfflineAfterMinutes,
            SensorSerial = t.Sensor?.SerialNumber,
            IsGlobal     = t.SensorId == null
        }));
    }

    private static async Task<IResult> GetThresholdById(int id, AppDbContext db)
    {
        var t = await db.AlertThresholds.Include(t => t.Sensor).FirstOrDefaultAsync(t => t.Id == id);
        if (t is null) return Results.NotFound();
        return Results.Ok(new
        {
            t.Id, t.SensorId, t.OrgTypeId, t.IsActive,
            t.TempMin, t.TempMax, t.HumidityMin, t.HumidityMax, t.OfflineAfterMinutes,
            SensorSerial = t.Sensor?.SerialNumber,
            IsGlobal     = t.SensorId == null
        });
    }

    private static async Task<IResult> CreateThreshold(CreateThresholdRequest req, AppDbContext db)
    {
        // Bir sensorga faqat bitta threshold
        if (req.SensorId.HasValue &&
            await db.AlertThresholds.AnyAsync(t => t.SensorId == req.SensorId && t.IsActive))
            return Results.Conflict(new { error = "Bu sensor uchun threshold allaqachon mavjud" });

        var threshold = new AlertThreshold
        {
            SensorId           = req.SensorId,
            OrgTypeId          = req.OrgTypeId,
            TempMin            = req.TempMin    ?? 16,
            TempMax            = req.TempMax    ?? 30,
            HumidityMin        = req.HumidityMin ?? 30,
            HumidityMax        = req.HumidityMax ?? 80,
            OfflineAfterMinutes = req.OfflineAfterMinutes ?? 5,
            IsActive           = true
        };

        db.AlertThresholds.Add(threshold);
        await db.SaveChangesAsync();
        return Results.Created($"/api/alerts/thresholds/{threshold.Id}", new { threshold.Id });
    }

    private static async Task<IResult> UpdateThreshold(int id, UpdateThresholdRequest req, AppDbContext db)
    {
        var threshold = await db.AlertThresholds.FindAsync(id);
        if (threshold is null) return Results.NotFound();

        if (req.TempMin.HasValue)             threshold.TempMin            = req.TempMin.Value;
        if (req.TempMax.HasValue)             threshold.TempMax            = req.TempMax.Value;
        if (req.HumidityMin.HasValue)         threshold.HumidityMin        = req.HumidityMin.Value;
        if (req.HumidityMax.HasValue)         threshold.HumidityMax        = req.HumidityMax.Value;
        if (req.OfflineAfterMinutes.HasValue) threshold.OfflineAfterMinutes = req.OfflineAfterMinutes.Value;
        if (req.IsActive.HasValue)            threshold.IsActive           = req.IsActive.Value;

        await db.SaveChangesAsync();
        return Results.Ok(new
        {
            threshold.Id, threshold.SensorId, threshold.IsActive,
            threshold.TempMin, threshold.TempMax,
            threshold.HumidityMin, threshold.HumidityMax,
            threshold.OfflineAfterMinutes
        });
    }

    private static async Task<IResult> DeleteThreshold(int id, AppDbContext db)
    {
        var threshold = await db.AlertThresholds.FindAsync(id);
        if (threshold is null) return Results.NotFound();
        // Global threshold ni o'chirmaslik
        if (threshold.SensorId == null)
            return Results.BadRequest(new { error = "Global threshold o'chirib bo'lmaydi" });
        db.AlertThresholds.Remove(threshold);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // ── DTO helper ────────────────────────────────────────────────
    private static object ToDto(Alert a) => new
    {
        a.Id, a.SensorId, a.AlertType, a.Value, a.Threshold,
        a.Message, a.Severity, a.IsResolved, a.ResolvedById,
        a.ResolvedAt, a.CreatedAt,
        Sensor = a.Sensor == null ? null : new
        {
            a.Sensor.Id, a.Sensor.SerialNumber, SensorType = a.Sensor.SensorType.ToString(),
            RoomName     = a.Sensor.Room?.Name,
            BuildingName = a.Sensor.Room?.Building?.Name,
            OrgName      = a.Sensor.Room?.Building?.Organization?.Name
        }
    };
}

public record CreateThresholdRequest(
    int? SensorId, int? OrgTypeId,
    decimal? TempMin, decimal? TempMax,
    decimal? HumidityMin, decimal? HumidityMax,
    int? OfflineAfterMinutes);

public record UpdateThresholdRequest(
    decimal? TempMin, decimal? TempMax,
    decimal? HumidityMin, decimal? HumidityMax,
    int? OfflineAfterMinutes, bool? IsActive);
