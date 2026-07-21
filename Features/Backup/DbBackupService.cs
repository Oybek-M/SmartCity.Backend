using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using Microsoft.Extensions.Options;
using SysFile = System.IO.File;
using Telegram.Bot;
using Telegram.Bot.Types;
using SmartCity.Api.Features.Murojaatlar;

namespace SmartCity.Api.Features.Backup;

public class DbBackupService(
    ILogger<DbBackupService>  log,
    IOptions<TelegramConfig>  telegramOpts,
    IConfiguration            config) : BackgroundService
{
    private readonly TelegramConfig   _tg      = telegramOpts.Value;
    private readonly string           _connStr = config.GetConnectionString("Postgres") ?? "";
    private TelegramBotClient?        _bot;

    public override Task StartAsync(CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(_tg.BotToken))
            _bot = new TelegramBotClient(_tg.BotToken);
        return base.StartAsync(ct);
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var now     = DateTime.UtcNow;
            var nextRun = now.Date.AddHours(2);
            if (nextRun <= now) nextRun = nextRun.AddDays(1);

            log.LogInformation("Keyingi DB backup: {NextRun:HH:mm} UTC ({Delay:hh\\:mm} keyin)",
                nextRun, nextRun - now);

            try { await Task.Delay(nextRun - now, ct); }
            catch (OperationCanceledException) { break; }

            await BackupNowAsync(ct);
        }
    }

    public async Task BackupNowAsync(CancellationToken ct = default)
    {
        log.LogInformation("DB backup boshlanyapti...");

        var tmpFile = Path.Combine(Path.GetTempPath(), $"sc-backup-{DateTime.UtcNow:yyyyMMddHHmm}.sql.gz");
        try
        {
            var (host, port, database, username, password) = ParseConnStr(_connStr);

            var psi = new ProcessStartInfo
            {
                FileName               = "pg_dump",
                Arguments              = $"-h {host} -p {port} -U {username} -d {database} --no-password",
                RedirectStandardOutput = true,
                RedirectStandardError  = true,
                UseShellExecute        = false,
            };
            psi.Environment["PGPASSWORD"] = password;

            using var proc = Process.Start(psi)
                ?? throw new InvalidOperationException("pg_dump jarayoni ishga tushmadi.");

            var stderrTask = proc.StandardError.ReadToEndAsync(ct);

            using (var fs = SysFile.Create(tmpFile))
            using (var gz = new GZipStream(fs, CompressionMode.Compress))
                await proc.StandardOutput.BaseStream.CopyToAsync(gz, ct);

            await proc.WaitForExitAsync(ct);
            var stderr = await stderrTask;

            if (proc.ExitCode != 0)
            {
                log.LogError("pg_dump xatosi (exit {Code}): {Err}", proc.ExitCode, stderr);
                await NotifyAsync($"Backup xatosi (exit {proc.ExitCode}):\n{stderr}", ct);
                return;
            }

            var size = new FileInfo(tmpFile).Length;
            var caption = $"SmartCity DB Backup\n{DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC\nHajm: {size / 1024.0:F1} KB";

            if (_bot is not null && _tg.AdminChatId > 0)
            {
                using var fs = SysFile.OpenRead(tmpFile);
                var fname = $"smartcity-{DateTime.UtcNow:yyyyMMdd-HHmm}.sql.gz";
                await _bot.SendDocument(
                    _tg.AdminChatId,
                    InputFile.FromStream(fs, fname),
                    caption: caption,
                    cancellationToken: ct);
            }

            log.LogInformation("DB backup yuborildi ({Size:F1} KB)", size / 1024.0);
        }
        catch (Exception ex) when (
            ex is Win32Exception ||
            ex.Message.Contains("pg_dump") ||
            ex.Message.Contains("No such file"))
        {
            log.LogWarning("pg_dump topilmadi — postgresql-client o'rnatilmagan");
            await NotifyAsync("Backup xatosi: pg_dump topilmadi.\nDockerfile ga postgresql-client qo'ying.", ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "DB backup xatosi");
            await NotifyAsync($"Backup xatosi: {ex.Message}", ct);
        }
        finally
        {
            if (SysFile.Exists(tmpFile)) SysFile.Delete(tmpFile);
        }
    }

    private async Task NotifyAsync(string msg, CancellationToken ct)
    {
        if (_bot is null || _tg.AdminChatId <= 0) return;
        try { await _bot.SendMessage(_tg.AdminChatId, msg, cancellationToken: ct); }
        catch { /* ignore */ }
    }

    private static (string host, string port, string db, string user, string pass) ParseConnStr(string cs)
    {
        var kv = cs.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Where(p => p.Length == 2)
            .ToDictionary(p => p[0].Trim().ToLowerInvariant(), p => p[1].Trim(),
                StringComparer.OrdinalIgnoreCase);

        string Get(params string[] keys) =>
            keys.Select(k => kv.GetValueOrDefault(k, "")).FirstOrDefault(v => v.Length > 0) ?? "";

        return (
            host: Get("host", "server"),
            port: Get("port") is { Length: > 0 } p ? p : "5432",
            db:   Get("database", "initial catalog"),
            user: Get("username", "user id", "userid"),
            pass: Get("password")
        );
    }
}
