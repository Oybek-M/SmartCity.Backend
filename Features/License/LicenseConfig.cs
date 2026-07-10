namespace SmartCity.Api.Features.License;

public class LicenseConfig
{
    public bool Enabled { get; set; } = false;
    public string PublicKey { get; set; } = "";
    public string PrimaryUrl { get; set; } = "";
    public string MirrorUrl { get; set; } = "";
    public int PollIntervalMinutes { get; set; } = 15;
    public int GraceHours { get; set; } = 1;

    // Terminated holatda shu faylga "TERMINATED" yoziladi — host darajasidagi
    // watchdog skripti buni o'qib konteyner/image'ni o'chiradi. Bo'sh bo'lsa yozilmaydi.
    public string StatusFilePath { get; set; } = "";
}
