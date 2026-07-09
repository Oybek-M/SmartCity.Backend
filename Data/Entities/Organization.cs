namespace SmartCity.Api.Data.Entities;

public class Organization : BaseEntity
{
    public int TypeId { get; set; }
    public string Name { get; set; } = "";
    public string? FullName { get; set; }
    public string? District { get; set; } // filial tumani/shahri, masalan "Asaka tumani"
    public string? Address { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Phone { get; set; }
    public string? Responsible     { get; set; }
    public long?   TelegramChatId  { get; set; }
    public OrganizationType Type { get; set; } = null!;
    public ICollection<Building> Buildings { get; set; } = new List<Building>();
    public ICollection<User> Users { get; set; } = new List<User>();
}
