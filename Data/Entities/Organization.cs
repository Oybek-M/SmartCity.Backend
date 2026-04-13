namespace SmartCity.Api.Data.Entities;

public class Organization
{
    public int Id { get; set; }
    public int TypeId { get; set; }
    public string Name { get; set; } = "";         // "15-maktab", "3-bog'cha"
    public string? FullName { get; set; }
    public string? Address { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Phone { get; set; }
    public string? Responsible { get; set; }       // Mas'ul shaxs F.I.Sh.
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public OrganizationType Type { get; set; } = null!;
    public ICollection<Building> Buildings { get; set; } = new List<Building>();
    public ICollection<User> Users { get; set; } = new List<User>();
}
