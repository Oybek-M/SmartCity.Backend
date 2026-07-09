namespace SmartCity.Api.Data.Entities;

public class OrganizationType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";        // "Bog'cha", "Maktab", "Davlat tashkiloti"
    public string? Icon { get; set; }             // "school", "hospital", "building"
    public string? Color { get; set; }            // "#22c55e"
    public bool IsCitizenFacing { get; set; }      // true = Telegram bot murojaat tanlovida ko'rinadi
    public string Sector { get; set; } = "Boshqa"; // Xodimlar sahifasidagi "Bo'lim" kaskad filtri uchun guruh (masalan "Ta'lim", "Obodonlashtirish")

    public ICollection<Organization> Organizations { get; set; } = new List<Organization>();
}
