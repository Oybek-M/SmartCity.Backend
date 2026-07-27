using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Common.Extensions;
using SmartCity.Api.Common.Models;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;
using System.Security.Claims;

namespace SmartCity.Api.Features.NoroziKayfiyat;

public static class NoroziKayfiyatEndpoints
{
    private static readonly string[] AllowedExt = [".jpg", ".jpeg", ".png"];
    private const long MaxFileSize = 5 * 1024 * 1024; // 5MB

    public static IEndpointRouteBuilder MapNoroziKayfiyatEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/norozi-kayfiyat");

        // ── GET / — ro'yxat (qidiruv + saralash + pagination) ────
        group.MapGet("/", async (
            AppDbContext db,
            string? search,
            string? tuman,
            string? mfy,
            string? sort,
            string? dir,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default) =>
        {
            var q = db.FuqaroYordamlar.AsNoTracking()
                .Include(x => x.Mfy)
                .Include(x => x.Rasmlar)
                .AsQueryable();

            if (!string.IsNullOrEmpty(search))
                q = q.Where(x => x.IsmFamiliya.Contains(search)
                              || (x.TelRaqam != null && x.TelRaqam.Contains(search))
                              || x.Kocha.Contains(search));
            if (!string.IsNullOrEmpty(tuman))
                q = q.Where(x => x.Mfy.District == tuman);
            if (!string.IsNullOrEmpty(mfy))
                q = q.Where(x => x.Mfy.Name == mfy);

            var desc = dir == "desc";
            q = sort switch
            {
                "ismFamiliya" => desc ? q.OrderByDescending(x => x.IsmFamiliya) : q.OrderBy(x => x.IsmFamiliya),
                _             => desc ? q.OrderByDescending(x => x.CreatedDate) : q.OrderBy(x => x.CreatedDate),
            };

            var total = await q.CountAsync(ct);
            var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

            return Results.Ok(new PagedResult<object>(
                items.Select(ToDto), total, page, pageSize, (int)Math.Ceiling(total / (double)pageSize)));
        }).RequireAuthorization("OperatorUp");

