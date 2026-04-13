using System.Text.Json;
using StackExchange.Redis;

namespace SmartCity.Api.Services;

/// <summary>
/// Redis cache service.
/// Key pattern: sensor:{id}:latest → SensorLatestDto (TTL: 2 min)
/// </summary>
public class CacheService(IConnectionMultiplexer redis)
{
    private readonly IDatabase _db = redis.GetDatabase();

    // ── Latest sensor value ──────────────────────────────────────
    private static string SensorKey(int sensorId) => $"sensor:{sensorId}:latest";

    public async Task SetSensorLatestAsync<T>(int sensorId, T value, TimeSpan? ttl = null)
    {
        var json = JsonSerializer.Serialize(value);
        await _db.StringSetAsync(SensorKey(sensorId), json, ttl ?? TimeSpan.FromMinutes(2));
    }

    public async Task<T?> GetSensorLatestAsync<T>(int sensorId)
    {
        var json = await _db.StringGetAsync(SensorKey(sensorId));
        return json.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>(json!);
    }

    public async Task RemoveSensorLatestAsync(int sensorId)
        => await _db.KeyDeleteAsync(SensorKey(sensorId));

    // ── Generic cache ─────────────────────────────────────────────
    public async Task SetAsync<T>(string key, T value, TimeSpan ttl)
    {
        var json = JsonSerializer.Serialize(value);
        await _db.StringSetAsync(key, json, ttl);
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        var json = await _db.StringGetAsync(key);
        return json.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>(json!);
    }

    public async Task RemoveAsync(string key)
        => await _db.KeyDeleteAsync(key);

    public async Task<bool> ExistsAsync(string key)
        => await _db.KeyExistsAsync(key);
}
