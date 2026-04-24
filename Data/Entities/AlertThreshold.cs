namespace SmartCity.Api.Data.Entities;

public class AlertThreshold
{
    public int Id { get; set; }
    public int? SensorId { get; set; }          // null = global default
    public int? OrgTypeId { get; set; }         // null = barcha turlar uchun
    public decimal TempMin { get; set; } = 16;
    public decimal TempMax { get; set; } = 30;
    public decimal HumidityMin { get; set; } = 30;
    public decimal HumidityMax { get; set; } = 80;
    public decimal? SoilMoistureMin { get; set; } = 20;
    public decimal? SoilMoistureMax { get; set; } = 80;
    public decimal? WaterTempMin { get; set; } = 5;
    public decimal? WaterTempMax { get; set; } = 45;
    public decimal? GasLevelMax { get; set; } = 1000;
    public int OfflineAfterMinutes { get; set; } = 5;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Sensor? Sensor { get; set; }
    public OrganizationType? OrgType { get; set; }
}
