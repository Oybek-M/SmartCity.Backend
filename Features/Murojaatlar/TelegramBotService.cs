// backend/SmartCity.Api/Features/Murojaatlar/TelegramBotService.cs
//
// Telegram Bot — 24/7 Murojaat qabul qiluvchi
//
// Ishlash tartibi:
//   1. Foydalanuvchi /start bosadi → bot o'zini tanishtiradi
//   2. Foydalanuvchi "Murojaat yuborish" tugmasini bosadi
//   3. Bot kategoriya tanlashni so'raydi (inline keyboard)
//   4. Bot ism-familiyani so'raydi
//   5. Bot murojaat matnini so'raydi
//   6. Bot murojaatni saqlaydi va tasdiqlaydi
//
// Admin javob berganda (PUT /api/murojaatlar/:id/javob) →
//   ITelegramSender.SendReplyAsync() orqali foydalanuvchiga javob yuboriladi
//
// Agar BotToken bo'sh bo'lsa — servis yuklanmaydi (graceful disable).
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using SmartCity.Api.Features.Backup;
using SmartCity.Api.Features.License;

namespace SmartCity.Api.Features.Murojaatlar;

// ── Config ────────────────────────────────────────────────────────────────────
public class TelegramConfig
{
    public string BotToken   { get; set; } = "";
    public long   AdminChatId { get; set; } = 0;
}

// ── Interface: admin javobini bot orqali yuborish ─────────────────────────────
public interface ITelegramSender
{
    Task SendReplyAsync(long chatId, string replyText, CancellationToken ct = default);
    bool IsConfigured { get; }
    // Token sozlangan bo'lsa ham, polling xato bersa (masalan tarmoq/API muammosi) false qaytaradi.
    bool IsHealthy { get; }
    DateTime? LastErrorAt { get; }
}

// ── Conversation state ────────────────────────────────────────────────────────
enum ConvState { Idle, AwaitingKategoriya, AwaitingTashkilotNomi, AwaitingTashkilotFilial, AwaitingIsm, AwaitingTelefon, AwaitingMatn, AwaitingStatusTelefon }

record ConvContext
{
    public ConvState State       { get; set; } = ConvState.Idle;
    public string?   Kategoriya  { get; set; }
    public string?   IsmFamiliya { get; set; }
    public string?   Telefon     { get; set; }

    // Murojaatga tegishli tashkilot tanlash (2 bosqich: nomi → filial/tuman)
    public int?          TashkilotId          { get; set; }
    public string?        TashkilotNomi        { get; set; }
    public string?        TashkilotNomiTanlash { get; set; } // 1-bosqichda tanlangan nom, filial kutilayotganda
    public List<string>?  TashkilotNomOptions  { get; set; } // callback index → nom
    public List<(int Id, string Label)>? TashkilotFilialOptions { get; set; } // callback index → (OrgId, filial nomi)
}

// ── Bot service ───────────────────────────────────────────────────────────────
public class TelegramBotService : IHostedService, ITelegramSender, IAsyncDisposable
{
    private readonly TelegramConfig         _cfg;
    private readonly IServiceScopeFactory   _scopeFactory;
    private readonly ILogger<TelegramBotService> _log;
    private LicenseBackgroundService?       _license;

    private TelegramBotClient? _bot;
    private CancellationTokenSource? _cts;

    // In-memory conversation state per chat
    private readonly Dictionary<long, ConvContext> _convs = new();

