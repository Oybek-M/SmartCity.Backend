namespace SmartCity.Api.Data.Entities;

public class SensorReading
{
    public long Id { get; set; }
    public int SensorId { get; set; }
    public decimal? Temperature { get; set; }       // °C  — DHT22
    public decimal? Humidity { get; set; }           // %   — DHT22
    public decimal? SoilMoisture { get; set; }       // %   — SoilMoisture sensor
    public decimal? WaterTemperature { get; set; }   // °C  — WaterTemp sensor (DS18B20)
    public decimal? GasLevel { get; set; }           // ppm — Gas sensor (MQ-135)
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    public Sensor Sensor { get; set; } = null!;
}
