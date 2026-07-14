using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using SmartCity.Api.Services;
using System.Security.Claims;

namespace SmartCity.Api.Features.Sensors;

public static class SensorEndpoints
{
    public static RouteGroupBuilder MapSensorEndpoints(this RouteGroupBuilder group)
    {
        // ESP32 endpoints (no JWT)
        group.MapPost("/data",              ReceiveData).AllowAnonymous();
        group.MapGet("/device-token",       GetDeviceToken).AllowAnonymous();

        // Archive & restore
        group.MapGet("/archive",            GetArchive).RequireAuthorization("AdminUp");

        // CRUD (JWT required)
        group.MapGet("/",                   GetAll).RequireAuthorization("AllAuthenticated");
        group.MapGet("/{id:int}",           GetById).RequireAuthorization("AllAuthenticated");
        group.MapGet("/{id:int}/latest",    GetLatest).RequireAuthorization("AllAuthenticated");
        group.MapGet("/{id:int}/readings",  GetReadings).RequireAuthorization("AllAuthenticated");
        group.MapPost("/",                  Create).RequireAuthorization("OperatorUp");
        group.MapPut("/{id:int}",           Update).RequireAuthorization("OperatorUp");
        group.MapDelete("/{id:int}",        Delete).RequireAuthorization("AdminUp");
        group.MapPost("/{id:int}/restore",  Restore).RequireAuthorization("AdminUp");
        group.MapPatch("/{id:int}/toggle-active", ToggleActive).RequireAuthorization("AdminUp");
        group.MapPost("/{id:int}/token",    RegenerateToken).RequireAuthorization("AdminUp");

        return group;
    }

    // ── ESP32: Ma'lumot yuborish ──────────────────────────────────
    private static async Task<IResult> ReceiveData(
        SensorDataRequest req, AppDbContext db, CacheService cache, ILogger<Program> logger)
    {
        if (string.IsNullOrWhiteSpace(req.Token))
            return Results.BadRequest(new { error = "Token majburiy" });

        var sensor = await db.Sensors
            .FirstOrDefaultAsync(s => s.Token == req.Token && s.IsActive);

        if (sensor is null)
        {
            logger.LogWarning("Noto'g'ri sensor tokeni: {token}", req.Token[..Math.Min(8, req.Token.Length)]);
            return Results.Unauthorized();
        }

        // Sensor turiga qarab validatsiya va o'qish
        var reading = new SensorReading
        {
            SensorId   = sensor.Id,
            RecordedAt = DateTime.UtcNow
        };

        switch (sensor.SensorType)
        {
            case SensorType.DHT22:
                if (req.Temperature is < -40 or > 80)
                    return Results.BadRequest(new { error = "Harorat diapazoni noto'g'ri (-40...80°C)" });
                if (req.Humidity is < 0 or > 100)
                    return Results.BadRequest(new { error = "Namlik diapazoni noto'g'ri (0...100%)" });
                reading.Temperature = (decimal?)req.Temperature;
                reading.Humidity    = (decimal?)req.Humidity;
                break;

            case SensorType.SoilMoisture:
                if (req.SoilMoisture is < 0 or > 100)
                    return Results.BadRequest(new { error = "Tuproq namligi diapazoni noto'g'ri (0...100%)" });
                reading.SoilMoisture = (decimal?)req.SoilMoisture;
                break;

            case SensorType.WaterTemp:
                if (req.WaterTemperature is < -10 or > 100)
                    return Results.BadRequest(new { error = "Suv harorati diapazoni noto'g'ri (-10...100°C)" });
                reading.WaterTemperature = (decimal?)req.WaterTemperature;
                break;

            case SensorType.Gas:
                if (req.GasLevel is < 0 or > 10000)
                    return Results.BadRequest(new { error = "Gaz miqdori diapazoni noto'g'ri (0...10000 ppm)" });
                reading.GasLevel = (decimal?)req.GasLevel;
                break;

            default:
                // Noma'lum tur — DHT22 kabi qabul qilamiz (backward compat)
                reading.Temperature = (decimal?)req.Temperature;
                reading.Humidity    = (decimal?)req.Humidity;
                break;
        }

        db.SensorReadings.Add(reading);
        sensor.LastSeenAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        // Redis ga so'nggi qiymatni yozish (TTL: 2 daqiqa)
        await cache.SetSensorLatestAsync(sensor.Id, new SensorLatestDto(
            SensorId:         sensor.Id,
            SensorType:       sensor.SensorType.ToString(),
            Temperature:      (double?)reading.Temperature,
            Humidity:         (double?)reading.Humidity,
            SoilMoisture:     (double?)reading.SoilMoisture,
            WaterTemperature: (double?)reading.WaterTemperature,
            GasLevel:         (double?)reading.GasLevel,
            RecordedAt:       reading.RecordedAt
        ));

        return Results.Ok(new { status = "ok", message = "Ma'lumot qabul qilindi", timestamp = reading.RecordedAt });
    }

