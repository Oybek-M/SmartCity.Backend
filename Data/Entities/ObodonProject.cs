namespace SmartCity.Api.Data.Entities;

public class ObodonProject : BaseEntity
{
    public int     OrgId       { get; set; }
    public string  Name        { get; set; } = "";
    public string? Type        { get; set; }
    public string  Status      { get; set; } = "planned";
    public int     Progress    { get; set; } = 0;
    public decimal? Budget     { get; set; }
    public decimal? Spent      { get; set; }
    public string? Location    { get; set; }
    public double? Lat         { get; set; }
    public double? Lon         { get; set; }
    public DateTime? Deadline  { get; set; }
    public string? Responsible { get; set; }
    public Organization Org { get; set; } = null!;
}
