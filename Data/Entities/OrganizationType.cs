namespace SmartCity.Api.Data.Entities;

public class OrganizationType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";        // "Bog'cha", "Maktab", "Davlat tashkiloti"
    public string? Icon { get; set; }             // "school", "hospital", "building"
    public string? Color { get; set; }            // "#22c55e"
    public bool IsCitizenFacing { get; set; }      // true = Telegram bot murojaat tanlovida ko'rinadi

    public ICollection<Organization> Organizations { get; set; } = new List<Organization>();
}
