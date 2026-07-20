// backend/SmartCity.Api/Features/TozaHudud/VehicleAssignmentEndpoints.cs
using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Features.TozaHudud;

// ── DTOs ──────────────────────────────────────────────────────────────────────
record VehicleAssignmentDto(
    int     Id,
    int     WialonVehicleId,
    string  VehicleName,
    int     MfyId,
    string  MfyNomi,
    string  MfyTuman,
    int     Kun,
    string  Boshlanish,
    string  Tugash,
    string? Izoh
);

record UpsertVehicleAssignmentRequest(
    int     WialonVehicleId,
    string  VehicleName,
    int     MfyId,
    int     Kun,
    string  Boshlanish,
    string  Tugash,
    string? Izoh
);

// ── Endpoints ─────────────────────────────────────────────────────────────────
public static class VehicleAssignmentEndpoints
{
    public static void MapVehicleAssignmentEndpoints(this IEndpointRouteBuilder app)
    {
        // GET /api/vehicle-assignments?kun=&wialonVehicleId=
        app.MapGet("/", async (
            AppDbContext db,
            int? kun,
            int? wialonVehicleId,
            CancellationToken ct) =>
        {
            var q = db.VehicleAssignments.AsNoTracking().Include(x => x.Mfy).AsQueryable();
            if (kun.HasValue) q = q.Where(x => x.Kun == kun.Value);
            if (wialonVehicleId.HasValue) q = q.Where(x => x.WialonVehicleId == wialonVehicleId.Value);

            var items = await q
                .OrderBy(x => x.WialonVehicleId).ThenBy(x => x.Kun).ThenBy(x => x.Boshlanish)
                .Select(x => new VehicleAssignmentDto(
                    x.Id, x.WialonVehicleId, x.VehicleName,
                    x.MfyId, x.Mfy.Name, x.Mfy.District,
                    x.Kun, x.Boshlanish, x.Tugash, x.Izoh))
                .ToListAsync(ct);

            return Results.Ok(items);
        }).RequireAuthorization("AllAuthenticated");

        // POST /api/vehicle-assignments
        app.MapPost("/", async (
            AppDbContext db,
            UpsertVehicleAssignmentRequest req,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.VehicleName) || string.IsNullOrWhiteSpace(req.Boshlanish) || string.IsNullOrWhiteSpace(req.Tugash))
                return Results.BadRequest(new { message = "Mashina nomi va vaqt oralig'i majburiy" });
            if (req.Kun is < 0 or > 6)
                return Results.BadRequest(new { message = "Kun 0 (Dushanba) dan 6 (Yakshanba) gacha bo'lishi kerak" });

            var mfyExists = await db.Mfylar.AnyAsync(m => m.Id == req.MfyId, ct);
            if (!mfyExists) return Results.BadRequest(new { message = "MFY topilmadi" });

            var record = new VehicleAssignment
            {
                WialonVehicleId = req.WialonVehicleId,
                VehicleName     = req.VehicleName.Trim(),
                MfyId           = req.MfyId,
                Kun             = req.Kun,
                Boshlanish      = req.Boshlanish.Trim(),
                Tugash          = req.Tugash.Trim(),
                Izoh            = req.Izoh?.Trim(),
            };

            db.VehicleAssignments.Add(record);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/vehicle-assignments/{record.Id}", new { id = record.Id });
        }).RequireAuthorization("AdminUp");

        // PUT /api/vehicle-assignments/{id}
        app.MapPut("/{id:int}", async (
            int id,
            AppDbContext db,
            UpsertVehicleAssignmentRequest req,
            CancellationToken ct) =>
        {
            var record = await db.VehicleAssignments.FindAsync([id], ct);
            if (record is null) return Results.NotFound();

            if (string.IsNullOrWhiteSpace(req.VehicleName) || string.IsNullOrWhiteSpace(req.Boshlanish) || string.IsNullOrWhiteSpace(req.Tugash))
                return Results.BadRequest(new { message = "Mashina nomi va vaqt oralig'i majburiy" });
            if (req.Kun is < 0 or > 6)
                return Results.BadRequest(new { message = "Kun 0 (Dushanba) dan 6 (Yakshanba) gacha bo'lishi kerak" });

            var mfyExists = await db.Mfylar.AnyAsync(m => m.Id == req.MfyId, ct);
            if (!mfyExists) return Results.BadRequest(new { message = "MFY topilmadi" });

            record.WialonVehicleId = req.WialonVehicleId;
            record.VehicleName     = req.VehicleName.Trim();
            record.MfyId           = req.MfyId;
            record.Kun             = req.Kun;
            record.Boshlanish      = req.Boshlanish.Trim();
            record.Tugash          = req.Tugash.Trim();
            record.Izoh            = req.Izoh?.Trim();
            record.EditedDate      = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("AdminUp");

        // DELETE /api/vehicle-assignments/{id}
        app.MapDelete("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var record = await db.VehicleAssignments.FindAsync([id], ct);
            if (record is null) return Results.NotFound();
            record.IsDeleted   = true;
            record.DeletedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("AdminUp");
    }
}
