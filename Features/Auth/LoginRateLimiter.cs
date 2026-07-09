using System.Collections.Concurrent;

namespace SmartCity.Api.Features.Auth;

public class LoginRateLimiter
{
    private record Entry(int Count, DateTime WindowStart);
    private readonly ConcurrentDictionary<string, Entry> _map = new();
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public bool IsBlocked(string ip)
    {
        if (!_map.TryGetValue(ip, out var e)) return false;
        if (DateTime.UtcNow - e.WindowStart > Window) { _map.TryRemove(ip, out _); return false; }
        return e.Count >= MaxAttempts;
    }

    public void RecordFailure(string ip)
    {
        _map.AddOrUpdate(ip,
            _ => new Entry(1, DateTime.UtcNow),
            (_, e) => DateTime.UtcNow - e.WindowStart > Window
                ? new Entry(1, DateTime.UtcNow)
                : e with { Count = e.Count + 1 });
    }

    public void Reset(string ip) => _map.TryRemove(ip, out _);
}
