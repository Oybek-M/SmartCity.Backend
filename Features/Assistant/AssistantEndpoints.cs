using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;

namespace SmartCity.Api.Features.Assistant;

/// <summary>
/// Sun'iy intellekt assistent — mavjud ma'lumotlar asosida savollarga javob beradi.
/// Tashqi AI API kerak emas: DB dan real vaqt ma'lumotlarini o'qib,
/// O'zbek tilida matnli javob qaytaradi.
/// </summary>
public static class AssistantEndpoints
{
    public static RouteGroupBuilder MapAssistantEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/chat", Chat).RequireAuthorization("AllAuthenticated");
        group.MapGet("/quick-questions", QuickQuestions);
        return group;
    }

    // ── Tezkor savollar ro'yxati (UI uchun) ──────────────────────────────────
    private static IResult QuickQuestions() => Results.Ok(new[]
    {
        "Nechta sensor bor?",
        "Qancha sensor oflayn?",
        "Aktiv ogohlantirishlar?",
        "O'rtacha harorat qancha?",
        "Qancha bino bor?",
        "So'nggi murojaatlar?",
        "Tizim holati qanday?",
        "Qaysi binoda ko'p sensor?",
        "Kritik signallar bormi?",
        "Onlayn sensorlar foizi?",
    });

    // ── Asosiy chat logikasi ──────────────────────────────────────────────────
    private static async Task<IResult> Chat(ChatRequest req, AppDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Message))
            return Results.BadRequest(new { error = "Xabar bo'sh bo'lishi mumkin emas" });

        var msg   = req.Message.Trim().ToLower();
        var reply = await BuildReplyAsync(msg, db, ct);

        return Results.Ok(new ChatResponse(
            Reply:     reply.Text,
            DataType:  reply.DataType,
            Data:      reply.Data,
            Timestamp: DateTime.UtcNow
        ));
    }

    // ── Intent aniqlash + javob yaratish ─────────────────────────────────────
    private static async Task<ReplyResult> BuildReplyAsync(string msg, AppDbContext db, CancellationToken ct)
    {
        // ── Sensor statistikasi ───────────────────────────────────────────────
        if (Contains(msg, "sensor", "datchik", "qurilma"))
        {
            if (Contains(msg, "oflayn", "offline", "ishlamay", "o'chiq", "o'chgan"))
                return await OfflineSensorsReply(db, ct);

            if (Contains(msg, "harorat", "temp", "issiq", "sovuq"))
                return await TemperatureReply(db, ct);

            if (Contains(msg, "namlik", "namq", "humidity"))
                return await HumidityReply(db, ct);

            if (Contains(msg, "onlayn", "online", "aktiv", "ishlayap"))
                return await OnlineSensorsReply(db, ct);

            return await SensorStatsReply(db, ct);
        }

        // ── O'rtacha ko'rsatkichlar ───────────────────────────────────────────
        if (Contains(msg, "harorat", "temp", "issiq", "sovuq"))
            return await TemperatureReply(db, ct);

        if (Contains(msg, "namlik", "namq", "humidity"))
            return await HumidityReply(db, ct);

        // ── Ogohlantirishlar ──────────────────────────────────────────────────
        if (Contains(msg, "ogohlantirish", "signal", "xavf", "alert", "kritik", "muammo"))
            return await AlertsReply(db, msg, ct);

        // ── Binolar ───────────────────────────────────────────────────────────
        if (Contains(msg, "bino", "building", "ko'p sensor", "qaysi bino"))
            return await BuildingsReply(db, msg, ct);

        // ── Tashkilotlar ──────────────────────────────────────────────────────
        if (Contains(msg, "tashkilot", "org", "muassasa"))
            return await OrgsReply(db, ct);

        // ── Murojaatlar ───────────────────────────────────────────────────────
        if (Contains(msg, "murojaat", "shikoyat", "fuqaro", "ariza"))
            return await MurojaatReply(db, ct);

        // ── Tizim holati ──────────────────────────────────────────────────────
        if (Contains(msg, "holat", "status", "tizim", "umumiy", "salom", "xayr", "assalomu"))
            return await SystemStatusReply(db, ct);

        // ── Onlayn % ─────────────────────────────────────────────────────────
        if (Contains(msg, "foiz", "necha foiz", "onlayn", "online", "%"))
            return await OnlineSensorsReply(db, ct);

        // Default — umumiy statistika ─────────────────────────────────────────
        return await SystemStatusReply(db, ct);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Reply builders
    // ═══════════════════════════════════════════════════════════════════════════

    private static async Task<ReplyResult> SensorStatsReply(AppDbContext db, CancellationToken ct)
    {
        var total   = await db.Sensors.CountAsync(ct);
        var online  = await db.Sensors.CountAsync(
            s => s.IsActive && s.LastSeenAt.HasValue &&
                 DateTime.UtcNow - s.LastSeenAt.Value < TimeSpan.FromMinutes(5), ct);
        var offline = total - online;
        var pct     = total > 0 ? Math.Round(online * 100.0 / total, 1) : 0;

        var byType = await db.Sensors
            .GroupBy(s => s.SensorType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var typeStr = string.Join(", ", byType.Select(t => $"{t.Type}: {t.Count} ta"));

        return new ReplyResult(
            Text: $"""
                   📊 **Sensor statistikasi:**

                   • Jami sensorlar: **{total} ta**
                   • Onlayn (aktiv): **{online} ta** ({pct}%)
                   • Oflayn: **{offline} ta**

                   Tur bo'yicha: {typeStr}

                   {(offline > 0 ? $"⚠️ {offline} ta sensor hozirda javob bermayapti." : "✅ Barcha sensorlar ishlayapti!")}
                   """,
            DataType: "sensor-stats",
            Data: new { total, online, offline, pct, byType }
        );
    }

    private static async Task<ReplyResult> OfflineSensorsReply(AppDbContext db, CancellationToken ct)
    {
        var cutoff  = DateTime.UtcNow - TimeSpan.FromMinutes(5);
        var offline = await db.Sensors
            .Where(s => !s.IsDeleted && s.IsActive &&
                        (!s.LastSeenAt.HasValue || s.LastSeenAt < cutoff))
            .OrderByDescending(s => s.LastSeenAt)
            .Take(10)
            .Select(s => new { s.SerialNumber, s.SensorType, s.LastSeenAt })
            .ToListAsync(ct);

        var total = await db.Sensors.CountAsync(
            s => !s.IsDeleted && s.IsActive &&
                 (!s.LastSeenAt.HasValue || s.LastSeenAt < cutoff), ct);

        if (total == 0)
            return new ReplyResult("✅ Barish yaxshi — hozirda oflayn sensor yo'q!", "ok", null);

        var list = string.Join("\n", offline.Select((s, i) =>
        {
            var ago = s.LastSeenAt.HasValue
                ? $"(so'nggi: {FormatAgo(s.LastSeenAt.Value)})"
                : "(hech qachon ko'rinmagan)";
            return $"  {i + 1}. {s.SerialNumber} [{s.SensorType}] {ago}";
        }));

        var moreText = total > 10 ? $"\n  ...va yana {total - 10} ta" : "";
        return new ReplyResult(
            Text: $"⚠️ **Oflayn sensorlar: {total} ta**\n\n{list}{moreText}\n\n" +
                  "Ushbu sensorlar so'nggi 5 daqiqa ichida javob bermagan.",
            DataType: "offline-sensors",
            Data: new { total, sensors = offline }
        );
    }

    private static async Task<ReplyResult> OnlineSensorsReply(AppDbContext db, CancellationToken ct)
    {
        var total  = await db.Sensors.CountAsync(s => !s.IsDeleted, ct);
        var online = await db.Sensors.CountAsync(
            s => !s.IsDeleted && s.IsActive && s.LastSeenAt.HasValue &&
                 DateTime.UtcNow - s.LastSeenAt.Value < TimeSpan.FromMinutes(5), ct);
        var pct = total > 0 ? Math.Round(online * 100.0 / total, 1) : 0;
        var offline = total - online;

        var emoji = pct >= 90 ? "🟢" : pct >= 70 ? "🟡" : "🔴";

        return new ReplyResult(
            Text: $"""
                   {emoji} **Sensor onlayn holati:**

                   • Onlayn: **{online}/{total}** ({pct}%)
                   • Oflayn: {offline} ta

                   {(pct >= 90 ? "Tizim yaxshi ishlayapti!" : pct >= 70 ? "Ba'zi sensorlarga e'tibor kerak." : "Ko'p sensorlar oflayn — texnik xizmat zarur!")}
                   """,
            DataType: "online-stats",
            Data: new { total, online, offline, pct }
        );
    }

    private static async Task<ReplyResult> TemperatureReply(AppDbContext db, CancellationToken ct)
    {
        var readings = await db.SensorReadings
            .Where(r => r.RecordedAt > DateTime.UtcNow.AddHours(-24) && r.Temperature.HasValue)
            .Select(r => r.Temperature!.Value)
            .ToListAsync(ct);

        if (readings.Count == 0)
            return new ReplyResult("📊 So'nggi 24 soat ichida harorat ma'lumoti topilmadi.", "no-data", null);

        var avg = Math.Round(readings.Average(), 1);
        var min = Math.Round(readings.Min(), 1);
        var max = Math.Round(readings.Max(), 1);

        return new ReplyResult(
            Text: $"""
                   🌡️ **So'nggi 24 soat harorat:**

                   • O'rtacha: **{avg}°C**
                   • Minimal: {min}°C
                   • Maksimal: {max}°C
                   • O'qishlar soni: {readings.Count}

                   {(avg > 28 ? "⚠️ O'rtacha harorat yuqori!" : avg < 15 ? "❄️ O'rtacha harorat past!" : "✅ Harorat me'yorda.")}
                   """,
            DataType: "temperature",
            Data: new { avg, min, max, count = readings.Count }
        );
    }

    private static async Task<ReplyResult> HumidityReply(AppDbContext db, CancellationToken ct)
    {
        var readings = await db.SensorReadings
            .Where(r => r.RecordedAt > DateTime.UtcNow.AddHours(-24) && r.Humidity.HasValue)
            .Select(r => r.Humidity!.Value)
            .ToListAsync(ct);

        if (readings.Count == 0)
            return new ReplyResult("📊 So'nggi 24 soat ichida namlik ma'lumoti topilmadi.", "no-data", null);

        var avg = Math.Round(readings.Average(), 1);
        var min = Math.Round(readings.Min(), 1);
        var max = Math.Round(readings.Max(), 1);

        return new ReplyResult(
            Text: $"""
                   💧 **So'nggi 24 soat namlik:**

                   • O'rtacha: **{avg}%**
                   • Minimal: {min}%
                   • Maksimal: {max}%
                   • O'qishlar soni: {readings.Count}

                   {(avg > 80 ? "⚠️ Namlik juda yuqori!" : avg < 30 ? "⚠️ Namlik past!" : "✅ Namlik me'yorda.")}
                   """,
            DataType: "humidity",
            Data: new { avg, min, max, count = readings.Count }
        );
    }

    private static async Task<ReplyResult> AlertsReply(AppDbContext db, string msg, CancellationToken ct)
    {
        var isKritik = Contains(msg, "kritik");
        var query    = db.Alerts.Where(a => !a.IsResolved);
        if (isKritik) query = query.Where(a => a.Severity == "critical");

        var total    = await query.CountAsync(ct);
        var critical = await db.Alerts.CountAsync(a => !a.IsResolved && a.Severity == "CRITICAL", ct);
        var high     = await db.Alerts.CountAsync(a => !a.IsResolved && a.Severity == "WARNING",  ct);
        var medium   = await db.Alerts.CountAsync(a => !a.IsResolved && a.Severity == "INFO",     ct);

        if (total == 0)
            return new ReplyResult("✅ Hozirda aktiv ogohlantirish yo'q!", "ok", null);

        return new ReplyResult(
            Text: $"""
                   🔔 **Aktiv ogohlantirishlar: {total} ta**

                   • 🔴 Kritik: **{critical} ta**
                   • 🟠 Yuqori: {high} ta
                   • 🟡 O'rta: {medium} ta

                   {(critical > 0 ? $"⚠️ {critical} ta kritik signal darhol e'tiborni talab qiladi!" : "Ko'rib chiqish tavsiya etiladi.")}
                   """,
            DataType: "alerts",
            Data: new { total, critical, high, medium }
        );
    }

    private static async Task<ReplyResult> BuildingsReply(AppDbContext db, string msg, CancellationToken ct)
    {
        var total  = await db.Buildings.CountAsync(ct);
        var active = await db.Buildings.CountAsync(b => b.IsActive, ct);

        // Qaysi binoda ko'p sensor?
        var topBuildings = await db.Buildings
            .Include(b => b.Rooms).ThenInclude(r => r.Sensors)
            .OrderByDescending(b => b.Rooms.SelectMany(r => r.Sensors).Count())
            .Take(5)
            .Select(b => new
            {
                b.Name,
                SensorCount = b.Rooms.SelectMany(r => r.Sensors).Count(),
                ActiveSensors = b.Rooms.SelectMany(r => r.Sensors)
                    .Count(s => s.IsActive && s.LastSeenAt.HasValue &&
                                DateTime.UtcNow - s.LastSeenAt.Value < TimeSpan.FromMinutes(5))
            })
            .ToListAsync(ct);

        var topStr = string.Join("\n", topBuildings.Select((b, i) =>
            $"  {i + 1}. {b.Name} — {b.SensorCount} ta sensor ({b.ActiveSensors} aktiv)"));

        return new ReplyResult(
            Text: $"🏢 **Binolar statistikasi:**\n\n" +
                  $"• Jami binolar: **{total} ta**\n" +
                  $"• Aktiv: {active} ta\n\n" +
                  $"**Eng ko'p sensorli binolar:**\n{topStr}",
            DataType: "buildings",
            Data: new { total, active, topBuildings }
        );
    }

    private static async Task<ReplyResult> OrgsReply(AppDbContext db, CancellationToken ct)
    {
        var total  = await db.Organizations.CountAsync(ct);
        var active = await db.Organizations.CountAsync(o => o.IsActive, ct);

        return new ReplyResult(
            Text: $"""
                   🏛️ **Tashkilotlar:**

                   • Jami: **{total} ta**
                   • Aktiv: {active} ta

                   Barcha tashkilotlarni ko'rish uchun "Tashkilotlar" bo'limiga o'ting.
                   """,
            DataType: "orgs",
            Data: new { total, active }
        );
    }

    private static async Task<ReplyResult> MurojaatReply(AppDbContext db, CancellationToken ct)
    {
        var total        = await db.Murojaatlar.CountAsync(ct);
        var kutilmoqda   = await db.Murojaatlar.CountAsync(m => m.Holat == "Kutilmoqda", ct);
        var korib        = await db.Murojaatlar.CountAsync(m => m.Holat == "Ko'rib chiqilmoqda", ct);
        var hal          = await db.Murojaatlar.CountAsync(m => m.Holat == "Hal qilindi", ct);

        return new ReplyResult(
            Text: $"""
                   📨 **Fuqaro murojaatlari:**

                   • Jami murojaatlar: **{total} ta**
                   • Kutilmoqda: {kutilmoqda} ta
                   • Ko'rib chiqilmoqda: {korib} ta
                   • Hal qilindi: {hal} ta

                   {(kutilmoqda > 0 ? $"⏳ {kutilmoqda} ta murojaat javob kutmoqda." : "✅ Barcha murojaatlar ko'rib chiqilgan!")}
                   """,
            DataType: "murojaatlar",
            Data: new { total, kutilmoqda, korib, hal }
        );
    }

    private static async Task<ReplyResult> SystemStatusReply(AppDbContext db, CancellationToken ct)
    {
        var sensors    = await db.Sensors.CountAsync(s => !s.IsDeleted, ct);
        var online     = await db.Sensors.CountAsync(
            s => !s.IsDeleted && s.IsActive && s.LastSeenAt.HasValue &&
                 DateTime.UtcNow - s.LastSeenAt.Value < TimeSpan.FromMinutes(5), ct);
        var alerts     = await db.Alerts.CountAsync(a => !a.IsResolved, ct);
        var critical   = await db.Alerts.CountAsync(a => !a.IsResolved && a.Severity == "CRITICAL", ct);
        var buildings  = await db.Buildings.CountAsync(ct);
        var orgs       = await db.Organizations.CountAsync(ct);
        var pct        = sensors > 0 ? Math.Round(online * 100.0 / sensors, 1) : 0;

        var statusEmoji = critical > 0 ? "🔴" : alerts > 0 ? "🟡" : "🟢";
        var statusText  = critical > 0 ? "Kritik muammolar bor!" : alerts > 0 ? "Ba'zi signallar bor" : "Tizim normal ishlayapti";

        return new ReplyResult(
            Text: $"""
                   {statusEmoji} **SmartCity tizim holati:**

                   🏢 Tashkilotlar: {orgs} ta | Binolar: {buildings} ta
                   📡 Sensorlar: {sensors} ta ({online} onlayn — {pct}%)
                   🔔 Signallar: {alerts} ta {(critical > 0 ? $"({critical} kritik)" : "")}

                   **Holat:** {statusText}

                   Batafsil ma'lumot uchun savol bering yoki quyidagi tugmalardan foydalaning.
                   """,
            DataType: "system-status",
            Data: new { sensors, online, pct, alerts, critical, buildings, orgs }
        );
    }

    // ── Yordamchi ─────────────────────────────────────────────────────────────
    private static bool Contains(string msg, params string[] keywords)
        => keywords.Any(k => msg.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static string FormatAgo(DateTime dt)
    {
        var diff = DateTime.UtcNow - dt;
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes} daqiqa oldin";
        if (diff.TotalHours   < 24) return $"{(int)diff.TotalHours} soat oldin";
        return $"{(int)diff.TotalDays} kun oldin";
    }
}

// ── DTOs ──────────────────────────────────────────────────────────────────────
public record ChatRequest(string Message);
public record ChatResponse(string Reply, string DataType, object? Data, DateTime Timestamp);
internal record ReplyResult(string Text, string DataType, object? Data);
