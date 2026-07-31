// backend/SmartCity.Api/Features/Murojaatlar/MurojaatEndpoints.cs
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;
using System.Text.Json;

namespace SmartCity.Api.Features.Murojaatlar;

// ── DTOs ─────────────────────────────────────────────────────────────────────
record MurojaatDto(
    int       Id,
    string    IsmFamiliya,
    string?   Telefon,
    string    Matn,
    string    Kategoriya,
    string    Holat,
    string?   JavobMatni,
    DateTime? JavobVaqti,
    DateTime  KirimVaqti,
    long?     BotChatId,
    int?      MfyId,
    string?   MfyNomi,
    int?      TashkilotId,
    string?   TashkilotNomi,
    DateTime? Deadline
);

record MurojaatStatsDto(
    int Total,
    int Kutilmoqda,
    int KoribChiqilmoqda,
    int HalQilindi,
    int RadEtildi,
    int MuddatiOtgan,
    Dictionary<string, int> ByTashkilot
);

record CreateMurojaatRequest(
    string    IsmFamiliya,
    string?   Telefon,
    string    Matn,
    string    Kategoriya,
    long?     BotChatId,
    int?      MfyId,
    string?   MfyNomi,
    int?      TashkilotId,
    string?   TashkilotNomi,
    DateTime? Deadline
);

record ReplyMurojaatRequest(
    string JavobMatni,
    string Holat   // Ko'rib chiqilmoqda | Hal qilindi | Rad etildi
);

record MfyItemDto(int Id, string Name, string District, bool IsActive);

record CreateMfyRequest(string Name, string District);
record UpdateMfyRequest(string? Name, string? District, bool? IsActive);

record SeedMfyResult(int Inserted, int Updated, int Deactivated, int TotalGeoJsonFeatures);

record GeoFeatureProps(string n, string d);
record GeoFeature(GeoFeatureProps properties);
record GeoFeatureCollection(List<GeoFeature> features);

// ── Endpoint Registration ─────────────────────────────────────────────────────
public static class MurojaatEndpoints
{
    private const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    // Org-scoped foydalanuvchi uchun ruxsat etilgan TashkilotId'ni topadi (null = cheklovsiz global admin).
    // ok=false bo'lsa — foydalanuvchi hech qanday tashkilotga biriktirilmagan, hech narsa ko'rsatilmaydi.
    private static (bool ok, int? orgId) ResolveScope(ClaimsPrincipal user)
    {
        if (user.IsGlobalAdmin()) return (true, null);
        var orgId = user.GetOrgId();
        return (orgId.HasValue, orgId);
    }

