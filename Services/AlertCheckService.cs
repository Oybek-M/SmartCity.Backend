using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Services;

/// <summary>
/// Background service: har N sekundda sensor ma'lumotlarini tekshirib,
/// alert yaratadi (TEMP_HIGH, TEMP_LOW, HUM_HIGH, HUM_LOW, SENSOR_OFFLINE).
/// </summary>
public class AlertCheckService(IServiceScopeFactory scopeFactory, IConfiguration config, ILogger<AlertCheckService> logger)
    : BackgroundService
{
    private readonly int _intervalSec      = int.Parse(config["AlertCheck:IntervalSeconds"]    ?? "60");
    private readonly int _offlineMinutes   = int.Parse(config["AlertCheck:OfflineAfterMinutes"] ?? "5");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("AlertCheckService ishga tushdi (interval: {s}s)", _intervalSec);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_intervalSec));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await CheckAllSensorsAsync(stoppingToken); }
            catch (Exception ex) { logger.LogError(ex, "AlertCheck xatosi"); }
        }
    }

    private async Task CheckAllSensorsAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var sensors = await db.Sensors
            .Where(s => s.IsActive)
            .Include(s => s.Threshold)
            .ToListAsync(ct);

        // Global default threshold
        var globalThreshold = await db.AlertThresholds
            .FirstOrDefaultAsync(t => t.SensorId == null && t.IsActive, ct)
            ?? new AlertThreshold();

        foreach (var sensor in sensors)
        {
            var threshold = sensor.Threshold ?? globalThreshold;
            await CheckSensorAsync(db, sensor, threshold, ct);
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task CheckSensorAsync(AppDbContext db, Sensor sensor,
        AlertThreshold threshold, CancellationToken ct)
    {
        // ── 1. OFFLINE tekshirish ──────────────────────────────────
        if (sensor.LastSeenAt == null ||
            DateTime.UtcNow - sensor.LastSeenAt > TimeSpan.FromMinutes(threshold.OfflineAfterMinutes))
        {
            await EnsureAlertAsync(db, sensor.Id, "SENSOR_OFFLINE", null,
                null, $"Sensor {sensor.SerialNumber} offline (oxirgi ko'rinish: {sensor.LastSeenAt:HH:mm})",
                "WARNING", ct);
            return;
        }

        // Offline alertni yopish (sensor qaytib kelgan)
        await ResolveAlertIfExistsAsync(db, sensor.Id, "SENSOR_OFFLINE", ct);

        // ── 2. So'nggi o'lchovni olish ─────────────────────────────
        var latest = await db.SensorReadings
            .Where(r => r.SensorId == sensor.Id)
            .OrderByDescending(r => r.RecordedAt)
            .FirstOrDefaultAsync(ct);

        if (latest == null) return;

        // ── 3. Harorat tekshirish ──────────────────────────────────
        if (latest.Temperature.HasValue)
        {
            var temp = latest.Temperature.Value;

            if (temp > threshold.TempMax)
                await EnsureAlertAsync(db, sensor.Id, "TEMP_HIGH", temp, threshold.TempMax,
                    $"Harorat {temp}°C — belgilangan maksimumdan ({threshold.TempMax}°C) yuqori", "WARNING", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "TEMP_HIGH", ct);

            if (temp < threshold.TempMin)
                await EnsureAlertAsync(db, sensor.Id, "TEMP_LOW", temp, threshold.TempMin,
                    $"Harorat {temp}°C — belgilangan minimumdan ({threshold.TempMin}°C) past", "WARNING", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "TEMP_LOW", ct);
        }

        // ── 4. Namlik tekshirish ───────────────────────────────────
        if (latest.Humidity.HasValue)
        {
            var hum = latest.Humidity.Value;

            if (hum > threshold.HumidityMax)
                await EnsureAlertAsync(db, sensor.Id, "HUM_HIGH", hum, threshold.HumidityMax,
                    $"Namlik {hum}% — maksimumdan ({threshold.HumidityMax}%) yuqori", "INFO", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "HUM_HIGH", ct);

            if (hum < threshold.HumidityMin)
                await EnsureAlertAsync(db, sensor.Id, "HUM_LOW", hum, threshold.HumidityMin,
                    $"Namlik {hum}% — minimumdan ({threshold.HumidityMin}%) past", "INFO", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "HUM_LOW", ct);
        }

        // ── 5. Tuproq namligi tekshirish ──────────────────────────
        if (latest.SoilMoisture.HasValue && threshold.SoilMoistureMin.HasValue && threshold.SoilMoistureMax.HasValue)
        {
            var soil = latest.SoilMoisture.Value;

            if (soil > threshold.SoilMoistureMax.Value)
                await EnsureAlertAsync(db, sensor.Id, "SOIL_HIGH", soil, threshold.SoilMoistureMax,
                    $"Tuproq namligi {soil}% — maksimumdan ({threshold.SoilMoistureMax}%) yuqori", "INFO", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "SOIL_HIGH", ct);

            if (soil < threshold.SoilMoistureMin.Value)
                await EnsureAlertAsync(db, sensor.Id, "SOIL_LOW", soil, threshold.SoilMoistureMin,
                    $"Tuproq namligi {soil}% — minimumdan ({threshold.SoilMoistureMin}%) past", "WARNING", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "SOIL_LOW", ct);
        }

        // ── 6. Suv harorati tekshirish ────────────────────────────
        if (latest.WaterTemperature.HasValue && threshold.WaterTempMin.HasValue && threshold.WaterTempMax.HasValue)
        {
            var wt = latest.WaterTemperature.Value;

            if (wt > threshold.WaterTempMax.Value)
                await EnsureAlertAsync(db, sensor.Id, "WATER_TEMP_HIGH", wt, threshold.WaterTempMax,
                    $"Suv harorati {wt}°C — maksimumdan ({threshold.WaterTempMax}°C) yuqori", "WARNING", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "WATER_TEMP_HIGH", ct);

            if (wt < threshold.WaterTempMin.Value)
                await EnsureAlertAsync(db, sensor.Id, "WATER_TEMP_LOW", wt, threshold.WaterTempMin,
                    $"Suv harorati {wt}°C — minimumdan ({threshold.WaterTempMin}°C) past", "WARNING", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "WATER_TEMP_LOW", ct);
        }

        // ── 7. Gaz miqdori tekshirish ─────────────────────────────
        if (latest.GasLevel.HasValue && threshold.GasLevelMax.HasValue)
        {
            var gas = latest.GasLevel.Value;

            if (gas > threshold.GasLevelMax.Value)
                await EnsureAlertAsync(db, sensor.Id, "GAS_HIGH", gas, threshold.GasLevelMax,
                    $"Gaz miqdori {gas} ppm — maksimumdan ({threshold.GasLevelMax} ppm) yuqori", "CRITICAL", ct);
            else
                await ResolveAlertIfExistsAsync(db, sensor.Id, "GAS_HIGH", ct);
        }
    }

    // Faqat aktiv alert yo'q bo'lsagina yangi yaratadi
    private static async Task EnsureAlertAsync(AppDbContext db, int sensorId,
        string alertType, decimal? value, decimal? threshold, string message,
        string severity, CancellationToken ct)
    {
        bool exists = await db.Alerts.AnyAsync(
            a => a.SensorId == sensorId && a.AlertType == alertType && !a.IsResolved, ct);

        if (!exists)
        {
            db.Alerts.Add(new Alert
            {
                SensorId  = sensorId,
                AlertType = alertType,
                Value     = value,
                Threshold = threshold,
                Message   = message,
                Severity  = severity,
                CreatedAt = DateTime.UtcNow
            });
        }
    }

    // Sensor normal holatga qaytganda aktiv alertni yopadi
    private static async Task ResolveAlertIfExistsAsync(AppDbContext db,
        int sensorId, string alertType, CancellationToken ct)
    {
        var active = await db.Alerts
            .Where(a => a.SensorId == sensorId && a.AlertType == alertType && !a.IsResolved)
            .ToListAsync(ct);

        foreach (var a in active)
        {
            a.IsResolved = true;
            a.ResolvedAt = DateTime.UtcNow;
        }
    }
}
