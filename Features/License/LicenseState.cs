namespace SmartCity.Api.Features.License;

public enum LicenseStatus { Unknown, Active, Suspended, Terminated }

public class LicenseState
{
    private LicenseStatus _status = LicenseStatus.Unknown;
    private string? _message;
    private DateTime _cacheExpiry = DateTime.MinValue;
    private int _lastSeq;
    private readonly object _lock = new();

    public LicenseStatus Status  { get { lock (_lock) return _status; } }
    public string?        Message { get { lock (_lock) return _message; } }
    public int            LastSeq { get { lock (_lock) return _lastSeq; } }

    public LicenseStatus GetEffectiveStatus(int graceHours)
    {
        lock (_lock)
        {
            if (_status == LicenseStatus.Terminated) return LicenseStatus.Terminated;
            if (_status == LicenseStatus.Active &&
                DateTime.UtcNow > _cacheExpiry.AddHours(graceHours))
                return LicenseStatus.Suspended; // fail-safe: token yangilanmagan
            return _status;
        }
    }

    // Konteyner qayta ishga tushganda ham Terminated holat "unutilmasin" uchun DB'dan tiklanadi
    // (aks holda xotiradagi holat Unknown'ga qaytib, DB allaqachon bo'sh bo'lsa ham API ochilib qolar edi).
    public void Initialize(int lastSeq, bool isTerminated = false)
    {
        lock (_lock)
        {
            _lastSeq = lastSeq;
            if (isTerminated) _status = LicenseStatus.Terminated;
        }
    }

    public bool TryApply(LicenseTokenResult token)
    {
        lock (_lock)
        {
            if (token.Seq < _lastSeq) return false; // replay rad etish
            _lastSeq     = token.Seq;
            _status      = token.Status switch
            {
                "active"     => LicenseStatus.Active,
                "suspended"  => LicenseStatus.Suspended,
                "terminated" => LicenseStatus.Terminated,
                _            => LicenseStatus.Unknown
            };
            _message     = token.Message;
            _cacheExpiry = token.Expires;
            return true;
        }
    }
}
