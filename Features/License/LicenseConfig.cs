namespace SmartCity.Api.Features.License;

public class LicenseConfig
{
    public bool Enabled { get; set; } = false;
    public string PublicKey { get; set; } = "";
    public string PrimaryUrl { get; set; } = "";
    public string MirrorUrl { get; set; } = "";
    public int PollIntervalMinutes { get; set; } = 15;
    public int GraceHours { get; set; } = 1;
}
