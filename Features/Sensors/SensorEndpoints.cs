using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using SmartCity.Api.Services;

namespace SmartCity.Api.Features.Sensors;

public static class SensorEndpoints
{
    public static RouteGroupBuilder MapSensorEndpoints(this RouteGroupBuilder group)
    {
        // ESP32 endpoint (token auth, no JWT)
        group.MapPost("/data",              ReceiveData).AllowAnonymous();

        // CRUD (JWT required)
        group.MapGet("/",                   GetAll).RequireAuthorization();
        group.MapGet("/{id:int}",           GetById).RequireAuthorization();
        group.MapGet("/{id:int}/latest",    GetLatest).RequireAuthorization();
        group.MapGet("/{id:int}/readings",  GetReadings).RequireAuthorization();
        group.MapPost("/",                  Create).RequireAuthorization("AdminOrOperator");
        group.MapPut("/{id:int}",           Update).RequireAuthorization("AdminOrOperator");
        group.MapDelete("/{id:int}",        Delete).RequireAuthorization("AdminOnly");
        group.MapPost("/{id:int}/token",    RegenerateToken).RequireAuthorization("AdminOnly");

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

        // Qiymat validatsiyasi (DHT22 diapazoni)
        if (req.Temperature is < -40 or > 80)
            return Results.BadRequest(new { error = "Harorat diapazoni noto'g'ri (-40...80°C)" });
        if (req.Humidity is < 0 or > 100)
            return Results.BadRequest(new { error = "Namlik diapazoni noto'g'ri (0...100%)" });

        var reading = new SensorReading
        {
            SensorId    = sensor.Id,
            Temperature = (decimal?)req.Temperature,
            Humidity    = (decimal?)req.Humidity,
            RecordedAt  = DateTime.UtcNow
        };

        db.SensorReadings.Add(reading);
        sensor.LastSeenAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        // Redis ga so'nggi qiymatni yozish (TTL: 2 daqiqa)
        await cache.SetSensorLatestAsync(sensor.Id, new SensorLatestDto(
            SensorId:    sensor.Id,
            Temperature: req.Temperature,
            Humidity:    req.Humidity,
            RecordedAt:  reading.RecordedAt
        ));

        return Results.Ok(new { status = "ok", message = "Ma'lumot qabul qilindi", timestamp = reading.RecordedAt });
    }

    // ── Barcha sensorlar (filtr: roomId, buildingId, orgId) ──────
    private static async Task<IResult> GetAll(
        AppDbContext db, int? roomId, int? buildingId, int? orgId, bool? activeOnly)
    {
        var query = db.Sensors
            .Include(s => s.Room)
                .ThenInclude(r => r.Building)
                    .ThenInclude(b => b.Organization)
                        .ThenInclude(o => o.Type)
            .AsQueryable();

        if (roomId.HasValue)     query = query.Where(s => s.RoomId == roomId);
        if (buildingId.HasValue) query = query.Where(s => s.Room.BuildingId == buildingId);
        if (orgId.HasValue)      query = query.Where(s => s.Room.Building.OrgId == orgId);
        if (activeOnly == true)  query = query.Where(s => s.IsActive);

        var sensors = await query.OrderBy(s => s.Id).ToListAsync();
        return Results.Ok(sensors.Select(ToDto));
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

    // ── So'nggi qiymat (Redis dan, yo'q bo'lsa DB dan) ───────────
    private static async Task<IResult> GetLatest(int id, AppDbContext db, CacheService cache)
    {
        // Avval Redis dan tekshiramiz (tezkor)
        var cached = await cache.GetSensorLatestAsync<SensorLatestDto>(id);
        if (cached is not null) return Results.Ok(cached);

        // Redis da yo'q — DB dan o'qiymiz
        var reading = await db.SensorReadings
            .Where(r => r.SensorId == id)
            .OrderByDescending(r => r.RecordedAt)
            .FirstOrDefaultAsync();

        if (reading is null) return Results.Ok(new { sensorId = id, message = "Hali ma'lumot yo'q" });

        return Results.Ok(new SensorLatestDto(id,
            (double?)reading.Temperature, (double?)reading.Humidity, reading.RecordedAt));
    }

    // ── Tarix (from, to, limit) ───────────────────────────────────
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
            .Select(r => new ReadingDto(r.Id, r.Temperature, r.Humidity, r.RecordedAt))
            .ToListAsync();

        return Results.Ok(readings.OrderBy(r => r.RecordedAt));
    }

