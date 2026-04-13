namespace SmartCity.Api.Data.Entities;

public class Alert
{
    public long Id { get; set; }
    public int SensorId { get; set; }
    public string AlertType { get; set; } = "";  // TEMP_HIGH | TEMP_LOW | HUM_HIGH | HUM_LOW | SENSOR_OFFLINE
    public decimal? Value { get; set; }          // Trigger bo'lgan qiymat
    public decimal? Threshold { get; set; }      // Chegara qiymati
    public string? Message { get; set; }         // "Xona harorati 32°C (max: 30°C)"
    public string Severity { get; set; } = "WARNING";  // INFO | WARNING | CRITICAL
    public bool IsResolved { get; set; } = false;
    public int? ResolvedById { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Sensor Sensor { get; set; } = null!;
    public User? ResolvedBy { get; set; }
}
