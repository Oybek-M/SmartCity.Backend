using SmartCity.Api.Services;

namespace SmartCity.Api.Features.Import;

public static class ColumnMapper
{
    public static string?[] AutoMap(IReadOnlyList<string> headers, IReadOnlyList<FieldDef> fields)
    {
        var result = new string?[headers.Count];
        var usedFields = new HashSet<string>();

        for (int i = 0; i < headers.Count; i++)
        {
            var header = NormalizeHeader(headers[i]);
            string? bestField = null;
            int bestScore = int.MaxValue;

            foreach (var field in fields)
            {
                if (usedFields.Contains(field.Key)) continue;

                foreach (var alias in field.Aliases)
                {
                    var score = Levenshtein(header, NormalizeHeader(alias));
                    if (score < bestScore && (score == 0 || (score <= 2 && header.Length > 3)))
                    {
                        bestScore = score;
                        bestField = field.Key;
                    }
                }
            }

            if (bestField != null)
            {
                result[i] = bestField;
                usedFields.Add(bestField);
            }
        }

        return result;
    }

    private static string NormalizeHeader(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var n = s.Trim().ToLowerInvariant();
        n = UzTransliterator.NormalizeApostrophes(n);
        if (UzTransliterator.HasCyrillic(n))
            n = UzTransliterator.CyrToLat(n);
        return n;
    }

    private static int Levenshtein(string s, string t)
    {
        if (s.Length == 0) return t.Length;
        if (t.Length == 0) return s.Length;

        var d = new int[s.Length + 1, t.Length + 1];
        for (int i = 0; i <= s.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= t.Length; j++) d[0, j] = j;

        for (int i = 1; i <= s.Length; i++)
        for (int j = 1; j <= t.Length; j++)
        {
            int cost = s[i - 1] == t[j - 1] ? 0 : 1;
            d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
        }
        return d[s.Length, t.Length];
    }
}
