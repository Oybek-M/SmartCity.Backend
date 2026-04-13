namespace SmartCity.Api.Data.Entities;

public class Sensor
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public string SerialNumber { get; set; } = "";   // ESP32 unikal ID
    public string Model { get; set; } = "DHT22";
    public string Token { get; set; } = "";          // API auth tokeni (sk_xxxx)
    public string? LocationDesc { get; set; }        // "Shimoliy devor, 1.5m balandlikda"
    public bool IsActive { get; set; } = true;
    public DateTime InstalledAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeenAt { get; set; }        // Online/Offline aniqlash uchun
    public string? FirmwareVer { get; set; }

    public Room Room { get; set; } = null!;
    public ICollection<SensorReading> Readings { get; set; } = new List<SensorReading>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
    public AlertThreshold? Threshold { get; set; }
}
