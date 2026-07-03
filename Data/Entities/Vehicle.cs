namespace SmartCity.Api.Data.Entities;

public class Vehicle : BaseEntity
{
    public int     OrgId          { get; set; }
    public string  Category       { get; set; } = ""; // I-Avtotransport / II-Kichik texnika
    public string  Name           { get; set; } = ""; // Yengil, Traktor, Tirkama...
    public string  Model          { get; set; } = ""; // DAMAS, ISUZU NQR 90 K...
    public int?    ManufactureYear { get; set; }
    public bool    IsWorking       { get; set; } = true;
    public string? PlateNumber     { get; set; }
    public string? Notes           { get; set; }
    public Organization Org { get; set; } = null!;
}