    // ── ESP32: Dynamic token fetch using NvsSecret ────────────────
    private static async Task<IResult> GetDeviceToken(
        string serial, string secret, AppDbContext db, IConfiguration config, ILogger<Program> logger)
    {
        if (string.IsNullOrWhiteSpace(serial) || string.IsNullOrWhiteSpace(secret))
            return Results.BadRequest(new { error = "serial va secret majburiy" });

        // Mavjud sensor — serial + secret mos kelsa token + sensorType qaytarish
        var existing = await db.Sensors
            .Where(s => s.SerialNumber == serial && s.NvsSecret == secret && s.IsActive)
            .Select(s => new { s.Token, s.SensorType })
            .FirstOrDefaultAsync();

        if (existing is not null)
            return Results.Ok(new { token = existing.Token, sensorType = (int)existing.SensorType });

        // Yangi qurilma — registration secret to'g'ri bo'lsa avtomatik ro'yxatdan o'tkazish
        var regSecret = config["DeviceRegistration:Secret"];
        if (string.IsNullOrEmpty(regSecret) || secret != regSecret)
        {
            logger.LogWarning("Device-token: serial={serial} topilmadi yoki secret noto'g'ri", serial);
            return Results.Unauthorized();
        }

        var newSensor = new Sensor
        {
            SerialNumber = serial,
            Token        = TokenService.GenerateSensorToken(),
            NvsSecret    = secret,
            SensorType   = SensorType.DHT22,
            IsActive     = true,
        };
        db.Sensors.Add(newSensor);
        await db.SaveChangesAsync();

        logger.LogInformation("Yangi qurilma avtomatik ro'yxatdan o'tdi: serial={serial}", serial);
        return Results.Ok(new { token = newSensor.Token, sensorType = (int)SensorType.DHT22, autoRegistered = true });
    }