    private static readonly string[] Kategoriyalar =
        ["Yo'l", "Suv", "Elektr", "Uy-joy", "Kommunal", "Boshqa"];

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_cfg.BotToken);

    private DateTime? _lastErrorAt;
    public DateTime? LastErrorAt => _lastErrorAt;
    // So'nggi polling xatosidan 2 daqiqadan ko'p vaqt o'tgan bo'lsa — tiklangan deb hisoblanadi.
    public bool IsHealthy => _lastErrorAt is null || DateTime.UtcNow - _lastErrorAt.Value > TimeSpan.FromMinutes(2);

    public TelegramBotService(
        IOptions<TelegramConfig>      cfg,
        IServiceScopeFactory          scopeFactory,
        ILogger<TelegramBotService>   log,
        LicenseBackgroundService?     license = null)
    {
        _cfg          = cfg.Value;
        _scopeFactory = scopeFactory;
        _log          = log;
        _license      = license;
    }

    // ── IHostedService ────────────────────────────────────────────────────────
    public Task StartAsync(CancellationToken ct)
    {
        if (!IsConfigured)
        {
            _log.LogInformation("Telegram Bot: token yo'q — servis o'chirilgan. " +
                                "appsettings.json → Telegram:BotToken ga token qo'ying.");
            return Task.CompletedTask;
        }

        _bot = new TelegramBotClient(_cfg.BotToken);
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        var options = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery],
            DropPendingUpdates = true,
        };

        _bot.StartReceiving(
            updateHandler:     HandleUpdateAsync,
            errorHandler:      HandlePollingErrorAsync,
            receiverOptions:   options,
            cancellationToken: _cts.Token);

        _log.LogInformation("Telegram Bot: polling boshlandi ✅");
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken ct)
    {
        if (_cts is not null) await _cts.CancelAsync();
        _log.LogInformation("Telegram Bot: to'xtatildi.");
    }

    // ── Update handler ────────────────────────────────────────────────────────
    private async Task HandleUpdateAsync(
        ITelegramBotClient bot, Update update, CancellationToken ct)
    {
        if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery is not null)
        {
            await HandleCallbackAsync(bot, update.CallbackQuery, ct);
            return;
        }

        if (update.Type != UpdateType.Message || update.Message?.Text is null) return;
        await HandleMessageAsync(bot, update.Message, ct);
    }

    // ── Message handler ───────────────────────────────────────────────────────
    private async Task HandleMessageAsync(
        ITelegramBotClient bot, Message msg, CancellationToken ct)
    {
        var chatId = msg.Chat.Id;
        var text   = msg.Text?.Trim() ?? "";

        // /start
        if (text.StartsWith("/start"))
        {
            _convs[chatId] = new ConvContext();
            await bot.SendMessage(chatId,
                "🏙️ *Andijon viloyati SmartCity tizimiga xush kelibsiz!*\n\n" +
                "Men fuqarolardan murojaatlarni qabul qiluvchi botman.\n" +
                "Sizning murojatingiz tegishli xodimlarga yuboriladi.\n\n" +
                "Murojaat yuborish uchun quyidagi tugmani bosing 👇",
                parseMode: ParseMode.Markdown,
                replyMarkup: new InlineKeyboardMarkup(
                    InlineKeyboardButton.WithCallbackData("📝 Murojaat yuborish", "start_murojaat")),
                cancellationToken: ct);
            return;
        }

        // /help
        if (text.StartsWith("/help"))
        {
            await bot.SendMessage(chatId,
                "ℹ️ *Yordam*\n\n" +
                "/start — Botni ishga tushirish\n" +
                "/murojaat — Yangi murojaat yuborish\n" +
                "/status — Oxirgi murojaatingiz holati\n" +
                "/login — Mas'ul shaxs sifatida kirish (email va parol bilan)\n\n" +
                "Muammo yoki savol bo'lsa, to'g'ridan-to'g'ri murojaat yozing.",
                parseMode: ParseMode.Markdown,
                cancellationToken: ct);
            return;
        }

        // /login <email> <parol> — mas'ul shaxs bog'lanishi
        if (text.StartsWith("/login"))
        {
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3)
            {
                await bot.SendMessage(chatId,
                    "❌ Foydalanish: /login email@example.com parol123\n\n" +
                    "Masalan: /login admin@smartcity.uz MyPassword123",
                    cancellationToken: ct);
                return;
            }

            var email = parts[1].ToLower();
            var password = parts[2];

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var user = await db.Users
                    .Include(u => u.Organization)
                    .FirstOrDefaultAsync(u => u.Email == email && u.IsActive && !u.IsDeleted, ct);

                if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
                {
                    await bot.SendMessage(chatId,
                        "❌ Email yoki parol noto'g'ri.\n\n" +
                        "⚠️ Xavfsizlik uchun parolingizni qayta tekshiring.",
                        cancellationToken: ct);
                    return;
                }

                if (!user.OrgId.HasValue)
                {
                    await bot.SendMessage(chatId,
                        "❌ Sizning hisobingiz hech qanday tashkilotga bog'lanmagan.\n\n" +
                        "Administratorga murojaat qiling va tashkilot tayinlanishini so'iting.",
                        cancellationToken: ct);
                    return;
                }

                var org = user.Organization;
                if (org is null)
                {
                    org = await db.Organizations.FindAsync([user.OrgId.Value], ct);
                }

                if (org is null)
                {
                    await bot.SendMessage(chatId,
                        "❌ Tashkilot topilmadi.",
                        cancellationToken: ct);
                    return;
                }

                org.TelegramChatId = chatId;
                await db.SaveChangesAsync(ct);

                _log.LogInformation("Telegram Bot: Login successful — User {UserId} ({Email}) linked to Org {OrgId} (chatId={ChatId})",
                    user.Id, user.Email, org.Id, chatId);

                await bot.SendMessage(chatId,
                    $"✅ Siz *{org.Name}* tashkilotining mas'uli sifatida bog'landingiz.\n\n" +
                    $"Endi shu tashkilotga tegishli murojaatlar haqida avtomatik xabar olasiz.\n\n" +
                    $"⚠️ *Xavfsizlik eslatmasi:* Telegram chat tarixida sizning parolingiz saqlanishi mumkin. " +
                    $"Xavfsizlik uchun yuqoridagi parolli xabaringizni Telegram'da o'chirib tashlashingizni tavsiya qilamiz.",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: ct);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Telegram Bot: /login buyrug'ida xato");
                await bot.SendMessage(chatId,
                    "❌ Xatolik yuz berdi. Iltimos, qayta urinib ko'ring.",
                    cancellationToken: ct);
            }
            return;
        }

        // /murojaat — to'g'ridan murojaat boshlash
        if (text.StartsWith("/murojaat"))
        {
            await StartMurojaatFlow(bot, chatId, ct);
            return;
        }

        // /status — foydalanuvchining oxirgi murojaatlari holati (telefon raqami bo'yicha)
        if (text.StartsWith("/status"))
        {
            _convs[chatId] = new ConvContext { State = ConvState.AwaitingStatusTelefon };
            await bot.SendMessage(chatId,
                "📞 Murojaatlaringiz holatini ko'rish uchun telefon raqamingizni yuboring (masalan: +998901234567):",
                cancellationToken: ct);
            return;
        }

        // ── Admin only: /license <token> ──────────────────────────
        if (text.StartsWith("/license") && chatId == _cfg.AdminChatId && _license is not null)
        {
            if (text == "/license_refresh")
            {
                await bot.SendMessage(chatId, "🔄 License tekshirilmoqda...", cancellationToken: ct);
                await _license.PollAsync(ct);
                await bot.SendMessage(chatId, "✅ License yangilandi.", cancellationToken: ct);
                return;
            }

            var parts = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
            {
                var ok = await _license.ApplyTokenAsync(parts[1], ct);
                await bot.SendMessage(chatId,
                    ok ? "✅ License token qabul qilindi." : "❌ Token noto'g'ri yoki eski (seq past).",
                    cancellationToken: ct);
            }
            else
            {
                await bot.SendMessage(chatId,
                    "Foydalanish: /license <JWT>\n/license_refresh — remote kanal so'rovi",
                    cancellationToken: ct);
            }
            return;
        }

        // ── Admin only: /backup ───────────────────────────────────
        if (text == "/backup" && chatId == _cfg.AdminChatId)
        {
            await bot.SendMessage(chatId, "💾 Backup boshlanyapti...", cancellationToken: ct);
            using var scope = _scopeFactory.CreateScope();
            var backup = scope.ServiceProvider.GetService<DbBackupService>();
            if (backup is not null)
                await backup.BackupNowAsync(ct);
            else
                await bot.SendMessage(chatId, "❌ Backup servisi topilmadi.", cancellationToken: ct);
            return;
        }

        // Suhbat holatiga qarab
        var conv = _convs.GetValueOrDefault(chatId) ?? new ConvContext();

        switch (conv.State)
        {
            case ConvState.AwaitingIsm:
                if (text.Length < 3)
                {
                    await bot.SendMessage(chatId, "⚠️ Ism-familiya kamida 3 belgi bo'lishi kerak.", cancellationToken: ct);
                    return;
                }
                conv.IsmFamiliya = text;
                conv.State = ConvState.AwaitingTelefon;
                _convs[chatId] = conv;
                await bot.SendMessage(chatId,
                    $"✅ Salom, *{text}*!\n\nEndi telefon raqamingizni yozing (masalan: +998901234567):",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: ct);
                break;

            case ConvState.AwaitingTelefon:
                var telefonRaqam = new string(text.Where(char.IsDigit).ToArray());
                if (telefonRaqam.Length < 7)
                {
                    await bot.SendMessage(chatId, "⚠️ Telefon raqam noto'g'ri. Iltimos, qaytadan kiriting (masalan: +998901234567):", cancellationToken: ct);
                    return;
                }
                conv.Telefon = text;
                conv.State = ConvState.AwaitingMatn;
                _convs[chatId] = conv;
                await bot.SendMessage(chatId,
                    "✅ Telefon qabul qilindi.\n\nEndi murojaat matnini yozing (muammo, taklif yoki savol):",
                    cancellationToken: ct);
                break;

            case ConvState.AwaitingMatn:
                if (text.Length < 10)
                {
                    await bot.SendMessage(chatId, "⚠️ Murojaat matni kamida 10 belgi bo'lishi kerak.", cancellationToken: ct);
                    return;
                }
                await SaveMurojaatAsync(bot, chatId, conv, text, ct);
                _convs.Remove(chatId);
                break;

            case ConvState.AwaitingStatusTelefon:
                var statusTelefon = new string(text.Where(char.IsDigit).ToArray());
                if (statusTelefon.Length < 7)
                {
                    await bot.SendMessage(chatId, "⚠️ Telefon raqam noto'g'ri. Iltimos, qaytadan yuboring (masalan: +998901234567):", cancellationToken: ct);
                    return;
                }
                await SendStatusAsync(bot, chatId, statusTelefon, ct);
                _convs.Remove(chatId);
                break;

            default:
                // Holatdan tashqari xabar — murojaat boshlashni taklif qilish
                await bot.SendMessage(chatId,
                    "Murojaat yuborish uchun /murojaat buyrug'ini yuboring yoki quyidagi tugmani bosing.",
                    replyMarkup: new InlineKeyboardMarkup(
                        InlineKeyboardButton.WithCallbackData("📝 Murojaat yuborish", "start_murojaat")),
                    cancellationToken: ct);
                break;
        }
    }

    // ── Callback (inline keyboard) ────────────────────────────────────────────
    private async Task HandleCallbackAsync(
        ITelegramBotClient bot, CallbackQuery cb, CancellationToken ct)
    {
        var chatId = cb.Message!.Chat.Id;
        var data   = cb.Data ?? "";

        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);

        if (data == "start_murojaat")
        {
            await StartMurojaatFlow(bot, chatId, ct);
            return;
        }

        // Kategoriya tanlash → keyingi bosqich: tegishli tashkilotni tanlash
        if (data.StartsWith("kat_"))
        {
            var kat  = data[4..];
            var conv = _convs.GetValueOrDefault(chatId);
            if (conv?.State != ConvState.AwaitingKategoriya) return;

            conv.Kategoriya = kat;
            _convs[chatId] = conv;

            await AskTashkilotNomiAsync(bot, chatId, conv, kat, ct);
            return;
        }

        // Tashkilot nomini o'tkazib yuborish
        if (data == "on_skip")
        {
            var conv = _convs.GetValueOrDefault(chatId);
            if (conv?.State != ConvState.AwaitingTashkilotNomi) return;

            conv.TashkilotId = null;
            conv.TashkilotNomi = null;
            conv.State = ConvState.AwaitingIsm;
            _convs[chatId] = conv;
            await AskIsmAsync(bot, chatId, ct);
            return;
        }

        // Tashkilot nomi tanlandi → agar bir nechta filial bo'lsa, filial so'raladi
        if (data.StartsWith("on_"))
        {
            var conv = _convs.GetValueOrDefault(chatId);
            if (conv?.State != ConvState.AwaitingTashkilotNomi) return;
            if (!int.TryParse(data[3..], out var idx)) return;
            var nom = conv.TashkilotNomOptions?.ElementAtOrDefault(idx);
            if (nom is null) return;

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var filiallar = await db.Organizations
                .Where(o => o.IsActive && o.Type.IsCitizenFacing && o.Name == nom)
                .OrderBy(o => o.District)
                .Select(o => new { o.Id, o.District })
                .ToListAsync(ct);

            if (filiallar.Count == 0) return;

            if (filiallar.Count == 1)
            {
                conv.TashkilotId   = filiallar[0].Id;
                conv.TashkilotNomi = nom;
                conv.State = ConvState.AwaitingIsm;
                _convs[chatId] = conv;
                await bot.SendMessage(chatId,
                    $"✅ Tashkilot: *{nom}*\n\nIltimos, ism-familiyangizni yozing:",
                    parseMode: ParseMode.Markdown, cancellationToken: ct);
                return;
            }

            conv.TashkilotNomiTanlash = nom;
            conv.TashkilotFilialOptions = filiallar
                .Select(f => (f.Id, f.District ?? "Markaziy"))
                .ToList();
            conv.State = ConvState.AwaitingTashkilotFilial;
            _convs[chatId] = conv;

            var rows = conv.TashkilotFilialOptions
                .Select((f, i) => new[] { InlineKeyboardButton.WithCallbackData(f.Label, $"of_{i}") })
                .ToArray();
            await bot.SendMessage(chatId,
                $"✅ Tashkilot: *{nom}*\n\n📍 Qaysi filial/tuman?",
                parseMode: ParseMode.Markdown,
                replyMarkup: new InlineKeyboardMarkup(rows),
                cancellationToken: ct);
            return;
        }

        // Tashkilot filiali (tuman) tanlandi
        if (data.StartsWith("of_"))
        {
            var conv = _convs.GetValueOrDefault(chatId);
            if (conv?.State != ConvState.AwaitingTashkilotFilial) return;
            if (!int.TryParse(data[3..], out var idx)) return;
            var filial = conv.TashkilotFilialOptions?.ElementAtOrDefault(idx);
            if (filial is null) return;

            conv.TashkilotId   = filial.Value.Id;
            conv.TashkilotNomi = filial.Value.Label == "Markaziy"
                ? conv.TashkilotNomiTanlash
                : $"{conv.TashkilotNomiTanlash} — {filial.Value.Label}";
            conv.State = ConvState.AwaitingIsm;
            _convs[chatId] = conv;

            await bot.SendMessage(chatId,
                $"✅ Tashkilot: *{conv.TashkilotNomi}*\n\nIltimos, ism-familiyangizni yozing:",
                parseMode: ParseMode.Markdown, cancellationToken: ct);
        }
    }

    // ── Tashkilot nomini so'rash (kategoriya tanlangandan keyin) ──────────────
    private async Task AskTashkilotNomiAsync(
        ITelegramBotClient bot, long chatId, ConvContext conv, string kat, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var nomlar = await db.Organizations
            .Where(o => o.IsActive && o.Type.IsCitizenFacing)
            .Select(o => o.Name)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync(ct);

        if (nomlar.Count == 0)
        {
            // Tashkilot ro'yxati bo'sh — to'g'ridan-to'g'ri ism so'raladi
            conv.State = ConvState.AwaitingIsm;
            _convs[chatId] = conv;
            await AskIsmAsync(bot, chatId, ct);
            return;
        }

        conv.TashkilotNomOptions = nomlar;
        conv.State = ConvState.AwaitingTashkilotNomi;
        _convs[chatId] = conv;

        var rows = nomlar
            .Select((n, i) => new[] { InlineKeyboardButton.WithCallbackData(n, $"on_{i}") })
            .Append(new[] { InlineKeyboardButton.WithCallbackData("➡️ O'tkazib yuborish", "on_skip") })
            .ToArray();

        await bot.SendMessage(chatId,
            $"✅ Kategoriya: *{kat}*\n\n🏢 Muammo qaysi tashkilotga tegishli? (bilmasangiz o'tkazib yuboring)",
            parseMode: ParseMode.Markdown,
            replyMarkup: new InlineKeyboardMarkup(rows),
            cancellationToken: ct);
    }

    private static Task AskIsmAsync(ITelegramBotClient bot, long chatId, CancellationToken ct)
        => bot.SendMessage(chatId,
            "Iltimos, ism-familiyangizni yozing:",
            cancellationToken: ct);

    // ── Murojaat oqimini boshlash ─────────────────────────────────────────────
    private async Task StartMurojaatFlow(
        ITelegramBotClient bot, long chatId, CancellationToken ct)
    {
        _convs[chatId] = new ConvContext { State = ConvState.AwaitingKategoriya };

        // Kategoriya inline keyboard
        var rows = Kategoriyalar
            .Select(k => new[] { InlineKeyboardButton.WithCallbackData(k, $"kat_{k}") })
            .ToArray();

        await bot.SendMessage(chatId,
            "📋 *Murojaat kategoriyasini tanlang:*",
            parseMode: ParseMode.Markdown,
            replyMarkup: new InlineKeyboardMarkup(rows),
            cancellationToken: ct);
    }

    // ── Telefon raqamini solishtirish kaliti: faqat raqamlar, oxirgi 9 tasi ────
    private static string NormalizePhoneKey(string raw)
    {
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        return digits.Length >= 9 ? digits[^9..] : digits;
    }

    // ── /status — murojaatchining oxirgi murojaatlari holatini telefon bo'yicha ko'rsatish ─
    private async Task SendStatusAsync(ITelegramBotClient bot, long chatId, string telefonKey, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var key = NormalizePhoneKey(telefonKey);
        var candidates = await db.Murojaatlar
            .Where(m => m.Telefon != null)
            .OrderByDescending(m => m.KirimVaqti)
            .ToListAsync(ct);

        var mine = candidates
            .Where(m => NormalizePhoneKey(m.Telefon!) == key)
            .Take(5)
            .ToList();

        if (mine.Count == 0)
        {
            await bot.SendMessage(chatId,
                "Sizda hali murojaat topilmadi.\n\n/murojaat buyrug'i orqali yangi murojaat yuborishingiz mumkin.",
                cancellationToken: ct);
            return;
        }

        var today = DateTime.UtcNow.Date;
        var sb = new System.Text.StringBuilder("📋 *Sizning murojaatlaringiz:*\n\n");
        foreach (var m in mine)
        {
            var holatEmoji = m.Holat switch
            {
                "Hal qilindi"        => "✅",
                "Rad etildi"         => "❌",
                "Ko'rib chiqilmoqda" => "🔄",
                _                    => "⏳"
            };
            sb.Append($"{holatEmoji} *#{m.Id}* — {m.Holat}\n");
            sb.Append($"   📂 {m.Kategoriya} | 🗓 {m.KirimVaqti:dd.MM.yyyy}\n");

            if (m.Deadline.HasValue && m.Holat != "Hal qilindi" && m.Holat != "Rad etildi")
            {
                var days = (m.Deadline.Value.Date - today).Days;
                var deadlineText = days < 0 ? $"⚠️ Muddati o'tgan ({Math.Abs(days)} kun)"
                    : days == 0 ? "⏰ Bugun tugaydi"
                    : $"⏰ {days} kun qoldi";
                sb.Append($"   {deadlineText}\n");
            }

            if (!string.IsNullOrEmpty(m.JavobMatni))
                sb.Append($"   💬 Javob: {m.JavobMatni}\n");

            sb.Append('\n');
        }

        await bot.SendMessage(chatId, sb.ToString(), parseMode: ParseMode.Markdown, cancellationToken: ct);
    }

    // ── Murojaatni saqlash ────────────────────────────────────────────────────
    private async Task SaveMurojaatAsync(
        ITelegramBotClient bot, long chatId, ConvContext conv, string matn, CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var murojaat = new Murojaat
            {
                BotChatId     = chatId,
                IsmFamiliya   = conv.IsmFamiliya ?? "Noaniq",
                Telefon       = conv.Telefon,
                Matn          = matn,
                Kategoriya    = conv.Kategoriya ?? "Boshqa",
                Holat         = "Kutilmoqda",
                KirimVaqti    = DateTime.UtcNow,
                TashkilotId   = conv.TashkilotId,
                TashkilotNomi = conv.TashkilotNomi,
            };
            db.Murojaatlar.Add(murojaat);
            await db.SaveChangesAsync(ct);

            _log.LogInformation("Telegram Bot: murojaat #{Id} saqlandi (chatId={ChatId})", murojaat.Id, chatId);

            var tashkilotText = !string.IsNullOrEmpty(murojaat.TashkilotNomi)
                ? $"\n🏢 Tashkilot: {murojaat.TashkilotNomi}" : "";

            await bot.SendMessage(chatId,
                $"✅ *Murojaat qabul qilindi!*\n\n" +
                $"📌 Raqam: #{murojaat.Id}\n" +
                $"📂 Kategoriya: {murojaat.Kategoriya}\n" +
                $"👤 Ism: {murojaat.IsmFamiliya}" +
                tashkilotText +
                $"\n\nMurojaatingiz ko'rib chiqilgandan so'ng javob beriladi.\n" +
                $"Rahmat! 🙏",
                parseMode: ParseMode.Markdown,
                cancellationToken: ct);

            // Admin xabar berish (agar AdminChatId sozlangan bo'lsa)
            if (_cfg.AdminChatId > 0)
            {
                await bot.SendMessage(_cfg.AdminChatId,
                    $"🔔 *Yangi murojaat #{murojaat.Id}*\n\n" +
                    $"👤 {murojaat.IsmFamiliya}\n" +
                    $"📂 {murojaat.Kategoriya}" +
                    tashkilotText +
                    $"\n💬 {murojaat.Matn}\n\n" +
                    $"Dashboard: `/murojaat` bo'limidan ko'ring",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: ct);
            }

            // Tanlangan tashkilot rahbariga to'g'ridan-to'g'ri peer-to-peer xabar
            if (murojaat.TashkilotId.HasValue)
            {
                var org = await db.Organizations.FindAsync([murojaat.TashkilotId.Value], ct);
                if (org?.TelegramChatId.HasValue == true)
                {
                    await bot.SendMessage(org.TelegramChatId.Value,
                        $"📋 *Yangi murojaat #{murojaat.Id}*\n\n" +
                        $"👤 *Murojaatchi:* {murojaat.IsmFamiliya}\n" +
                        $"📂 *Kategoriya:* {murojaat.Kategoriya}\n\n" +
                        $"💬 {murojaat.Matn}",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: ct);
                }
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Telegram Bot: murojaat saqlashda xato");
            await bot.SendMessage(chatId,
                "❌ Xatolik yuz berdi. Iltimos, qayta urinib ko'ring.",
                cancellationToken: ct);
        }
    }

    // ── ITelegramSender: admin javobini foydalanuvchiga yuborish ──────────────
    public async Task SendReplyAsync(long chatId, string replyText, CancellationToken ct = default)
    {
        if (_bot is null || !IsConfigured) return;
        try
        {
            await _bot.SendMessage(chatId,
                $"📩 *Dashboard'dan javob:*\n\n{replyText}",
                parseMode: ParseMode.Markdown,
                cancellationToken: ct);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Telegram Bot: foydalanuvchiga javob yuborib bo'lmadi (chatId={ChatId})", chatId);
        }
    }

    // ── Polling error (v22: HandleErrorSource qo'shildi) ─────────────────────
    private Task HandlePollingErrorAsync(
        ITelegramBotClient bot, Exception ex, HandleErrorSource source, CancellationToken ct)
    {
        var msg = ex is ApiRequestException api
            ? $"Telegram API xato [{api.ErrorCode}]: {api.Message}"
            : ex.Message;
        _log.LogWarning("Telegram Bot polling xato [{Source}]: {Msg}", source, msg);
        _lastErrorAt = DateTime.UtcNow;
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts is not null)
        {
            await _cts.CancelAsync();
            _cts.Dispose();
        }
    }
}

// ── No-op sender (bot sozlanmagan holat uchun) ────────────────────────────────
public class NoOpTelegramSender : ITelegramSender
{
    public bool IsConfigured => false;
    public bool IsHealthy => false;
    public DateTime? LastErrorAt => null;
    public Task SendReplyAsync(long chatId, string replyText, CancellationToken ct = default)
        => Task.CompletedTask;
}
