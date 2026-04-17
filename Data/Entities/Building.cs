namespace SmartCity.Api.Data.Entities;

public class Building : BaseEntity
{
    public int OrgId { get; set; }
    public string Name { get; set; } = "";
    public short Floors { get; set; } = 1;
    public short? TotalRooms { get; set; }
    public short? YearBuilt { get; set; }
    public Organization Organization { get; set; } = null!;
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
}
