namespace SmartCity.Api.Data.Entities;

public class Sensor : BaseEntity
{
    public int? RoomId { get; set; }
    public string SerialNumber { get; set; } = "";
    public SensorType SensorType { get; set; } = SensorType.DHT22;
    public string Token { get; set; } = "";
    public string? NvsSecret { get; set; }        // ESP32 shared secret for dynamic token fetch
    public string? LocationDesc { get; set; }
    public DateTime InstalledAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeenAt { get; set; }
    public string? FirmwareVer { get; set; }
    public Room Room { get; set; } = null!;
    public ICollection<SensorReading> Readings { get; set; } = new List<SensorReading>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
    public AlertThreshold? Threshold { get; set; }
}
