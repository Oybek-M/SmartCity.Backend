namespace SmartCity.Api.Data.Entities;

public class Employee : BaseEntity
{
    public int     OrgId      { get; set; }
    public string  FullName   { get; set; } = "";
    public string  Position   { get; set; } = "";
    public string  Department { get; set; } = ""; // Qabriston / Obodon
    public DateTime? BirthDate   { get; set; }
    public string?   Address     { get; set; }
    public string?   PhoneNumber { get; set; }
    public string?   AssignedStreet   { get; set; } // Biriktirilgan ko'cha/hudud (brigada ishchilari uchun)
    public double?   AssignedDistanceM { get; set; } // Biriktirilgan masofa, metr (brigada ishchilari uchun)
    public Organization Org { get; set; } = null!;
}
