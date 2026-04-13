namespace SmartCity.Api.Data.Entities;

public class Building
{
    public int Id { get; set; }
    public int OrgId { get; set; }
    public string Name { get; set; } = "";         // "Asosiy bino", "B-korpus"
    public short Floors { get; set; } = 1;
    public short? TotalRooms { get; set; }
    public short? YearBuilt { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Organization Organization { get; set; } = null!;
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
}
