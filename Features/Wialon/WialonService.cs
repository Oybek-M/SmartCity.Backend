// backend/SmartCity.Api/Features/Wialon/WialonService.cs
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace SmartCity.Api.Features.Wialon;

public sealed class WialonService(
    IOptions<WialonConfig> opts,
    ILogger<WialonService> logger)
{
    private readonly WialonConfig     _cfg    = opts.Value;
    private readonly HttpClient       _http   = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly SemaphoreSlim    _lock   = new(1, 1);
    private string?                   _eid;
    private DateTime                  _eidExpiry = DateTime.MinValue;
    private string                    _eidSource = "none";

    // Wialon serverida muddati tugaganligi aniqlangan EID qayta yuklashning oldini oladi.
    // SetEidAsync chaqirilganda reset bo'ladi.
    private bool _eidKnownExpired = false;

    private static readonly string EidFilePath =
        Path.Combine(AppContext.BaseDirectory, "wialon-eid.txt");

    // ── Public: EID yangilash (Admin panel orqali) ─────────────────────
    public async Task SetEidAsync(string eid)
    {
        await _lock.WaitAsync();
        try
        {
            _eid             = eid.Trim();
            _eidExpiry       = DateTime.UtcNow.AddHours(12);
            _eidSource       = "admin-panel";
            _eidKnownExpired = false; // yangi EID — qayta urinishga ruxsat
            await File.WriteAllTextAsync(EidFilePath, _eid);
            logger.LogInformation("Wialon EID admin panel orqali yangilandi va faylga saqlandi.");
        }
        finally { _lock.Release(); }
    }

    // ── Public: Status (Admin panel uchun) ────────────────────────────
    public WialonStatus GetStatus()
    {
        bool valid = _eid is not null && DateTime.UtcNow < _eidExpiry && !_eidKnownExpired;
        string masked = string.IsNullOrEmpty(_eid)
            ? ""
            : (_eid.Length > 8 ? (_eid[..4] + "****" + _eid[^4..]) : "****");

        return new WialonStatus(
            IsConnected: valid,
            EidMasked:   masked,
            ExpiresAt:   valid ? _eidExpiry : null,
            Source:      valid ? _eidSource : "none",
            FileExists:  File.Exists(EidFilePath)
        );
    }

    // ── Login ──────────────────────────────────────────────────────────
    // skipManual=true: fayl va ManualEid ni o'tkazib, faqat credentials login urinadi
    private async Task<bool> EnsureLoginAsync(CancellationToken ct, bool skipManual = false)
    {
        // Xotiradagi EID hali ham amal qiladi
        if (!skipManual && _eid is not null && DateTime.UtcNow < _eidExpiry && !_eidKnownExpired)
            return true;

        if (!skipManual && !_eidKnownExpired)
        {
            // 1-ustuvorlik: faylda saqlangan EID (admin panel orqali yangilangan)
            if (File.Exists(EidFilePath))
            {
                var fileEid = (await File.ReadAllTextAsync(EidFilePath, ct)).Trim();
                if (!string.IsNullOrWhiteSpace(fileEid))
                {
                    _eid       = fileEid;
                    _eidExpiry = DateTime.UtcNow.AddHours(12);
                    _eidSource = "file";
                    logger.LogInformation("Wialon: fayldan EID yuklandi.");
                    return true;
                }
            }

            // 2-ustuvorlik: appsettings.json dagi ManualEid
            if (!string.IsNullOrWhiteSpace(_cfg.ManualEid))
            {
                _eid       = _cfg.ManualEid;
                _eidExpiry = DateTime.UtcNow.AddHours(12);
                _eidSource = "config";
                logger.LogInformation("Wialon: config ManualEid ishlatilmoqda.");
                return true;
            }
        }

        // 3-ustuvorlik: credentials bilan avtomatik login
        if (string.IsNullOrWhiteSpace(_cfg.Username) || string.IsNullOrWhiteSpace(_cfg.Password))
        {
            logger.LogWarning("Wialon: credentials sozlanmagan, login mumkin emas.");
            return false;
        }

        try
        {
            var loginParams = new
            {
                user     = _cfg.Username,
                password = _cfg.Password,
                fl       = 1
            };
            var url = $"{_cfg.BaseUrl}/wialon/ajax.html" +
                      $"?svc=core/login&params={Uri.EscapeDataString(JsonSerializer.Serialize(loginParams))}";

            var resp = await _http.PostAsync(url, null, ct);
            resp.EnsureSuccessStatusCode();

            using var doc  = await JsonDocument.ParseAsync(
                await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = doc.RootElement;

            if (root.TryGetProperty("eid", out var eidEl))
            {
                _eid             = eidEl.GetString();
                _eidExpiry       = DateTime.UtcNow.AddMinutes(30);
                _eidSource       = "auto-login";
                _eidKnownExpired = false;
                logger.LogInformation("Wialon auto-login muvaffaqiyatli. Yangi EID olindi.");
                return true;
            }

            var errorCode = root.TryGetProperty("error", out var e) ? e.GetInt32() : -1;
            logger.LogWarning("Wialon login xatosi. Error code: {Code}", errorCode);
            return false;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Wialon login request xatosi");
            return false;
        }
    }

    // ── Fetch vehicles ─────────────────────────────────────────────────
    public async Task<List<WialonVehicle>> GetVehiclesAsync(CancellationToken ct = default)
    {
        if (!await EnsureLoginAsync(ct))
            return [];

        try
        {
            var searchParams = new
            {
                spec = new
                {
                    itemsType     = "avl_unit",
                    propName      = "sys_name",
                    propValueMask = "*",
                    sortType      = "sys_name"
                },
                force = 1,
                flags = 1025, // 0x1 base + 0x400 last position
                from  = 0,
                to    = 1000  // 2.wialon.uz "to" parametrini talab qiladi
            };

            var url = $"{_cfg.BaseUrl}/wialon/ajax.html" +
                      $"?svc=core/search_items" +
                      $"&params={Uri.EscapeDataString(JsonSerializer.Serialize(searchParams))}" +
                      $"&sid={_eid}";

            var resp = await _http.PostAsync(url, null, ct);
            resp.EnsureSuccessStatusCode();

            using var doc  = await JsonDocument.ParseAsync(
                await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = doc.RootElement;

            // API xatolarini tekshirish
            if (root.TryGetProperty("error", out var errEl))
            {
                var errCode = errEl.GetInt32();
                if (errCode == 1) // Session expired
                {
                    // Bu EID Wialon serverida muddati tugagan — qayta yuklamaslik uchun belgi
                    _eid             = null;
                    _eidSource       = "none";
                    _eidExpiry       = DateTime.MinValue;
                    _eidKnownExpired = true;

                    logger.LogWarning(
                        "Wialon EID muddati tugadi. Credentials bilan qayta login urinilmoqda...");

                    // Manual EID ni chetlab, faqat credentials bilan login urinib ko'r
                    if (await EnsureLoginAsync(ct, skipManual: true))
                    {
                        logger.LogInformation("Wialon qayta login muvaffaqiyatli, mashinalar olinmoqda...");
                        return await GetVehiclesAsync(ct); // yangi EID bilan qayta urinish
                    }

                    logger.LogWarning(
                        "Wialon auto-login ham muvaffaqiyatsiz. " +
                        "Admin panel (/settings/wialon) orqali yangi EID kiriting. " +
                        "Brauzer console: wialon.core.Session.getInstance().getId()");
                    return [];
                }

                var reason = root.TryGetProperty("reason", out var r) ? r.GetString() : "";
                logger.LogError("Wialon API xatosi: error={Code}, reason={Reason}", errCode, reason);
                return [];
            }

            if (!root.TryGetProperty("items", out var itemsEl))
                return [];

            // Muvaffaqiyatli javob — EID ishlayapti
            _eidKnownExpired = false;

            var vehicles = new List<WialonVehicle>();
            foreach (var item in itemsEl.EnumerateArray())
            {
                var id   = item.GetProperty("id").GetInt64();
                var name = item.TryGetProperty("nm", out var nm) ? nm.GetString() ?? "" : "";

                double lat = 0, lon = 0, spd = 0;
                long   ts  = 0;

                if (item.TryGetProperty("pos", out var pos) && pos.ValueKind == JsonValueKind.Object)
                {
                    lat = pos.TryGetProperty("y", out var y) ? y.GetDouble() : 0;
                    lon = pos.TryGetProperty("x", out var x) ? x.GetDouble() : 0;
                    spd = pos.TryGetProperty("s", out var s) ? s.GetDouble() : 0;
                    ts  = pos.TryGetProperty("t", out var t) ? t.GetInt64()  : 0;
                }

                // Status aniqlash
                string status;
                if (ts == 0 || DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ts > 600)
                    status = "offline";  // 10 daqiqadan ko'p signal yo'q
                else if (spd > 1)
                    status = "moving";
                else
                    status = "stopped";

                vehicles.Add(new WialonVehicle(id, name, lat, lon, spd, status, ts));
            }

            return vehicles;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Wialon vehicles fetch xatosi");
            return [];
        }
    }
}
