namespace SmartCity.Api.Data.Entities;

public class ProtectedTree : BaseEntity
{
    public int     OrgId       { get; set; }
    public string  TreeType    { get; set; } = "";
    public string? Location    { get; set; }
    public int?    Age         { get; set; }
    public double? HeightM     { get; set; }
    public double? TrunkCm     { get; set; }
    public string  Status      { get; set; } = "healthy";
    public string? Reason      { get; set; }
    public string? EcoNumber   { get; set; }
    public double? Lat         { get; set; }
    public double? Lon         { get; set; }
    public Organization Org { get; set; } = null!;
}
