namespace SmartCity.Api.Data.Entities;

public class OrganizationType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";        // "Bog'cha", "Maktab", "Davlat tashkiloti"
    public string? Icon { get; set; }             // "school", "hospital", "building"
    public string? Color { get; set; }            // "#22c55e"

    public ICollection<Organization> Organizations { get; set; } = new List<Organization>();
}
