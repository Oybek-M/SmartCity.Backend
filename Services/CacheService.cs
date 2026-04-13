using System.Text.Json;
using StackExchange.Redis;

namespace SmartCity.Api.Services;

public class CacheService(IConnectionMultiplexer redis)
{
    private IDatabase? Db => redis.IsConnected ? redis.GetDatabase() : null;

    private static string SensorKey(int sensorId) => $"sensor:{sensorId}:latest";

    public async Task SetSensorLatestAsync<T>(int sensorId, T value, TimeSpan? ttl = null)
    {
        if (Db is null) return;
        var json = JsonSerializer.Serialize(value);
        await Db.StringSetAsync(SensorKey(sensorId), json, ttl ?? TimeSpan.FromMinutes(2));
    }

    public async Task<T?> GetSensorLatestAsync<T>(int sensorId)
    {
        if (Db is null) return default;
        var json = await Db.StringGetAsync(SensorKey(sensorId));
        return json.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>(json!);
    }

    public async Task RemoveSensorLatestAsync(int sensorId)
    {
        if (Db is null) return;
        await Db.KeyDeleteAsync(SensorKey(sensorId));
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl)
    {
        if (Db is null) return;
        var json = JsonSerializer.Serialize(value);
        await Db.StringSetAsync(key, json, ttl);
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        if (Db is null) return default;
        var json = await Db.StringGetAsync(key);
        return json.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>(json!);
    }

    public async Task RemoveAsync(string key)
    {
        if (Db is null) return;
        await Db.KeyDeleteAsync(key);
    }

    public async Task<bool> ExistsAsync(string key)
    {
        if (Db is null) return false;
        return await Db.KeyExistsAsync(key);
    }
}
