namespace SmartCity.Api.Data.Entities;

public class Room : BaseEntity
{
    public int BuildingId { get; set; }
    public string Name { get; set; } = "";
    public short Floor { get; set; } = 1;
    public string? RoomNumber { get; set; }
    public decimal? AreaM2 { get; set; }
    public string? RoomType { get; set; }
    public short? Capacity { get; set; }
    public Building Building { get; set; } = null!;
    public ICollection<Sensor> Sensors { get; set; } = new List<Sensor>();
}
