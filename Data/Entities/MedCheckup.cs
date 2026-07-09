namespace SmartCity.Api.Data.Entities;

public class MedCheckup : BaseEntity
{
    public int    OrgId       { get; set; }
    public string FullName    { get; set; } = "";
    public string Position    { get; set; } = "";
    public DateTime? CheckupDate { get; set; }
    public DateTime? ExpiryDate  { get; set; }
    // passed | pending | expired
    public string Status  { get; set; } = "pending";
    public string? Notes  { get; set; }

    public Organization Org { get; set; } = null!;
}