    // ── Archive ───────────────────────────────────────────────────
    private static async Task<IResult> GetArchive(AppDbContext db, ClaimsPrincipal user, int page = 1, int pageSize = 20)
    {
        if (!user.IsGlobalAdmin())
            return Results.Forbid();

        var query = db.Sensors.IgnoreQueryFilters()
            .Include(s => s.Room).ThenInclude(r => r.Building).ThenInclude(b => b.Organization)
            .Where(s => s.IsDeleted)
            .AsQueryable();

        var total   = await query.CountAsync();
        var sensors = await query.OrderByDescending(s => s.DeletedDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return Results.Ok(new PagedResult<object>(
            sensors.Select(s => (object)ToDto(s)),
            total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    // ── Barcha sensorlar ─────────────────────────────────────────
    private static async Task<IResult> GetAll(
        AppDbContext db, CacheService cache, ClaimsPrincipal user,
        int? roomId, int? buildingId, int? orgId, bool? activeOnly,
        string? sensorType,
        int page = 1, int pageSize = 20)
    {
        var query = db.Sensors
            .Include(s => s.Room)
                .ThenInclude(r => r.Building)
                    .ThenInclude(b => b.Organization)
                        .ThenInclude(o => o.Type)
            .AsQueryable();

        if (!user.IsGlobalAdmin())
        {
            var userOrgId = user.GetOrgId();
            if (userOrgId.HasValue) query = query.Where(s => s.Room.Building.OrgId == userOrgId.Value);
            else return Results.Ok(new PagedResult<object>([], 0, page, pageSize, 0));
        }
        else if (orgId.HasValue)
        {
            query = query.Where(s => s.Room.Building.OrgId == orgId.Value);
        }

        if (roomId.HasValue)     query = query.Where(s => s.RoomId == roomId);
        if (buildingId.HasValue) query = query.Where(s => s.Room.BuildingId == buildingId);
        if (activeOnly == true)  query = query.Where(s => s.IsActive);

        // Sensor turi bo'yicha filtr (DHT22 | SoilMoisture | WaterTemp | Gas)
        if (!string.IsNullOrWhiteSpace(sensorType) &&
            Enum.TryParse<SensorType>(sensorType, ignoreCase: true, out var parsedType))
            query = query.Where(s => s.SensorType == parsedType);

        var total   = await query.CountAsync();
        var sensors = await query.OrderBy(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        // Redis dan har bir sensor uchun so'nggi qiymatni olish (DB fallback bilan)
        var result    = new List<SensorDto>(sensors.Count);
        var sensorIds = sensors.Select(s => s.Id).ToList();

        var dbLatest = await db.SensorReadings
            .Where(r => sensorIds.Contains(r.SensorId))
            .GroupBy(r => r.SensorId)
            .Select(g => g.OrderByDescending(r => r.RecordedAt).First())
            .ToListAsync();
        var dbLatestMap = dbLatest.ToDictionary(r => r.SensorId);

        foreach (var s in sensors)
        {
            var cached = await cache.GetSensorLatestAsync<SensorLatestDto>(s.Id);
            if (cached is null && dbLatestMap.TryGetValue(s.Id, out var dbR))
                cached = new SensorLatestDto(
                    SensorId:         s.Id,
                    SensorType:       s.SensorType.ToString(),
                    Temperature:      (double?)dbR.Temperature,
                    Humidity:         (double?)dbR.Humidity,
                    SoilMoisture:     (double?)dbR.SoilMoisture,
                    WaterTemperature: (double?)dbR.WaterTemperature,
                    GasLevel:         (double?)dbR.GasLevel,
                    RecordedAt:       dbR.RecordedAt);
            result.Add(ToDto(s, cached));
        }

        return Results.Ok(new PagedResult<SensorDto>(
            result, total, page, pageSize,
            (int)Math.Ceiling(total / (double)pageSize)));
    }

    // ── Bitta sensor tafsiloti ────────────────────────────────────
    private static async Task<IResult> GetById(int id, AppDbContext db)
    {
        var s = await db.Sensors
            .Include(x => x.Room).ThenInclude(r => r.Building).ThenInclude(b => b.Organization)
            .Include(x => x.Threshold)
            .FirstOrDefaultAsync(x => x.Id == id);

        return s is null ? Results.NotFound() : Results.Ok(ToDetailDto(s));
    }

    // ── So'nggi qiymat ────────────────────────────────────────────
    private static async Task<IResult> GetLatest(int id, AppDbContext db, CacheService cache)
    {
        var cached = await cache.GetSensorLatestAsync<SensorLatestDto>(id);
        if (cached is not null) return Results.Ok(cached);

        var sensor = await db.Sensors.FindAsync(id);

        var reading = await db.SensorReadings
            .Where(r => r.SensorId == id)
            .OrderByDescending(r => r.RecordedAt)
            .FirstOrDefaultAsync();

        if (reading is null) return Results.Ok(new { sensorId = id, message = "Hali ma'lumot yo'q" });

        return Results.Ok(new SensorLatestDto(
            SensorId:         id,
            SensorType:       sensor?.SensorType.ToString() ?? "DHT22",
            Temperature:      (double?)reading.Temperature,
            Humidity:         (double?)reading.Humidity,
            SoilMoisture:     (double?)reading.SoilMoisture,
            WaterTemperature: (double?)reading.WaterTemperature,
            GasLevel:         (double?)reading.GasLevel,
            RecordedAt:       reading.RecordedAt));
    }

    // ── Tarix ─────────────────────────────────────────────────────
    private static async Task<IResult> GetReadings(
        int id, AppDbContext db,
        DateTime? from, DateTime? to, int limit = 100)
    {
        limit = Math.Min(limit, 1000);
        var fromUtc = from?.ToUniversalTime() ?? DateTime.UtcNow.AddHours(-24);
        var toUtc   = to?.ToUniversalTime()   ?? DateTime.UtcNow;

        var readings = await db.SensorReadings
            .Where(r => r.SensorId == id && r.RecordedAt >= fromUtc && r.RecordedAt <= toUtc)
            .OrderByDescending(r => r.RecordedAt)
            .Take(limit)
            .Select(r => new ReadingDto(
                r.Id, r.Temperature, r.Humidity,
                r.SoilMoisture, r.WaterTemperature, r.GasLevel,
                r.RecordedAt))
            .ToListAsync();

        return Results.Ok(readings.OrderBy(r => r.RecordedAt));
    }

    // ── Yangi sensor yaratish ─────────────────────────────────────
    private static async Task<IResult> Create(CreateSensorRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        var room = await db.Rooms.FindAsync(req.RoomId);
        if (room is null) return Results.BadRequest(new { error = "Xona topilmadi" });

        if (await db.Sensors.AnyAsync(s => s.SerialNumber == req.SerialNumber))
            return Results.Conflict(new { error = "Bu serial raqam allaqachon mavjud" });

        var sensorType = ParseSensorType(req.SensorType);

        var sensor = new Sensor
        {
            RoomId       = req.RoomId,
            SerialNumber = req.SerialNumber,
            SensorType   = sensorType,
            Token        = TokenService.GenerateSensorToken(),
            NvsSecret    = req.NvsSecret,
            LocationDesc = req.LocationDesc,
            FirmwareVer  = req.FirmwareVer,
            InstalledAt  = DateTime.UtcNow,
            CreatorId    = user.GetUserId() > 0 ? user.GetUserId() : null,
            CreatedDate  = DateTime.UtcNow
        };

        db.Sensors.Add(sensor);
        await db.SaveChangesAsync();

        return Results.Created($"/api/sensors/{sensor.Id}", ToDetailDto(sensor));
    }

    // ── Sensor yangilash ─────────────────────────────────────────
    private static async Task<IResult> Update(int id, UpdateSensorRequest req, AppDbContext db, ClaimsPrincipal user)
    {
        var sensor = await db.Sensors.FindAsync(id);
        if (sensor is null) return Results.NotFound();

        if (req.RoomId.HasValue)      sensor.RoomId       = req.RoomId.Value;
        if (req.LocationDesc != null) sensor.LocationDesc = req.LocationDesc;
        if (req.FirmwareVer  != null) sensor.FirmwareVer  = req.FirmwareVer;
        if (req.NvsSecret    != null) sensor.NvsSecret    = req.NvsSecret;
        if (req.SensorType   != null) sensor.SensorType   = ParseSensorType(req.SensorType);

        sensor.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        sensor.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDetailDto(sensor));
    }

    // ── Sensor o'chirish (soft delete) ───────────────────────────
    private static async Task<IResult> Delete(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var sensor = await db.Sensors.FindAsync(id);
        if (sensor is null) return Results.NotFound();

        sensor.IsDeleted   = true;
        sensor.DeletorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        sensor.DeletedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // ── Restore ───────────────────────────────────────────────────
    private static async Task<IResult> Restore(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var sensor = await db.Sensors.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id && s.IsDeleted);
        if (sensor is null) return Results.NotFound();

        sensor.IsDeleted   = false;
        sensor.DeletorId   = null;
        sensor.DeletedDate = null;
        sensor.EditorId    = user.GetUserId() > 0 ? user.GetUserId() : null;
        sensor.EditedDate  = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(ToDetailDto(sensor));
    }

    // ── Toggle active ─────────────────────────────────────────────
    private static async Task<IResult> ToggleActive(int id, AppDbContext db, ClaimsPrincipal user)
    {
        var sensor = await db.Sensors.FindAsync(id);
        if (sensor is null) return Results.NotFound();

        sensor.IsActive   = !sensor.IsActive;
        sensor.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
        sensor.EditedDate = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Results.Ok(new { sensor.Id, sensor.IsActive });
    }

    // ── Token qayta generatsiya ───────────────────────────────────
    private static async Task<IResult> RegenerateToken(int id, AppDbContext db, CacheService cache)
    {
        var sensor = await db.Sensors.FindAsync(id);
        if (sensor is null) return Results.NotFound();

        sensor.Token = TokenService.GenerateSensorToken();
        await db.SaveChangesAsync();
        await cache.RemoveSensorLatestAsync(id);

        return Results.Ok(new { sensorId = id, newToken = sensor.Token });
    }

    // ── Yordamchi: SensorType parse ───────────────────────────────
    private static SensorType ParseSensorType(string? value) =>
        Enum.TryParse<SensorType>(value, ignoreCase: true, out var t) ? t : SensorType.DHT22;

    // ── DTO mapper helpers ────────────────────────────────────────
    private static SensorDto ToDto(Sensor s, SensorLatestDto? latest = null) => new(
        Id:               s.Id,
        RoomId:           s.RoomId,
        RoomName:         s.Room?.Name,
        BuildingName:     s.Room?.Building?.Name,
        OrgName:          s.Room?.Building?.Organization?.Name,
        SerialNumber:     s.SerialNumber,
        SensorType:       s.SensorType.ToString(),
        Token:            s.Token,
        LocationDesc:     s.LocationDesc,
        IsActive:         s.IsActive,
        IsDeleted:        s.IsDeleted,
        InstalledAt:      s.InstalledAt,
        LastSeenAt:       s.LastSeenAt,
        IsOnline:         s.IsActive && s.LastSeenAt.HasValue && DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5),
        LatestTemp:       latest?.Temperature,
        LatestHumidity:   latest?.Humidity,
        LatestSoilMoisture:     latest?.SoilMoisture,
        LatestWaterTemperature: latest?.WaterTemperature,
        LatestGasLevel:         latest?.GasLevel,
        LatestReadingAt:  latest?.RecordedAt
    );

    private static object ToDetailDto(Sensor s) => new
    {
        s.Id, s.RoomId, s.SerialNumber,
        SensorType   = s.SensorType.ToString(),
        SensorTypeId = (int)s.SensorType,
        s.Token, s.LocationDesc, s.IsActive, s.IsDeleted,
        s.InstalledAt, s.LastSeenAt, s.FirmwareVer, s.CreatedDate,
        IsOnline = s.IsActive && s.LastSeenAt.HasValue && DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5),
        Room = s.Room == null ? null : new { s.Room.Id, s.Room.Name, s.Room.Floor },
        Threshold = s.Threshold == null ? null : new
        {
            s.Threshold.TempMin, s.Threshold.TempMax,
            s.Threshold.HumidityMin, s.Threshold.HumidityMax,
            s.Threshold.SoilMoistureMin, s.Threshold.SoilMoistureMax,
            s.Threshold.WaterTempMin, s.Threshold.WaterTempMax,
            s.Threshold.GasLevelMax
        }
    };
}

// ── DTOs ──────────────────────────────────────────────────────
public record SensorDataRequest(
    string Token,
    double? Temperature,
    double? Humidity,
    double? SoilMoisture,
    double? WaterTemperature,
    double? GasLevel);

public record SensorLatestDto(
    int SensorId,
    string SensorType,
    double? Temperature,
    double? Humidity,
    double? SoilMoisture,
    double? WaterTemperature,
    double? GasLevel,
    DateTime RecordedAt);

public record ReadingDto(
    long Id,
    decimal? Temperature,
    decimal? Humidity,
    decimal? SoilMoisture,
    decimal? WaterTemperature,
    decimal? GasLevel,
    DateTime RecordedAt);

public record SensorDto(
    int Id, int? RoomId,
    string? RoomName, string? BuildingName, string? OrgName,
    string SerialNumber, string SensorType, string Token,
    string? LocationDesc, bool IsActive, bool IsDeleted,
    DateTime InstalledAt, DateTime? LastSeenAt, bool IsOnline,
    double? LatestTemp, double? LatestHumidity,
    double? LatestSoilMoisture, double? LatestWaterTemperature, double? LatestGasLevel,
    DateTime? LatestReadingAt);

public record CreateSensorRequest(
    int RoomId, string SerialNumber,
    string? SensorType, string? LocationDesc, string? FirmwareVer, string? NvsSecret);

public record UpdateSensorRequest(
    int? RoomId, string? SensorType, string? LocationDesc, string? FirmwareVer, string? NvsSecret);
