// backend/SmartCity.Api/Features/Murojaatlar/MurojaatEndpoints.cs
using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.Murojaatlar;

// ── DTOs ─────────────────────────────────────────────────────────────────────
record MurojaatDto(
    int      Id,
    string   IsmFamiliya,
    string?  Telefon,
    string   Matn,
    string   Kategoriya,
    string   Holat,
    string?  JavobMatni,
    DateTime?JavobVaqti,
    DateTime KirimVaqti,
    long?    BotChatId
);

record MurojaatStatsDto(
    int Total,
    int Kutilmoqda,
    int KoribChiqilmoqda,
    int HalQilindi,
    int RadEtildi,
    Dictionary<string, int> ByKategoriya
);

record CreateMurojaatRequest(
    string  IsmFamiliya,
    string? Telefon,
    string  Matn,
    string  Kategoriya,
    long?   BotChatId
);

record ReplyMurojaatRequest(
    string JavobMatni,
    string Holat   // Ko'rib chiqilmoqda | Hal qilindi | Rad etildi
);

// ── Endpoint Registration ─────────────────────────────────────────────────────
public static class MurojaatEndpoints
{
    public static void MapMurojaatEndpoints(this IEndpointRouteBuilder app)
    {
        // ── GET /api/murojaatlar — ro'yxat (filter + pagination) ─────────
        app.MapGet("/", async (
            AppDbContext db,
            string? holat,
            string? kategoriya,
            string? search,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default) =>
        {
            var q = db.Murojaatlar.AsNoTracking().OrderByDescending(m => m.KirimVaqti).AsQueryable();

            if (!string.IsNullOrEmpty(holat))
                q = q.Where(m => m.Holat == holat);
            if (!string.IsNullOrEmpty(kategoriya))
                q = q.Where(m => m.Kategoriya == kategoriya);
            if (!string.IsNullOrEmpty(search))
                q = q.Where(m => m.IsmFamiliya.Contains(search) || m.Matn.Contains(search));

            var total = await q.CountAsync(ct);
            var items = await q
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => new MurojaatDto(
                    m.Id, m.IsmFamiliya, m.Telefon, m.Matn,
                    m.Kategoriya, m.Holat,
                    m.JavobMatni, m.JavobVaqti, m.KirimVaqti, m.BotChatId))
                .ToListAsync(ct);

            return Results.Ok(new
            {
                items,
                total,
                page,
                pageSize,
                totalPages = (int)Math.Ceiling(total / (double)pageSize)
            });
        }).RequireAuthorization("OperatorUp");

        // ── GET /api/murojaatlar/stats ───────────────────────────────────
        app.MapGet("/stats", async (AppDbContext db, CancellationToken ct) =>
        {
            var all = await db.Murojaatlar.AsNoTracking().ToListAsync(ct);
            var byKat = all.GroupBy(m => m.Kategoriya)
                           .ToDictionary(g => g.Key, g => g.Count());
            return Results.Ok(new MurojaatStatsDto(
                Total:              all.Count,
                Kutilmoqda:         all.Count(m => m.Holat == "Kutilmoqda"),
                KoribChiqilmoqda:   all.Count(m => m.Holat == "Ko'rib chiqilmoqda"),
                HalQilindi:         all.Count(m => m.Holat == "Hal qilindi"),
                RadEtildi:          all.Count(m => m.Holat == "Rad etildi"),
                ByKategoriya:       byKat
            ));
        }).RequireAuthorization("OperatorUp");

        // ── GET /api/murojaatlar/:id ─────────────────────────────────────
        app.MapGet("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var m = await db.Murojaatlar.FindAsync([id], ct);
            if (m is null) return Results.NotFound();
            return Results.Ok(new MurojaatDto(
                m.Id, m.IsmFamiliya, m.Telefon, m.Matn,
                m.Kategoriya, m.Holat,
                m.JavobMatni, m.JavobVaqti, m.KirimVaqti, m.BotChatId));
        }).RequireAuthorization("OperatorUp");

        // ── POST /api/murojaatlar — yangi murojaat yaratish ─────────────
        // (Telegram bot yoki admin panel orqali)
        app.MapPost("/", async (CreateMurojaatRequest req, AppDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.IsmFamiliya) || string.IsNullOrWhiteSpace(req.Matn))
                return Results.BadRequest(new { message = "Ism va matn majburiy" });

            var m = new Murojaat
            {
                BotChatId   = req.BotChatId,
                IsmFamiliya = req.IsmFamiliya.Trim(),
                Telefon     = req.Telefon?.Trim(),
                Matn        = req.Matn.Trim(),
                Kategoriya  = req.Kategoriya,
                Holat       = "Kutilmoqda",
                KirimVaqti  = DateTime.UtcNow,
            };
            db.Murojaatlar.Add(m);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/murojaatlar/{m.Id}", new { m.Id, message = "Murojaat qabul qilindi" });
        }); // Auth yo'q — bot ham qo'ya oladi

        // ── PUT /api/murojaatlar/:id/javob — javob yozish ───────────────
        app.MapPut("/{id:int}/javob", async (
            int id,
            ReplyMurojaatRequest req,
            AppDbContext db,
            HttpContext ctx,
            ITelegramSender telegram,
            CancellationToken ct) =>
        {
            var m = await db.Murojaatlar.FindAsync([id], ct);
            if (m is null) return Results.NotFound();
            if (string.IsNullOrWhiteSpace(req.JavobMatni))
                return Results.BadRequest(new { message = "Javob matni bo'sh bo'lishi mumkin emas" });

            var validHolat = new[] { "Ko'rib chiqilmoqda", "Hal qilindi", "Rad etildi" };
            if (!validHolat.Contains(req.Holat))
                return Results.BadRequest(new { message = "Noto'g'ri holat" });

            m.JavobMatni   = req.JavobMatni.Trim();
            m.JavobVaqti   = DateTime.UtcNow;
            m.Holat        = req.Holat;
            m.JavobBerganId = int.TryParse(
                ctx.User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")?.Value,
                out var uid) ? uid : null;

            await db.SaveChangesAsync(ct);

            // Agar foydalanuvchi Telegram orqali murojaat qoldirgan bo'lsa — javob yuboriladi
            if (m.BotChatId.HasValue && telegram.IsConfigured)
            {
                var holatText = req.Holat switch
                {
                    "Hal qilindi"        => "✅ Hal qilindi",
                    "Rad etildi"         => "❌ Rad etildi",
                    "Ko'rib chiqilmoqda" => "🔄 Ko'rib chiqilmoqda",
                    _                    => req.Holat
                };
                await telegram.SendReplyAsync(
                    m.BotChatId.Value,
                    $"Murojaat #{m.Id} bo'yicha javob:\n\n{req.JavobMatni}\n\nHolat: {holatText}",
                    ct);
            }

            return Results.Ok(new { message = "Javob saqlandi", holat = m.Holat });
        }).RequireAuthorization("OperatorUp");

        // ── PATCH /api/murojaatlar/:id/holat — faqat holat o'zgartirish ─
        app.MapPatch("/{id:int}/holat", async (
            int id,
            string holat,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var m = await db.Murojaatlar.FindAsync([id], ct);
            if (m is null) return Results.NotFound();
            m.Holat = holat;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { holat });
        }).RequireAuthorization("OperatorUp");

        // ── DELETE /api/murojaatlar/:id — soft delete ───────────────────
        app.MapDelete("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var m = await db.Murojaatlar.FindAsync([id], ct);
            if (m is null) return Results.NotFound();
            m.IsDeleted = true;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("AdminUp");
    }
}