    // ── Yangi sensor yaratish ─────────────────────────────────────
    private static async Task<IResult> Create(CreateSensorRequest req, AppDbContext db)
    {
        var room = await db.Rooms.FindAsync(req.RoomId);
        if (room is null) return Results.BadRequest(new { error = "Xona topilmadi" });

        // Serial number unikal tekshirish
        if (await db.Sensors.AnyAsync(s => s.SerialNumber == req.SerialNumber))
            return Results.Conflict(new { error = "Bu serial raqam allaqachon mavjud" });

        var sensor = new Sensor
        {
            RoomId       = req.RoomId,
            SerialNumber = req.SerialNumber,
            Model        = req.Model ?? "DHT22",
            Token        = TokenService.GenerateSensorToken(),
            LocationDesc = req.LocationDesc,
            FirmwareVer  = req.FirmwareVer,
            IsActive     = true,
            InstalledAt  = DateTime.UtcNow
        };

        db.Sensors.Add(sensor);
        await db.SaveChangesAsync();

        return Results.Created($"/api/sensors/{sensor.Id}", ToDetailDto(sensor));
    }

    // ── Sensor yangilash ─────────────────────────────────────────
    private static async Task<IResult> Update(int id, UpdateSensorRequest req, AppDbContext db)
    {
        var sensor = await db.Sensors.FindAsync(id);
        if (sensor is null) return Results.NotFound();

        if (req.RoomId.HasValue)       sensor.RoomId       = req.RoomId.Value;
        if (req.LocationDesc != null)  sensor.LocationDesc = req.LocationDesc;
        if (req.IsActive.HasValue)     sensor.IsActive     = req.IsActive.Value;
        if (req.FirmwareVer != null)   sensor.FirmwareVer  = req.FirmwareVer;

        await db.SaveChangesAsync();
        return Results.Ok(ToDetailDto(sensor));
    }

    // ── Sensor o'chirish (soft delete) ───────────────────────────
    private static async Task<IResult> Delete(int id, AppDbContext db)
    {
        var sensor = await db.Sensors.FindAsync(id);
        if (sensor is null) return Results.NotFound();

        sensor.IsActive = false;
        await db.SaveChangesAsync();
        return Results.NoContent();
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

    // ── DTO mapper helpers ────────────────────────────────────────
    private static SensorDto ToDto(Sensor s) => new(
        s.Id, s.RoomId,
        s.Room?.Name, s.Room?.Building?.Name, s.Room?.Building?.Organization?.Name,
        s.SerialNumber, s.Model, s.Token,
        s.LocationDesc, s.IsActive, s.InstalledAt, s.LastSeenAt,
        IsOnline: s.LastSeenAt.HasValue && DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5)
    );

    private static object ToDetailDto(Sensor s) => new
    {
        s.Id, s.RoomId, s.SerialNumber, s.Model, s.Token,
        s.LocationDesc, s.IsActive, s.InstalledAt, s.LastSeenAt, s.FirmwareVer,
        IsOnline = s.LastSeenAt.HasValue && DateTime.UtcNow - s.LastSeenAt < TimeSpan.FromMinutes(5),
        Room = s.Room == null ? null : new { s.Room.Id, s.Room.Name, s.Room.Floor },
        Threshold = s.Threshold == null ? null : new
        {
            s.Threshold.TempMin, s.Threshold.TempMax,
            s.Threshold.HumidityMin, s.Threshold.HumidityMax
        }
    };
}

// ── DTOs ──────────────────────────────────────────────────────
public record SensorDataRequest(string Token, double? Temperature, double? Humidity);
public record SensorLatestDto(int SensorId, double? Temperature, double? Humidity, DateTime RecordedAt);
public record ReadingDto(long Id, decimal? Temperature, decimal? Humidity, DateTime RecordedAt);
public record SensorDto(
    int Id, int RoomId,
    string? RoomName, string? BuildingName, string? OrgName,
    string SerialNumber, string Model, string Token,
    string? LocationDesc, bool IsActive, DateTime InstalledAt, DateTime? LastSeenAt, bool IsOnline);
public record CreateSensorRequest(int RoomId, string SerialNumber, string? Model, string? LocationDesc, string? FirmwareVer);
public record UpdateSensorRequest(int? RoomId, string? LocationDesc, bool? IsActive, string? FirmwareVer);
