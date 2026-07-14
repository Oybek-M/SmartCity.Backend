using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using SmartCity.Api.Features.Backup;
using SmartCity.Api.Features.Murojaatlar;
using Telegram.Bot;

namespace SmartCity.Api.Features.License;

// "Terminated" token qabul qilinganda ishga tushadi: DB'ni Telegram'ga backup qiladi,
// keyin barcha jadvallarni butunlay tozalaydi va host-darajasidagi watchdog uchun
// signal fayl yozadi (konteyner ichidan Docker'ni o'zini o'chira olmaydi — shuning
// uchun haqiqiy konteyner/image o'chirish alohida host skripti orqali amalga oshadi).
public class LicenseTerminationService(
    IServiceScopeFactory scopeFactory,
    DbBackupService backupService,
    IOptions<LicenseConfig> cfg,
    IOptions<TelegramConfig> telegramCfg,
    ILogger<LicenseTerminationService> log)
{
    public async Task TerminateAsync(CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var setting = await db.LicenseSettings.FindAsync([1], ct);
        if (setting?.IsTerminated == true)
        {
            log.LogInformation("License: allaqachon terminated holatda — qayta wipe qilinmaydi");
            return;
        }

        log.LogWarning("License: TERMINATED qabul qilindi — DB backup boshlanmoqda");

        try
        {
            await backupService.BackupNowAsync(ct);
        }
        catch (Exception ex)
        {
            // Backup muvaffaqiyatsiz bo'lsa — wipe QILINMAYDI, ma'lumotlar xavfsiz qoladi.
            // Xizmatga kirish allaqachon bloklangan (LicenseState orqali), faqat destruktiv
            // qadam kechiktiriladi. IsTerminated belgilanmagani uchun keyingi poll siklida
            // (LicenseBackgroundService.PollAsync) avtomatik qayta uriniladi.
            log.LogCritical(ex, "License: backup MUVAFFAQIYATSIZ — DB wipe TO'XTATILDI");
            await NotifyAsync(
                $"⚠️ Kill switch: xizmatga kirish bloklandi, LEKIN backup xatosi tufayli ma'lumotlar " +
                $"HALI o'chirilmadi (xavfsiz saqlanmoqda).\nXato: {ex.Message}\n\n" +
                $"Muammo hal bo'lishi bilan avtomatik qayta uriniladi.", ct);
            return;
        }

        log.LogWarning("License: backup muvaffaqiyatli — DB wipe boshlanmoqda");

        try
        {
            await WipeDatabaseAsync(db, ct);
        }
        catch (Exception ex)
        {
            // Wipe muvaffaqiyatsiz bo'lsa ham IsTerminated belgilanmaydi — keyingi
            // poll siklida qayta uriniladi (backup allaqachon bor, faqat wipe qaytadan sinaladi).
            log.LogError(ex, "License: DB wipe xato — qayta uriniladi");
            await NotifyAsync($"❌ Kill switch: backup saqlandi, lekin DB wipe xatosi — {ex.Message}\nQayta urinib ko'riladi.", ct);
            return;
        }

        if (setting is null)
            db.LicenseSettings.Add(new LicenseSetting { Id = 1, IsTerminated = true, TerminatedAt = DateTime.UtcNow });
        else
        {
            setting.IsTerminated = true;
            setting.TerminatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);

        await WriteStatusFileAsync(ct);
        await NotifyAsync("🛑 Kill switch: xizmat butunlay to'xtatildi. DB backup yuborildi va ma'lumotlar o'chirildi.", ct);

        log.LogWarning("License: DB wipe yakunlandi, host watchdog signali yozildi");
    }

    // license_settings jadvali istisno — replay himoyasi (LastSeq) va IsTerminated
    // bayrog'ining o'zi saqlanib qolishi kerak, aks holda keyingi eski token qayta qabul bo'lib qoladi.
    private static async Task WipeDatabaseAsync(AppDbContext db, CancellationToken ct)
    {
        var tables = await db.Database
            .SqlQueryRaw<string>(
                "SELECT tablename FROM pg_tables WHERE schemaname = 'public' " +
                "AND tablename NOT IN ('__EFMigrationsHistory', 'license_settings')")
            .ToListAsync(ct);

        if (tables.Count == 0) return;

        // Jadval nomlari pg_catalog'dan keladi (foydalanuvchi kiritmasi emas) — identifikatorlarni
        // parametrlashtirib bo'lmaydi, shuning uchun EF1002 (SQL injection) ogohlantirishi bu yerda amal qilmaydi.
        var quoted = string.Join(", ", tables.Select(t => $"\"{t}\""));
#pragma warning disable EF1002
        await db.Database.ExecuteSqlRawAsync($"TRUNCATE TABLE {quoted} CASCADE", ct);
#pragma warning restore EF1002
    }

    private async Task WriteStatusFileAsync(CancellationToken ct)
    {
        var path = cfg.Value.StatusFilePath;
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(path, "TERMINATED", ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "License: status fayl yozib bo'lmadi ({Path})", path);
        }
    }

    private async Task NotifyAsync(string msg, CancellationToken ct)
    {
        var tg = telegramCfg.Value;
        if (string.IsNullOrEmpty(tg.BotToken) || tg.AdminChatId <= 0) return;
        try
        {
            var bot = new TelegramBotClient(tg.BotToken);
            await bot.SendMessage(tg.AdminChatId, msg, cancellationToken: ct);
        }
        catch { /* ignore — log'da yozilgan bo'ladi */ }
    }
}
