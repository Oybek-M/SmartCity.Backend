using Microsoft.Extensions.Options;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.License;

public class LicenseBackgroundService : BackgroundService
{
    private readonly LicenseConfig        _cfg;
    private readonly LicenseState         _state;
    private readonly LicenseValidator     _validator;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly LicenseTerminationService _termination;
    private readonly ILogger<LicenseBackgroundService> _log;
    private readonly HttpClient           _http;

    public LicenseBackgroundService(
        IOptions<LicenseConfig> cfg,
        LicenseState            state,
        IServiceScopeFactory    scopeFactory,
        LicenseTerminationService termination,
        ILogger<LicenseBackgroundService> log)
    {
        _cfg          = cfg.Value;
        _state        = state;
        _validator    = new LicenseValidator(_cfg.PublicKey);
        _scopeFactory = scopeFactory;
        _termination  = termination;
        _log          = log;
        _http         = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!_cfg.Enabled)
        {
            _log.LogInformation("License: modul o'chirilgan (Enabled=false)");
            _state.Initialize(0);
            return;
        }

        // DB'dan lastSeq yuklash
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var setting = await db.LicenseSettings.FindAsync([1], ct);
            _state.Initialize(setting?.LastSeq ?? 0, setting?.IsTerminated ?? false);
        }

        _log.LogInformation("License: monitoring boshlandi (poll={Min}min)", _cfg.PollIntervalMinutes);

        // Birinchi poll darhol
        await PollAsync(ct);

        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(_cfg.PollIntervalMinutes), ct);
            await PollAsync(ct);
        }
    }

    // Telegram /license_refresh buyrug'i uchun ham ishlatiladi
    public async Task PollAsync(CancellationToken ct = default)
    {
        // Oldingi termination backup/wipe xatosi tufayli yakunlanmagan bo'lsa — har poll
        // siklida avtomatik qayta uriniladi (PrimaryUrl/MirrorUrl bo'sh bo'lsa ham ishlaydi).
        await RetryPendingTerminationAsync(ct);

        // Ikkalasi ham bo'sh — faqat Telegram orqali boshqarish (/license, /license_refresh)
        // ataylab tanlangan konfiguratsiya, xato emas — shovqinli WARNING chiqarilmaydi.
        if (string.IsNullOrWhiteSpace(_cfg.PrimaryUrl) && string.IsNullOrWhiteSpace(_cfg.MirrorUrl))
            return;

        string? tokenStr = null;

        if (!string.IsNullOrWhiteSpace(_cfg.PrimaryUrl))
            tokenStr = await FetchAsync(_cfg.PrimaryUrl, ct);

        if (tokenStr is null && !string.IsNullOrWhiteSpace(_cfg.MirrorUrl))
            tokenStr = await FetchAsync(_cfg.MirrorUrl, ct);

        if (tokenStr is null)
        {
            _log.LogWarning("License: hech bir kanal javob bermadi");
            return;
        }

        await ApplyTokenAsync(tokenStr, ct);
    }

    // Telegram /license <token> buyrug'i uchun ham ishlatiladi
    public async Task<bool> ApplyTokenAsync(string tokenStr, CancellationToken ct = default)
    {
        var result = _validator.Validate(tokenStr.Trim(), _state.LastSeq);
        if (result is null)
        {
            _log.LogWarning("License: token validatsiya muvaffaqiyatsiz");
            return false;
        }

        if (!_state.TryApply(result))
        {
            _log.LogWarning("License: token rad etildi (eski seq={Seq}, lastSeq={Last})", result.Seq, _state.LastSeq);
            return false;
        }

        await PersistSeqAsync(result.Seq, ct);
        _log.LogInformation("License: yangilandi — status={Status} seq={Seq}", result.Status, result.Seq);

        if (result.Status == "terminated")
            await _termination.TerminateAsync(ct);

        return true;
    }

    private async Task RetryPendingTerminationAsync(CancellationToken ct)
    {
        if (_state.GetEffectiveStatus(_cfg.GraceHours) != LicenseStatus.Terminated) return;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var setting = await db.LicenseSettings.FindAsync([1], ct);
        if (setting?.IsTerminated == true) return; // wipe allaqachon yakunlangan

        _log.LogWarning("License: oldingi termination hali yakunlanmagan (backup/wipe kutilmoqda) — qayta urinilmoqda");
        await _termination.TerminateAsync(ct);
    }

    private async Task PersistSeqAsync(int seq, CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var setting = await db.LicenseSettings.FindAsync([1], ct);
            if (setting is null)
                db.LicenseSettings.Add(new LicenseSetting { Id = 1, LastSeq = seq });
            else
            {
                setting.LastSeq   = seq;
                setting.UpdatedAt = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "License: lastSeq saqlashda xato");
        }
    }

    private async Task<string?> FetchAsync(string url, CancellationToken ct)
    {
        try
        {
            return (await _http.GetStringAsync(url, ct)).Trim();
        }
        catch (Exception ex)
        {
            _log.LogWarning("License: {Url} → {Err}", url, ex.Message);
            return null;
        }
    }

    public override void Dispose()
    {
        _http.Dispose();
        base.Dispose();
    }
}
