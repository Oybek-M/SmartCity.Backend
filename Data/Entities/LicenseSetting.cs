namespace SmartCity.Api.Data.Entities;

public class LicenseSetting
{
    public int Id { get; set; }
    public int LastSeq { get; set; }
    public bool IsTerminated { get; set; }
    public DateTime? TerminatedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
