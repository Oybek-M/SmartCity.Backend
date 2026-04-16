namespace SmartCity.Api.Data.Entities;

public class User : BaseEntity
{
    public int? OrgId { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "viewer"; // developer|superadmin|admin|operator|viewer|orgresponsible
    public string? TelegramChatId { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public Organization? Organization { get; set; }
}
