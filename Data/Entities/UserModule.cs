namespace SmartCity.Api.Data.Entities;

public class UserModule
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string ModuleKey { get; set; } = "";  // e.g., "monitoring", "alerts", "services"
    public User User { get; set; } = null!;
}
