namespace SmartCity.Api.Data.Entities;

// Tashkilot uchun ruxsat etilgan "Bo'lim" nomlari (masalan brigada nomlari).
// Employee.Department shu ro'yxatdan tanlanadi — erkin matn kiritishning oldini oladi.
public class DepartmentLabel : BaseEntity
{
    public int    OrgId { get; set; }
    public string Name  { get; set; } = "";
    public Organization Org { get; set; } = null!;
}
