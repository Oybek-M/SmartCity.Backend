// backend/SmartCity.Api/Features/Wialon/WialonBrowserLoginService.cs
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace SmartCity.Api.Features.Wialon;

/// <summary>
/// Wialon accountida Remote API huquqlari bo'lmaganda,
/// headless Edge/Chromium browser orqali web-login qilib EID oluvchi servis.
///
/// Ishlash tartibi:
///   1. Saqlangan session (cookies) fayliga qarab login sahifasini yuklamasdan EID olishga harakat
///   2. Session eskirgan bo'lsa — to'liq login (form fill + submit)
///   3. Muvaffaqiyatli logindan keyin session cookie saqlanadi → keyingi restart tez bo'ladi
///
/// Natija:
///   - Birinchi login: ~20-75s (to'liq login)
///   - Keyingi restartlar: ~5-15s (saqlangan session bilan)
///   - Manual EID kiritish SHART EMAS (avtomatik ishlaydi)
/// </summary>
public sealed class WialonBrowserLoginService(
    IOptions<WialonConfig>              opts,
    ILogger<WialonBrowserLoginService>  logger) : IAsyncDisposable
{
    private readonly WialonConfig _cfg = opts.Value;

    private IPlaywright? _playwright;
    private IBrowser?    _browser;

    private readonly SemaphoreSlim _lock = new(1, 1);

    private DateTime _lastFailedAttempt = DateTime.MinValue;
    private const int FailCooldownMinutes = 30;

    // Timeoutlar
    private const int PageNavigateTimeoutMs     = 45_000;
    private const int QuickSessionCheckMs       =  8_000; // Saqlangan session uchun
    private const int FullSessionWaitMs         = 75_000; // To'liq login uchun

    // Saqlangan browser session fayli (cookie + localStorage)
    // Docker: /app/wialon-session/ volume papkasida saqlanadi (restart dan omon qoladi)
    // Local dev: AppContext.BaseDirectory da saqlanadi
    private static readonly string BrowserStatePath = GetSessionFilePath();

    private static string GetSessionFilePath()
    {
        // Docker volume path (docker-compose.yml da sozlangan)
        const string dockerVolumePath = "/app/wialon-session/wialon-browser-state.json";
        if (Path.Exists("/app/wialon-session"))
            return dockerVolumePath;

        // Local development
        return Path.Combine(AppContext.BaseDirectory, "wialon-browser-state.json");
    }

    // ── Public API ────────────────────────────────────────────────────────────
    public async Task<string?> ExtractEidAsync(CancellationToken ct = default)
    {
        if (DateTime.UtcNow < _lastFailedAttempt.AddMinutes(FailCooldownMinutes))
        {
            var rem = (int)(_lastFailedAttempt.AddMinutes(FailCooldownMinutes) - DateTime.UtcNow).TotalMinutes;
            logger.LogDebug("Wialon Browser: cooldown aktiv, ~{Min} daqiqadan keyin.", rem);
            return null;
        }

        await _lock.WaitAsync(ct);
        try
        {
            // Lock ichida cooldown qayta tekshirish (race condition fixi)
            if (DateTime.UtcNow < _lastFailedAttempt.AddMinutes(FailCooldownMinutes))
                return null;

            return await DoLoginAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    // ── Asosiy login logikasi ─────────────────────────────────────────────────
    private async Task<string?> DoLoginAsync(CancellationToken ct)
    {
        IBrowserContext? context = null;
        IPage?           page    = null;

        try
        {
            _playwright ??= await Playwright.CreateAsync();

            // Har urinishda yangi browser (stale state muammosini hal qiladi)
            await CloseBrowserAsync();
            _browser = await LaunchBrowserAsync();

            // ── Saqlangan session bilan context yaratish ──────────────────
            var hasSavedState = File.Exists(BrowserStatePath);
            var ctxOpts = new BrowserNewContextOptions
            {
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
                            "AppleWebKit/537.36 (KHTML, like Gecko) " +
                            "Chrome/124.0.0.0 Safari/537.36"
            };
            if (hasSavedState)
            {
                ctxOpts.StorageStatePath = BrowserStatePath;
                logger.LogInformation("Wialon Browser: saqlangan session yuklanmoqda...");
            }

            context = await _browser.NewContextAsync(ctxOpts);
            page    = await context.NewPageAsync();

            // ── Sahifaga o'tish ───────────────────────────────────────────
            logger.LogInformation("Wialon Browser: {Url} ga o'tilmoqda...", _cfg.BaseUrl);
            await page.GotoAsync(_cfg.BaseUrl, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout   = PageNavigateTimeoutMs
            });

            // ── 1-usul: Saqlangan session orqali tez EID olish ──────────
            if (hasSavedState)
            {
                logger.LogInformation("Wialon Browser: mavjud session tekshirilmoqda ({Ms}ms)...", QuickSessionCheckMs);
                var quickEid = await WaitForEid(page, QuickSessionCheckMs, ct);
                if (!string.IsNullOrWhiteSpace(quickEid))
                {
                    logger.LogInformation("Wialon Browser: saqlangan session AKTIV — EID olindi ({Len} belgi)!", quickEid.Length);
                    await SaveSessionState(context);
                    return quickEid;
                }

                // Session cookies yuklanganida asosiy sahifaga o'tilgan bo'lishi mumkin
                // (/?lang=en — login sahifasi emas). Bunday holda SDK sekin yuklanadi.
                var currentUrl = page.Url;
                var isOnMainPage = currentUrl.Contains("lang=") &&
                                   !currentUrl.Contains("/login") &&
                                   !currentUrl.Contains("wialon.uz/#");

                if (isOnMainPage)
                {
                    logger.LogInformation("Wialon Browser: asosiy sahifada ({Url}), SDK yuki kutilmoqda (30s)...", currentUrl);
                    var slowEid = await WaitForEid(page, 30_000, ct);
                    if (!string.IsNullOrWhiteSpace(slowEid))
                    {
                        logger.LogInformation("Wialon Browser: session hali AKTIV (sekin yuklangan) — EID olindi!");
                        await SaveSessionState(context);
                        return slowEid;
                    }

                    // Session haqiqatan eskirgan — saqlangan state faylini o'chirib yangi login
                    logger.LogInformation("Wialon Browser: session eskirgan, saqlangan fayl o'chirilmoqda.");
                    try { File.Delete(BrowserStatePath); } catch { /* ignore */ }
                }
                else
                {
                    logger.LogInformation("Wialon Browser: saqlangan session eskirgan (URL: {Url}), to'liq login kerak.", currentUrl);
                    try { File.Delete(BrowserStatePath); } catch { /* ignore */ }
                }
            }

            // ── 2-usul: To'liq login (login sahifasiga o'tib form to'ldirish) ─
            // Agar hozir boshqa sahifada bo'lsak — login sahifasiga aniq o'tamiz
            var loginUrl = _cfg.BaseUrl.TrimEnd('/');
            if (!page.Url.StartsWith(loginUrl) || page.Url.Contains("lang="))
            {
                logger.LogInformation("Wialon Browser: login sahifasiga o'tilmoqda...");
                try
                {
                    await page.GotoAsync(loginUrl, new PageGotoOptions
                    {
                        WaitUntil = WaitUntilState.DOMContentLoaded,
                        Timeout   = PageNavigateTimeoutMs,
                    });
                }
                catch (TimeoutException)
                {
                    logger.LogWarning("Wialon Browser: login sahifasiga o'tib bo'lmadi.");
                    return Fail();
                }
            }

            var eid = await FullLoginAsync(page, ct);
            if (!string.IsNullOrWhiteSpace(eid))
            {
                await SaveSessionState(context);
                return eid;
            }

            return Fail();
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Wialon Browser: login bekor qilindi (shutdown).");
            return null;
        }
        catch (Exception ex) when (
            ex.Message.Contains("Executable doesn't exist") ||
            ex.Message.Contains("playwright install"))
        {
            logger.LogError("Playwright/Edge o'rnatilmagan! pwsh playwright.ps1 install chromium buyrug'ini ishga tushiring.");
            return Fail();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Wialon Browser: kutilmagan xato");
            return Fail();
        }
        finally
        {
            if (page    is not null) try { await page.CloseAsync().ConfigureAwait(false); } catch { /* ignore */ }
            if (context is not null) try { await context.CloseAsync().ConfigureAwait(false); } catch { /* ignore */ }
        }
    }

    // ── To'liq login (form fill) ──────────────────────────────────────────────
    private async Task<string?> FullLoginAsync(IPage page, CancellationToken ct)
    {
        logger.LogInformation("Wialon Browser: login form kutilmoqda...");

        try
        {
            await page.WaitForSelectorAsync(
                "#user, input[name='login']",
                new() { Timeout = 15_000, State = WaitForSelectorState.Attached });
        }
        catch (TimeoutException)
        {
            logger.LogWarning("Wialon Browser: login form topilmadi.");
            return null;
        }

        var username = _cfg.Username.Replace("'", "\\'");
        var password = _cfg.Password.Replace("'", "\\'");

        var fillResult = await page.EvaluateAsync<string>($@"
            () => {{
                var setter = Object.getOwnPropertyDescriptor(
                    window.HTMLInputElement.prototype, 'value').set;

                var u = document.querySelector('#user')
                     || document.querySelector('input[name=""login""]');
                var p = document.querySelector('#passw')
                     || document.querySelector('input[name=""passw""]');

                if (!u || !p) return 'ERROR: user=' + !!u + ' pass=' + !!p;

                setter.call(u, '{username}');
                u.dispatchEvent(new Event('input',  {{ bubbles: true }}));
                u.dispatchEvent(new Event('change', {{ bubbles: true }}));

                setter.call(p, '{password}');
                p.dispatchEvent(new Event('input',  {{ bubbles: true }}));
                p.dispatchEvent(new Event('change', {{ bubbles: true }}));

                return 'ok:' + u.value.length + '/' + p.value.length;
            }}
        ");

        if (fillResult.StartsWith("ERROR"))
        {
            logger.LogWarning("Wialon Browser: form topilmadi: {R}", fillResult);
            return null;
        }

        logger.LogInformation("Wialon Browser: form to'ldirildi ({R}), submit...", fillResult);

        await page.EvaluateAsync(@"
            () => {
                (document.getElementById('monitoringLoginMainSubmitButton')
              || document.querySelector('input[name=""submit""]')
              || document.querySelector('#submit'))?.click();
            }
        ");

        // Xato xabarini tez tekshirish
        await Task.Delay(2_000, ct);
        var errMsg = await page.EvaluateAsync<string?>(@"
            () => {
                var el = document.querySelector(
                    '.error-msg, .login-error, [class*=""Error""], [class*=""error""]');
                return el ? el.textContent?.trim() : null;
            }
        ");
        if (!string.IsNullOrWhiteSpace(errMsg))
        {
            logger.LogWarning("Wialon Browser: login xatosi: '{Err}'", errMsg);
            return null;
        }

        logger.LogInformation("Wialon Browser: session yuklanishi kutilmoqda (max {S}s)...", FullSessionWaitMs / 1000);
        return await WaitForEid(page, FullSessionWaitMs, ct);
    }

    // ── EID kutish (ikkala usul uchun) ────────────────────────────────────────
    private async Task<string?> WaitForEid(IPage page, int timeoutMs, CancellationToken ct)
    {
        try
        {
            await page.WaitForFunctionAsync(
                @"() => {
                    try {
                        var s = window.wialon?.core?.Session?.getInstance();
                        if (s) {
                            var id = s.getId();
                            return typeof id === 'string' && id.length > 8;
                        }
                        return false;
                    } catch(e) { return false; }
                }",
                new PageWaitForFunctionOptions { Timeout = timeoutMs }
            );

            var eid = await page.EvaluateAsync<string?>(
                "() => { try { return wialon.core.Session.getInstance().getId(); } catch(e) { return null; } }");

            if (!string.IsNullOrWhiteSpace(eid))
            {
                logger.LogInformation("Wialon Browser: EID olindi ({Len} belgi).", eid.Length);
                return eid;
            }
        }
        catch (TimeoutException)
        {
            logger.LogWarning("Wialon Browser: {Sec}s ichida session yuklanmadi. URL: {Url}",
                timeoutMs / 1000, page.Url);
        }
        return null;
    }

    // ── Session saqlash ───────────────────────────────────────────────────────
    private async Task SaveSessionState(IBrowserContext context)
    {
        try
        {
            var state = await context.StorageStateAsync();
            await File.WriteAllTextAsync(BrowserStatePath, state);
            logger.LogInformation("Wialon Browser: session saqlandi → {Path}", BrowserStatePath);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Wialon Browser: session saqlab bo'lmadi.");
        }
    }

    // ── Yordamchi metodlar ────────────────────────────────────────────────────
    private string? Fail()
    {
        _lastFailedAttempt = DateTime.UtcNow;
        // Browser ni finally bloki yopadi — bu yerda CloseBrowserAsync chaqirmaslik kerak
        // (TargetClosedException oldini olish uchun)
        return null;
    }

    private async Task CloseBrowserAsync()
    {
        if (_browser is null) return;
        try   { await _browser.CloseAsync(); await _browser.DisposeAsync(); }
        catch { /* ignore */ }
        finally { _browser = null; }
    }

    private async Task<IBrowser> LaunchBrowserAsync()
    {
        var launchOpts = new BrowserTypeLaunchOptions
        {
            Headless = true,
            Args     = ["--no-sandbox", "--disable-setuid-sandbox", "--disable-dev-shm-usage"]
        };
        try
        {
            logger.LogInformation("Wialon Browser: Microsoft Edge ishga tushirilmoqda...");
            launchOpts.Channel = "msedge";
            return await _playwright!.Chromium.LaunchAsync(launchOpts);
        }
        catch (Exception ex) when (
            ex.Message.Contains("msedge") || ex.Message.Contains("channel") ||
            ex.Message.Contains("not found"))
        {
            logger.LogWarning("Wialon Browser: Edge topilmadi, Chromium...");
            launchOpts.Channel = null;
            return await _playwright!.Chromium.LaunchAsync(launchOpts);
        }
    }

    // ── IAsyncDisposable ──────────────────────────────────────────────────────
    public async ValueTask DisposeAsync()
    {
        await CloseBrowserAsync();
        _playwright?.Dispose();
    }
}
