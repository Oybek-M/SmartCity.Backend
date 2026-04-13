namespace SmartCity.Api.Data.Entities;

public class Room
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public string Name { get; set; } = "";         // "1-sinf", "Oshxona", "3-guruh"
    public short Floor { get; set; } = 1;
    public string? RoomNumber { get; set; }        // "101", "205-A"
    public decimal? AreaM2 { get; set; }
    public string? RoomType { get; set; }          // classroom|kitchen|office|medical|hall|other
    public short? Capacity { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Building Building { get; set; } = null!;
    public ICollection<Sensor> Sensors { get; set; } = new List<Sensor>();
}
