namespace SmartCity.Api.Data.Entities;

public class Cemetery : BaseEntity
{
    public int     OrgId    { get; set; }
    public string Name     { get; set; } = "";
    public string District { get; set; } = "";
    public string? Address { get; set; }
    public double? Lat     { get; set; }
    public double? Lon     { get; set; }
    public double? AreaHa  { get; set; }
    public int?    GraveCount   { get; set; }
    public string? ManagerName  { get; set; }
    public string? ManagerPhone { get; set; }
    public string? Notes        { get; set; }
    public Organization Org { get; set; } = null!;
}
