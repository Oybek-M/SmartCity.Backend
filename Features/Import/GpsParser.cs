using System.Globalization;

namespace SmartCity.Api.Features.Import;

public static class GpsParser
{
    public record GpsResult(double Lat, double Lon, bool AutoFixed, string OriginalText);

    // O'zbekiston taxminiy koordinata chegaralari
    private const double LatMin = 37.0, LatMax = 43.0;
    private const double LonMin = 56.0, LonMax = 75.0;

    public static GpsResult? TryParse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        raw = raw.Trim();

        // 1. Standard: "40.123456,72.654321" yoki "40.123456, 72.654321"
        if (TrySplitParse(raw, ',', out var r)) return r!;

        // 2. Ikki nuqta xatosi: "72..432433" → "72.432433"
        if (raw.Contains(".."))
        {
            var fixed1 = raw.Replace("..", ".");
            if (TrySplitParse(fixed1, ',', out var r2))
                return r2! with { AutoFixed = true, OriginalText = raw };
            if (TrySplitParse(fixed1, ' ', out var r3))
                return r3! with { AutoFixed = true, OriginalText = raw };
        }

        // 3. Bo'shliq ajratgich: "40.737123 72.350456"
        if (TrySplitParse(raw, ' ', out var r4)) return r4!;

        // 4. Vergul yo'q, heuristic splitting (digits only)
        return TryHeuristicParse(raw);
    }

    private static bool TrySplitParse(string text, char sep, out GpsResult? result)
    {
        result = null;
        var idx = text.IndexOf(sep);
        if (idx <= 0) return false;

        var latStr = text[..idx].Trim();
        var lonStr = text[(idx + 1)..].Trim();

        if (double.TryParse(latStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) &&
            double.TryParse(lonStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) &&
            IsValidCoords(lat, lon))
        {
            result = new GpsResult(lat, lon, false, text);
            return true;
        }
        return false;
    }

    private static GpsResult? TryHeuristicParse(string raw)
    {
        // Faqat raqamlar va nuqtalardan iborat matnni ajratish
        var clean = new string(raw.Where(c => char.IsDigit(c) || c == '.').ToArray());
        var dot1 = clean.IndexOf('.');
        if (dot1 < 0 || clean.Length < 12) return null;

        // Lat: 2 butun raqam + '.' + 5-7 decimal
        for (int splitAfterDec = 5; splitAfterDec <= 8; splitAfterDec++)
        {
            var latEnd = dot1 + 1 + splitAfterDec;
            if (latEnd >= clean.Length) break;

            var latStr = clean[..latEnd];
            var lonRaw = clean[latEnd..];

            // Lon'da nuqta yo'q bo'lsa 2 butun + decimal
            if (!lonRaw.Contains('.') && lonRaw.Length >= 7)
                lonRaw = lonRaw[..2] + "." + lonRaw[2..];

            if (double.TryParse(latStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) &&
                double.TryParse(lonRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) &&
                IsValidCoords(lat, lon))
            {
                return new GpsResult(lat, lon, true, raw);
            }
        }
        return null;
    }

    private static bool IsValidCoords(double lat, double lon) =>
        lat is >= LatMin and <= LatMax && lon is >= LonMin and <= LonMax;
}
