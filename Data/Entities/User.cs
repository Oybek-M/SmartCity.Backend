namespace SmartCity.Api.Data.Entities;

public class User : BaseEntity
{
    public int? OrgId { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "viewer"; // developer|superadmin|admin|operator|viewer|orgresponsible
    public string? TelegramChatId { get; set; }
    // Developer'dan tashqari, ATTENX talaba PII (FIO/PINFL/telefon) ni runtime'da
    // ko'rishga alohida ruxsat berilgan userlar uchun. Hech qachon saqlanmaydi/keshlanmaydi —
    // faqat sahifa ochilganda jonli ko'rsatiladi. Qarang: DOCs/SPEC_2026-08-03_ATTENX_Maktablar_Integratsiya.md
    public bool CanViewAttenxPii { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public Organization? Organization { get; set; }
    public ICollection<UserModule>   UserModules   { get; set; } = new List<UserModule>();
    public ICollection<UserDistrict> UserDistricts { get; set; } = new List<UserDistrict>();
}
