namespace SmartCity.Api.Data.Entities;

public class Organization : BaseEntity
{
    public int TypeId { get; set; }
    public string Name { get; set; } = "";
    public string? FullName { get; set; }
    public string? Address { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Phone { get; set; }
    public string? Responsible { get; set; }
    public OrganizationType Type { get; set; } = null!;
    public ICollection<Building> Buildings { get; set; } = new List<Building>();
    public ICollection<User> Users { get; set; } = new List<User>();
}
