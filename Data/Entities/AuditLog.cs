namespace SmartCity.Api.Data.Entities;

public class AuditLog
{
    public int       Id         { get; set; }
    public int?      UserId     { get; set; }
    public string?   UserEmail  { get; set; }
    public string    Action     { get; set; } = "";
    public string?   EntityType { get; set; }
    public string?   EntityId   { get; set; }
    public string?   Details    { get; set; }
    public string?   IpAddress  { get; set; }
    public DateTime  CreatedAt  { get; set; } = DateTime.UtcNow;
}
