using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Services;

namespace SmartCity.Api.Features.Dashboard;

public static class DashboardEndpoints
{
    public static RouteGroupBuilder MapDashboardEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/stats",      GetStats).RequireAuthorization("AllAuthenticated");
        group.MapGet("/chart-data", GetChartData).RequireAuthorization("AllAuthenticated");
        group.MapGet("/overview",   GetOverview).RequireAuthorization("AllAuthenticated");
        group.MapGet("/map-markers", GetMapMarkers).RequireAuthorization("AllAuthenticated");
        return group;
    }

    // ── Umumiy statistika ─────────────────────────────────────────
    private static async Task<IResult> GetStats(AppDbContext db, CacheService cache)
    {
        // Tashkilotlar
        var totalOrgs  = await db.Organizations.CountAsync(o => o.IsActive);

        // Binolar
        var totalBuildings = await db.Buildings.CountAsync(b => b.IsActive);

        // Xonalar
        var totalRooms = await db.Rooms.CountAsync(r => r.IsActive);

        // Sensorlar
        var sensors = await db.Sensors
            .Where(s => s.IsActive)
            .Select(s => new { s.Id, s.LastSeenAt, s.IsActive })
            .ToListAsync();

        var totalSensors  = sensors.Count;
        var onlineThreshold = TimeSpan.FromMinutes(5);
        var onlineSensors = sensors.Count(s =>
            s.LastSeenAt.HasValue && DateTime.UtcNow - s.LastSeenAt < onlineThreshold);

        // Alertlar (aktiv)
        var activeAlerts = await db.Alerts.CountAsync(a => !a.IsResolved);
        var criticalAlerts = await db.Alerts
            .CountAsync(a => !a.IsResolved && a.Severity == "CRITICAL");

        // So'nggi 24 soatdagi o'rtacha temperatura va namlik
        var since = DateTime.UtcNow.AddHours(-24);
        var avgStats = await db.SensorReadings
            .Where(r => r.RecordedAt >= since)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                AvgTemp     = g.Average(r => r.Temperature),
                AvgHumidity = g.Average(r => r.Humidity),
                ReadingsCount = g.Count()
            })
            .FirstOrDefaultAsync();

        return Results.Ok(new
        {
            Organizations = new { Total = totalOrgs },
            Buildings     = new { Total = totalBuildings },
            Rooms         = new { Total = totalRooms },
            Sensors       = new
            {
                Total   = totalSensors,
                Online  = onlineSensors,
                Offline = totalSensors - onlineSensors,
                OnlinePercent = totalSensors > 0
                    ? Math.Round((double)onlineSensors / totalSensors * 100, 1)
                    : 0
            },
            Alerts = new
            {
                Active   = activeAlerts,
                Critical = criticalAlerts
            },
            Last24h = new
            {
                AvgTemperature = avgStats?.AvgTemp != null
                    ? Math.Round((double)avgStats.AvgTemp, 1) : (double?)null,
                AvgHumidity = avgStats?.AvgHumidity != null
                    ? Math.Round((double)avgStats.AvgHumidity, 1) : (double?)null,
                ReadingsCount = avgStats?.ReadingsCount ?? 0
            },
            GeneratedAt = DateTime.UtcNow
        });
    }

    // ── 24 soatlik soatma-soat grafik ma'lumotlari ───────────────
    private static async Task<IResult> GetChartData(AppDbContext db)
    {
        var since = DateTime.UtcNow.AddHours(-24);
        var readings = await db.SensorReadings
            .Where(r => r.RecordedAt >= since)
            .Select(r => new { r.RecordedAt, r.Temperature, r.Humidity })
            .ToListAsync();

        var hourly = readings
            .GroupBy(r => new DateTime(r.RecordedAt.Year, r.RecordedAt.Month,
                                       r.RecordedAt.Day,  r.RecordedAt.Hour, 0, 0, DateTimeKind.Utc))
            .Select(g => new
            {
                Hour        = g.Key.ToString("HH:mm"),
                AvgTemp     = Math.Round(g.Average(r => (double)r.Temperature), 1),
                AvgHumidity = Math.Round(g.Average(r => (double)r.Humidity), 1),
                Count       = g.Count()
            })
            .OrderBy(x => x.Hour)
            .ToList();

        return Results.Ok(hourly);
    }

    // ── Tashkilotlar bo'yicha umumiy holat ────────────────────────
    private static async Task<IResult> GetOverview(AppDbContext db, int? typeId)
    {
        var orgsQuery = db.Organizations
            .Include(o => o.Type)
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .Where(o => o.IsActive)
            .AsQueryable();

        if (typeId.HasValue) orgsQuery = orgsQuery.Where(o => o.TypeId == typeId);

        var orgs = await orgsQuery.OrderBy(o => o.TypeId).ThenBy(o => o.Name).ToListAsync();

        var onlineThreshold = TimeSpan.FromMinutes(5);

        var result = orgs.Select(o =>
        {
            var allSensors = o.Buildings
                .SelectMany(b => b.Rooms)
                .SelectMany(r => r.Sensors)
                .ToList();

            var online  = allSensors.Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                          DateTime.UtcNow - s.LastSeenAt < onlineThreshold);
            var offline = allSensors.Count(s => s.IsActive) - online;

            // Tashkilotdagi aktiv alertlar
            var sensorIds = allSensors.Select(s => s.Id).ToHashSet();

            return new
            {
                o.Id, o.Name, o.FullName, o.Address,
                o.Latitude, o.Longitude, o.IsActive,
                Type = new { o.Type?.Id, o.Type?.Name, o.Type?.Icon, o.Type?.Color },
                BuildingsCount = o.Buildings.Count,
                TotalSensors   = allSensors.Count(s => s.IsActive),
                OnlineSensors  = online,
                OfflineSensors = offline,
                Status = offline == 0 ? "ok" : online == 0 ? "critical" : "warning"
            };
        });

        return Results.Ok(result);
    }

    // ── Xarita uchun markerlar ────────────────────────────────────
    private static async Task<IResult> GetMapMarkers(AppDbContext db, int? typeId)
    {
        var query = db.Organizations
            .Include(o => o.Type)
            .Include(o => o.Buildings)
                .ThenInclude(b => b.Rooms)
                    .ThenInclude(r => r.Sensors)
            .Where(o => o.IsActive && o.Latitude != null && o.Longitude != null)
            .AsQueryable();

        if (typeId.HasValue) query = query.Where(o => o.TypeId == typeId);

        var orgs = await query.ToListAsync();
        var onlineThreshold = TimeSpan.FromMinutes(5);

        var markers = orgs.Select(o =>
        {
            var allSensors = o.Buildings
                .SelectMany(b => b.Rooms)
                .SelectMany(r => r.Sensors)
                .Where(s => s.IsActive)
                .ToList();

            var online = allSensors.Count(s =>
                s.LastSeenAt.HasValue && DateTime.UtcNow - s.LastSeenAt < onlineThreshold);

            var status = allSensors.Count == 0 ? "no-sensors"
                       : online == allSensors.Count ? "ok"
                       : online == 0 ? "critical"
                       : "warning";

            return new
            {
                o.Id, o.Name, o.Latitude, o.Longitude,
                Type           = new { o.Type?.Name, o.Type?.Icon, o.Type?.Color },
                TotalSensors   = allSensors.Count,
                OnlineSensors  = online,
                Status         = status
            };
        });

        return Results.Ok(markers);
    }
}