        // ── GET /:id — tafsilot ───────────────────────────────────
        group.MapGet("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var x = await db.FuqaroYordamlar
                .Include(x => x.Mfy).Include(x => x.Rasmlar)
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            return x is null ? Results.NotFound() : Results.Ok(ToDto(x));
        }).RequireAuthorization("OperatorUp");

        // ── POST / — yangi yozuv (multipart: maydonlar + rasmlar) ─
        group.MapPost("/", async (
            [FromForm] string ismFamiliya,
            [FromForm] int mfyId,
            [FromForm] string kocha,
            [FromForm] string? telRaqam,
            [FromForm] string tavsif,
            IFormFileCollection rasmlar,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var orgId = user.GetOrgId();
            if (!orgId.HasValue)
                return Results.BadRequest(new { message = "Hisobingiz hech qanday tashkilotga bog'lanmagan" });

            if (string.IsNullOrWhiteSpace(ismFamiliya) || string.IsNullOrWhiteSpace(kocha) || string.IsNullOrWhiteSpace(tavsif))
                return Results.BadRequest(new { message = "Ism-familiya, ko'cha va tavsif majburiy" });

            if (rasmlar.Count > 5)
                return Results.BadRequest(new { message = "Bir martada ko'pi bilan 5 ta rasm yuklash mumkin" });

            if (!await db.Mfylar.AnyAsync(m => m.Id == mfyId, ct))
                return Results.BadRequest(new { message = "MFY topilmadi" });

            var entity = new FuqaroYordam
            {
                OrgId       = orgId.Value,
                IsmFamiliya = ismFamiliya.Trim(),
                MfyId       = mfyId,
                Kocha       = kocha.Trim(),
                TelRaqam    = telRaqam?.Trim(),
                Tavsif      = tavsif.Trim(),
                CreatorId   = user.GetUserId() > 0 ? user.GetUserId() : null,
            };

            // 1-bosqich: barcha fayllarni tekshirish (hech narsa yozilmaydi) — biror fayl
            // xato bo'lsa, oldingi fayllar disk'ga yozilib "yetim" qolib ketmasligi uchun.
            var validatedFiles = new List<(IFormFile File, string Ext)>();
            foreach (var file in rasmlar)
            {
                if (file.Length == 0) continue;

                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                if (!AllowedExt.Contains(ext))
                    return Results.BadRequest(new { message = $"Noto'g'ri fayl formati: {file.FileName} (faqat jpg/png)" });
                if (file.Length > MaxFileSize)
                    return Results.BadRequest(new { message = $"Fayl juda katta (5MB dan oshmasin): {file.FileName}" });

                validatedFiles.Add((file, ext));
            }

            // 2-bosqich: hammasi tekshiruvdan o'tgach, disk'ga yozish
            var uploadsDir = Path.Combine(AppContext.BaseDirectory, "uploads", "norozi-kayfiyat");
            Directory.CreateDirectory(uploadsDir);

            foreach (var (file, ext) in validatedFiles)
            {
                var fileName = $"{Guid.NewGuid()}{ext}";
                var fullPath = Path.Combine(uploadsDir, fileName);
                await using (var stream = File.Create(fullPath))
                    await file.CopyToAsync(stream, ct);

                entity.Rasmlar.Add(new FuqaroYordamRasm { FilePath = $"/uploads/norozi-kayfiyat/{fileName}" });
            }

            db.FuqaroYordamlar.Add(entity);
            await db.SaveChangesAsync(ct);

            var withMfy = await db.FuqaroYordamlar
                .Include(x => x.Mfy).Include(x => x.Rasmlar)
                .FirstAsync(x => x.Id == entity.Id, ct);

            return Results.Created($"/api/norozi-kayfiyat/{entity.Id}", ToDto(withMfy));
        })
        .DisableAntiforgery()
        .RequireAuthorization("OperatorUp");

        // ── PUT /:id — matn maydonlarini tahrirlash (rasmlarsiz) ──
        group.MapPut("/{id:int}", async (int id, UpdateFuqaroYordamRequest req, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var x = await db.FuqaroYordamlar.FindAsync([id], ct);
            if (x is null) return Results.NotFound();

            if (!string.IsNullOrWhiteSpace(req.IsmFamiliya)) x.IsmFamiliya = req.IsmFamiliya.Trim();
            if (req.MfyId.HasValue) x.MfyId = req.MfyId.Value;
            if (!string.IsNullOrWhiteSpace(req.Kocha)) x.Kocha = req.Kocha.Trim();
            if (req.TelRaqam is not null) x.TelRaqam = req.TelRaqam.Trim();
            if (!string.IsNullOrWhiteSpace(req.Tavsif)) x.Tavsif = req.Tavsif.Trim();

            x.EditorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
            x.EditedDate = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { message = "Yangilandi" });
        }).RequireAuthorization("OperatorUp");

        // ── DELETE /:id — soft delete ─────────────────────────────
        group.MapDelete("/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var x = await db.FuqaroYordamlar.FindAsync([id], ct);
            if (x is null) return Results.NotFound();

            x.IsDeleted   = true;
            x.DeletorId   = user.GetUserId() > 0 ? user.GetUserId() : null;
            x.DeletedDate = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("AdminUp");

        return app;
    }

    private static object ToDto(FuqaroYordam x) => new
    {
        x.Id,
        x.OrgId,
        x.IsmFamiliya,
        x.MfyId,
        MfyNomi  = x.Mfy?.Name,
        MfyTuman = x.Mfy?.District,
        x.Kocha,
        x.TelRaqam,
        x.Tavsif,
        x.CreatedDate,
        Rasmlar = x.Rasmlar.Select(r => r.FilePath)
    };
}

public record UpdateFuqaroYordamRequest(
    string? IsmFamiliya,
    int?    MfyId,
    string? Kocha,
    string? TelRaqam,
    string? Tavsif
);
