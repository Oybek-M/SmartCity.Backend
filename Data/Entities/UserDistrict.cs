namespace SmartCity.Api.Data.Entities;

public class UserDistrict
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string District { get; set; } = "";  // e.g., "Andijon shahar", "Asaka tumani"
    public User User { get; set; } = null!;
}
