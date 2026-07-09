using SmartCity.Api.Data;
using AuditLogEntity = SmartCity.Api.Data.Entities.AuditLog;

namespace SmartCity.Api.Features.AuditLog;

public class AuditService(AppDbContext db)
{
    public async Task LogAsync(
        string action,
        int?    userId     = null,
        string? userEmail  = null,
        string? entityType = null,
        string? entityId   = null,
        string? details    = null,
        string? ipAddress  = null,
        CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLogEntity
        {
            Action     = action,
            UserId     = userId,
            UserEmail  = userEmail,
            EntityType = entityType,
            EntityId   = entityId,
            Details    = details,
            IpAddress  = ipAddress,
            CreatedAt  = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
