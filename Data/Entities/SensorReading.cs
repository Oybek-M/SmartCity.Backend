namespace SmartCity.Api.Data.Entities;

public class SensorReading
{
    public long Id { get; set; }
    public int SensorId { get; set; }
    public decimal? Temperature { get; set; }    // °C
    public decimal? Humidity { get; set; }       // %
    // Kelajakda: Co2, Pressure, LightLux, BatteryPct
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    public Sensor Sensor { get; set; } = null!;
}
