namespace SmartCity.Api.Data.Entities;

public class User
{
    public int Id { get; set; }
    public int? OrgId { get; set; }              // null = SuperAdmin
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "viewer"; // superadmin|org_admin|operator|viewer
    public string? TelegramChatId { get; set; }  // Alert yuborish uchun
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    public Organization? Organization { get; set; }
}