    public static void MapMurojaatEndpoints(this IEndpointRouteBuilder app)
    {
        // ── GET /api/murojaatlar/mfylar — MFY dropdown (barcha modul/rol uchun umumiy lookup) ──
        // includeInactive=true — faqat MFY boshqaruv sahifasi uchun (nofaollarni ham ko'rsatadi)
        // MUHIM: includeInactive'ga "= false" default qiymati berilishi shart — aks holda Minimal API
        // buni majburiy query parametr deb hisoblaydi va mavjud chaqiruvchilar (param yubormaydigan
        // MurojaatPage/TozaHududPage/OrganizationsPage) 400 Bad Request oladi.
        app.MapGet("/mfylar", async (AppDbContext db, bool includeInactive = false, CancellationToken ct = default) =>
        {
            var q = db.Mfylar.AsNoTracking().AsQueryable();
            if (!includeInactive) q = q.Where(x => x.IsActive);

            var list = await q
                .OrderBy(x => x.District)
                .ThenBy(x => x.Name)
                .Select(x => new MfyItemDto(x.Id, x.Name, x.District, x.IsActive))
                .ToListAsync(ct);
            return Results.Ok(list);
        }).RequireAuthorization("AllAuthenticated");

        // ── POST /api/murojaatlar/mfylar — yangi MFY qo'shish ────────────
        app.MapPost("/mfylar", async (CreateMfyRequest req, AppDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.District))
                return Results.BadRequest(new { message = "Nom va tuman majburiy" });
            if (req.Name.Length > 200 || req.District.Length > 100)
                return Results.BadRequest(new { message = "Nom (max 200) yoki tuman (max 100) juda uzun" });

            var mfy = new Mfy { Name = req.Name.Trim(), District = req.District.Trim(), IsActive = true };
            db.Mfylar.Add(mfy);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/murojaatlar/mfylar/{mfy.Id}", new MfyItemDto(mfy.Id, mfy.Name, mfy.District, mfy.IsActive));
        }).RequireAuthorization("OperatorUp");

        // ── PUT /api/murojaatlar/mfylar/:id — MFY tahrirlash ─────────────
        app.MapPut("/mfylar/{id:int}", async (int id, UpdateMfyRequest req, AppDbContext db, CancellationToken ct) =>
        {
            var mfy = await db.Mfylar.FindAsync([id], ct);
            if (mfy is null) return Results.NotFound();

            if (!string.IsNullOrWhiteSpace(req.Name))
            {
                if (req.Name.Length > 200) return Results.BadRequest(new { message = "Nom 200 belgidan oshmasligi kerak" });
                mfy.Name = req.Name.Trim();
            }
            if (!string.IsNullOrWhiteSpace(req.District))
            {
                if (req.District.Length > 100) return Results.BadRequest(new { message = "Tuman 100 belgidan oshmasligi kerak" });
                mfy.District = req.District.Trim();
            }
            if (req.IsActive.HasValue) mfy.IsActive = req.IsActive.Value;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new MfyItemDto(mfy.Id, mfy.Name, mfy.District, mfy.IsActive));
        }).RequireAuthorization("OperatorUp");

        // ── DELETE /api/murojaatlar/mfylar/:id — faolsizlantirish (IsActive=false) ─
        app.MapDelete("/mfylar/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var mfy = await db.Mfylar.FindAsync([id], ct);
            if (mfy is null) return Results.NotFound();

            mfy.IsActive = false;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("OperatorUp");

        // ── POST /api/murojaatlar/mfylar/seed-from-geojson — bir martalik seed ──
        // Vircity.uz'dan ekstraksiya qilingan 899 ta haqiqiy MFY bilan bazani yangilaydi.
        // Mavjud yozuvlar ID'si o'zgarmaydi (FK xavfsizligi), 899 tada yo'q eski
        // yozuvlar o'chirilmaydi, faqat IsActive=false qilinadi.
        app.MapPost("/mfylar/seed-from-geojson", async (AppDbContext db, CancellationToken ct) =>
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Data", "GeoJson", "andijon_mahallas.geojson");
            if (!File.Exists(path))
                return Results.Problem($"GeoJSON fayl topilmadi: {path}", statusCode: 500);

            await using var fs = File.OpenRead(path);
            var collection = await JsonSerializer.DeserializeAsync<GeoFeatureCollection>(fs,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, ct);
            if (collection is null || collection.features.Count == 0)
                return Results.Problem("GeoJSON bo'sh yoki o'qib bo'lmadi", statusCode: 500);

            var allMfy = await db.Mfylar.ToListAsync(ct);
            var mfyDict = allMfy.ToDictionary(m => (m.Name, m.District));
            var matched = new HashSet<(string Name, string District)>();
            int inserted = 0, updated = 0;

            foreach (var f in collection.features)
            {
                var name = f.properties.n?.Trim();
                var district = f.properties.d?.Trim();
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(district)) continue;

                matched.Add((name, district));
                var existing = mfyDict.TryGetValue((name, district), out var found) ? found : null;
                if (existing is not null)
                {
                    if (!existing.IsActive) { existing.IsActive = true; updated++; }
                }
                else
                {
                    var newMfy = new Mfy { Name = name, District = district, IsActive = true };
                    db.Mfylar.Add(newMfy);
                    allMfy.Add(newMfy);
                    mfyDict[(name, district)] = newMfy;
                    inserted++;
                }
            }

            int deactivated = 0;
            foreach (var m in allMfy.Where(m => m.IsActive))
            {
                if (!matched.Contains((m.Name, m.District)))
                {
                    m.IsActive = false;
                    deactivated++;
                }
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new SeedMfyResult(inserted, updated, deactivated, collection.features.Count));
        }).RequireAuthorization("AdminUp");

        // ── GET /api/murojaatlar — ro'yxat (filter + pagination) ─────────
        app.MapGet("/", async (
            AppDbContext db,
            ClaimsPrincipal user,
            string? holat,
            string? kategoriya,
            string? tashkilot,
            string? search,
            bool overdue = false,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(new { items = Array.Empty<MurojaatDto>(), total = 0, page, pageSize, totalPages = 0 });

            var q = db.Murojaatlar.AsNoTracking().OrderByDescending(m => m.KirimVaqti).AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(m => m.TashkilotId == scopeOrgId.Value);

            if (!string.IsNullOrEmpty(holat))
                q = q.Where(m => m.Holat == holat);
            if (!string.IsNullOrEmpty(kategoriya))
                q = q.Where(m => m.Kategoriya == kategoriya);
            if (!string.IsNullOrEmpty(tashkilot))
                q = q.Where(m => m.TashkilotNomi == tashkilot);
            if (overdue)
            {
                var now = DateTime.UtcNow;
                q = q.Where(m => m.Deadline != null && m.Deadline < now
                               && m.Holat != "Hal qilindi" && m.Holat != "Rad etildi");
            }
            if (!string.IsNullOrEmpty(search))
                q = q.Where(m => m.IsmFamiliya.Contains(search) || m.Matn.Contains(search));

            var total = await q.CountAsync(ct);
            var items = await q
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => new MurojaatDto(
                    m.Id, m.IsmFamiliya, m.Telefon, m.Matn,
                    m.Kategoriya, m.Holat,
                    m.JavobMatni, m.JavobVaqti, m.KirimVaqti, m.BotChatId,
                    m.MfyId, m.MfyNomi, m.TashkilotId, m.TashkilotNomi, m.Deadline))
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
        app.MapGet("/stats", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Ok(new MurojaatStatsDto(0, 0, 0, 0, 0, 0, new Dictionary<string, int>()));

            var q = db.Murojaatlar.AsNoTracking().AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(m => m.TashkilotId == scopeOrgId.Value);

            var all = await q.ToListAsync(ct);
            var byTashkilot = all.GroupBy(m => m.TashkilotNomi ?? "Noma'lum")
                                 .ToDictionary(g => g.Key, g => g.Count());
            var now = DateTime.UtcNow;
            return Results.Ok(new MurojaatStatsDto(
                Total:              all.Count,
                Kutilmoqda:         all.Count(m => m.Holat == "Kutilmoqda"),
                KoribChiqilmoqda:   all.Count(m => m.Holat == "Ko'rib chiqilmoqda"),
                HalQilindi:         all.Count(m => m.Holat == "Hal qilindi"),
                RadEtildi:          all.Count(m => m.Holat == "Rad etildi"),
                MuddatiOtgan:       all.Count(m => m.Deadline.HasValue && m.Deadline.Value < now
                                                 && m.Holat != "Hal qilindi" && m.Holat != "Rad etildi"),
                ByTashkilot:        byTashkilot
            ));
        }).RequireAuthorization("OperatorUp");

        // ── GET /api/murojaatlar/export/excel ───────────────────────────
        app.MapGet("/export/excel", async (
            AppDbContext db,
            ClaimsPrincipal user,
            string? holat,
            string? kategoriya,
            string? tashkilot,
            string? search,
            bool overdue = false,
            CancellationToken ct = default) =>
        {
            var (ok, scopeOrgId) = ResolveScope(user);
            if (!ok) return Results.Forbid();

            var q = db.Murojaatlar.AsNoTracking().OrderByDescending(m => m.KirimVaqti).AsQueryable();
            if (scopeOrgId.HasValue) q = q.Where(m => m.TashkilotId == scopeOrgId.Value);

            if (!string.IsNullOrEmpty(holat))
                q = q.Where(m => m.Holat == holat);
            if (!string.IsNullOrEmpty(kategoriya))
                q = q.Where(m => m.Kategoriya == kategoriya);
            if (!string.IsNullOrEmpty(tashkilot))
                q = q.Where(m => m.TashkilotNomi == tashkilot);
            if (overdue)
            {
                var now = DateTime.UtcNow;
                q = q.Where(m => m.Deadline != null && m.Deadline < now
                               && m.Holat != "Hal qilindi" && m.Holat != "Rad etildi");
            }
            if (!string.IsNullOrEmpty(search))
                q = q.Where(m => m.IsmFamiliya.Contains(search) || m.Matn.Contains(search));

            var rows = await q.ToListAsync(ct);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Murojaatlar");
            string[] hdrs = [
                "#", "Ism Familiya", "Telefon", "MFY", "Tashkilot",
                "Kategoriya", "Matn", "Holat", "Deadline",
                "Javob", "Javob vaqti", "Kirim vaqti"
            ];
            for (var i = 0; i < hdrs.Length; i++) ws.Cell(1, i + 1).Value = hdrs[i];
            ws.Row(1).Style.Font.Bold = true;

            for (var i = 0; i < rows.Count; i++)
            {
                var m = rows[i];
                var r = i + 2;
                ws.Cell(r, 1).Value  = m.Id;
                ws.Cell(r, 2).Value  = m.IsmFamiliya;
                ws.Cell(r, 3).Value  = m.Telefon ?? "";
                ws.Cell(r, 4).Value  = m.MfyNomi ?? "";
                ws.Cell(r, 5).Value  = m.TashkilotNomi ?? "";
                ws.Cell(r, 6).Value  = m.Kategoriya;
                ws.Cell(r, 7).Value  = m.Matn;
                ws.Cell(r, 8).Value  = m.Holat;
                ws.Cell(r, 9).Value  = m.Deadline.HasValue
                    ? m.Deadline.Value.ToString("yyyy-MM-dd HH:mm") : "";
                ws.Cell(r, 10).Value = m.JavobMatni ?? "";
                ws.Cell(r, 11).Value = m.JavobVaqti.HasValue
                    ? m.JavobVaqti.Value.ToString("yyyy-MM-dd HH:mm") : "";
                ws.Cell(r, 12).Value = m.KirimVaqti.ToString("yyyy-MM-dd HH:mm");
            }

            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            var fileName = $"murojaatlar_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
            return Results.File(ms.ToArray(), XlsxMime, fileName);
        }).RequireAuthorization("OperatorUp");

        // ── GET /api/murojaatlar/:id ─────────────────────────────────────
        app.MapGet("/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var m = await db.Murojaatlar.FindAsync([id], ct);
            if (m is null) return Results.NotFound();

            // Global admin barcha murojaatlarni ko'radi
            if (!user.IsGlobalAdmin())
            {
                // Org-scoped user faqat o'z tashkilotiga tegishli murojaaatlarni ko'radi
                // Agar murojaat tashkilotga bog'lanmagan bo'lsa, org-scoped user ko'ra olmaydi
                if (m.TashkilotId is null || !user.CanAccessOrg(m.TashkilotId.Value))
                    return Results.Forbid();
            }

            return Results.Ok(new MurojaatDto(
                m.Id, m.IsmFamiliya, m.Telefon, m.Matn,
                m.Kategoriya, m.Holat,
                m.JavobMatni, m.JavobVaqti, m.KirimVaqti, m.BotChatId,
                m.MfyId, m.MfyNomi, m.TashkilotId, m.TashkilotNomi, m.Deadline));
        }).RequireAuthorization("OperatorUp");

        // ── POST /api/murojaatlar — yangi murojaat yaratish ─────────────
        app.MapPost("/", async (
            CreateMurojaatRequest req,
            AppDbContext db,
            ITelegramSender telegram,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.IsmFamiliya) || string.IsNullOrWhiteSpace(req.Matn))
                return Results.BadRequest(new { message = "Ism va matn majburiy" });

            var m = new Murojaat
            {
                BotChatId     = req.BotChatId,
                IsmFamiliya   = req.IsmFamiliya.Trim(),
                Telefon       = req.Telefon?.Trim(),
                Matn          = req.Matn.Trim(),
                Kategoriya    = req.Kategoriya,
                Holat         = "Kutilmoqda",
                KirimVaqti    = DateTime.UtcNow,
                MfyId         = req.MfyId,
                MfyNomi       = req.MfyNomi?.Trim(),
                TashkilotId   = req.TashkilotId,
                TashkilotNomi = req.TashkilotNomi?.Trim(),
                Deadline      = req.Deadline,
            };
            db.Murojaatlar.Add(m);
            await db.SaveChangesAsync(ct);

            // Tashkilot rahbariga peer-to-peer TG xabar
            if (req.TashkilotId.HasValue && telegram.IsConfigured)
            {
                var org = await db.Organizations.FindAsync([req.TashkilotId.Value], ct);
                if (org?.TelegramChatId.HasValue == true)
                {
                    var deadlineText = req.Deadline.HasValue
                        ? $"\n⏰ *Deadline:* {req.Deadline.Value:yyyy-MM-dd HH:mm}"
                        : "";
                    var mfyText = !string.IsNullOrEmpty(req.MfyNomi)
                        ? $"\n🏘 *MFY:* {req.MfyNomi}" : "";
                    await telegram.SendReplyAsync(
                        org.TelegramChatId.Value,
                        $"📋 *Yangi murojaat #{m.Id}*\n\n" +
                        $"👤 *Murojaatchi:* {m.IsmFamiliya}\n" +
                        $"📞 *Telefon:* {m.Telefon ?? "ko'rsatilmagan"}" +
                        mfyText +
                        $"\n📂 *Kategoriya:* {m.Kategoriya}" +
                        deadlineText +
                        $"\n\n💬 {m.Matn}",
                        ct);
                }
            }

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
            if (!ctx.User.IsGlobalAdmin() && (m.TashkilotId is null || !ctx.User.CanAccessOrg(m.TashkilotId.Value)))
                return Results.Forbid();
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

            var holatText = req.Holat switch
            {
                "Hal qilindi"        => "✅ Hal qilindi",
                "Rad etildi"         => "❌ Rad etildi",
                "Ko'rib chiqilmoqda" => "🔄 Ko'rib chiqilmoqda",
                _                    => req.Holat
            };

            // Murojaat egasiga javob (bot orqali)
            if (m.BotChatId.HasValue && telegram.IsConfigured)
            {
                await telegram.SendReplyAsync(
                    m.BotChatId.Value,
                    $"Murojaat #{m.Id} bo'yicha javob:\n\n{req.JavobMatni}\n\nHolat: {holatText}",
                    ct);
            }

            // Tashkilot rahbariga ham xabar (holat o'zgarganligi haqida)
            if (m.TashkilotId.HasValue && telegram.IsConfigured)
            {
                var org = await db.Organizations.FindAsync([m.TashkilotId.Value], ct);
                if (org?.TelegramChatId.HasValue == true)
                {
                    await telegram.SendReplyAsync(
                        org.TelegramChatId.Value,
                        $"📋 Murojaat #{m.Id} holati yangilandi: {holatText}",
                        ct);
                }
            }

            return Results.Ok(new { message = "Javob saqlandi", holat = m.Holat });
        }).RequireAuthorization("OperatorUp");

        // ── PATCH /api/murojaatlar/:id/holat — faqat holat o'zgartirish ─
        app.MapPatch("/{id:int}/holat", async (
            int id,
            string holat,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var m = await db.Murojaatlar.FindAsync([id], ct);
            if (m is null) return Results.NotFound();
            if (!user.IsGlobalAdmin() && (m.TashkilotId is null || !user.CanAccessOrg(m.TashkilotId.Value)))
                return Results.Forbid();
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
