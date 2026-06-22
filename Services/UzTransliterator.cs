using System.Text;

namespace SmartCity.Api.Services;

/// <summary>
/// O'zbek Kirill ↔ Lotin transliteratsiyasi.
/// Frontend (transliteration.ts) bilan bir xil qoidalar.
/// </summary>
public static class UzTransliterator
{
    // ── Kirill → Lotin ────────────────────────────────────────────────────

    private static readonly (string Cyr, string Lat)[] CyrToLatTable =
    [
        // Digraflar avval (longest-match)
        ("Ча", "Cha"), ("чо", "cho"), ("Чо", "Cho"), ("чу", "chu"), ("Чу", "Chu"),
        ("чи", "chi"), ("Чи", "Chi"), ("ча", "cha"),
        ("Ша", "Sha"), ("шо", "sho"), ("Шо", "Sho"), ("шу", "shu"), ("Шу", "Shu"),
        ("ши", "shi"), ("Ши", "Shi"), ("ша", "sha"),

        // Yakka harflar
        ("Щ", "Sh"), ("щ", "sh"),
        ("Ё", "Yo"), ("ё", "yo"),
        ("Ю", "Yu"), ("ю", "yu"),
        ("Я", "Ya"), ("я", "ya"),
        ("Ч", "Ch"), ("ч", "ch"),
        ("Ш", "Sh"), ("ш", "sh"),
        ("Ъ", "ʼ"),  ("ъ", "ʼ"),
        ("Ь", ""),   ("ь", ""),
        ("Ў", "Oʻ"), ("ў", "oʻ"),
        ("Қ", "Q"),  ("қ", "q"),
        ("Ғ", "Gʻ"), ("ғ", "gʻ"),
        ("Ҳ", "H"),  ("ҳ", "h"),
        ("А", "A"),  ("а", "a"),
        ("Б", "B"),  ("б", "b"),
        ("В", "V"),  ("в", "v"),
        ("Г", "G"),  ("г", "g"),
        ("Д", "D"),  ("д", "d"),
        ("Е", "E"),  ("е", "e"),
        ("Ж", "J"),  ("ж", "j"),
        ("З", "Z"),  ("з", "z"),
        ("И", "I"),  ("и", "i"),
        ("Й", "Y"),  ("й", "y"),
        ("К", "K"),  ("к", "k"),
        ("Л", "L"),  ("л", "l"),
        ("М", "M"),  ("м", "m"),
        ("Н", "N"),  ("н", "n"),
        ("О", "O"),  ("о", "o"),
        ("П", "P"),  ("п", "p"),
        ("Р", "R"),  ("р", "r"),
        ("С", "S"),  ("с", "s"),
        ("Т", "T"),  ("т", "t"),
        ("У", "U"),  ("у", "u"),
        ("Ф", "F"),  ("ф", "f"),
        ("Х", "X"),  ("х", "x"),
        ("Ц", "S"),  ("ц", "s"),
        ("Э", "E"),  ("э", "e"),
        ("Ы", "I"),  ("ы", "i"),
    ];

    // ── Lotin → Kirill ────────────────────────────────────────────────────

    private static readonly (string Lat, string Cyr)[] LatToCyrMulti =
    [
        ("Oʻ", "Ў"), ("oʻ", "ў"),
        ("Gʻ", "Ғ"), ("gʻ", "ғ"),
        ("Ch", "Ч"), ("ch", "ч"),
        ("Sh", "Ш"), ("sh", "ш"),
        ("Yo", "Ё"), ("yo", "ё"),
        ("Yu", "Ю"), ("yu", "ю"),
        ("Ya", "Я"), ("ya", "я"),
        ("Ye", "Е"), ("ye", "е"),
        ("ʼ",  "ъ"),
        ("ʻ",  ""),
    ];

    private static readonly Dictionary<char, string> LatToCyrSingle = new()
    {
        ['A'] = "А", ['a'] = "а",
        ['B'] = "Б", ['b'] = "б",
        ['D'] = "Д", ['d'] = "д",
        ['F'] = "Ф", ['f'] = "ф",
        ['G'] = "Г", ['g'] = "г",
        ['H'] = "Ҳ", ['h'] = "ҳ",
        ['I'] = "И", ['i'] = "и",
        ['J'] = "Ж", ['j'] = "ж",
        ['K'] = "К", ['k'] = "к",
        ['L'] = "Л", ['l'] = "л",
        ['M'] = "М", ['m'] = "м",
        ['N'] = "Н", ['n'] = "н",
        ['O'] = "О", ['o'] = "о",
        ['P'] = "П", ['p'] = "п",
        ['Q'] = "Қ", ['q'] = "қ",
        ['R'] = "Р", ['r'] = "р",
        ['S'] = "С", ['s'] = "с",
        ['T'] = "Т", ['t'] = "т",
        ['U'] = "У", ['u'] = "у",
        ['V'] = "В", ['v'] = "в",
        ['X'] = "Х", ['x'] = "х",
        ['Y'] = "Й", ['y'] = "й",
        ['Z'] = "З", ['z'] = "з",
        ['E'] = "Е", ['e'] = "е",
    };

    // ── Apostrof normalizatsiya ────────────────────────────────────────────

    private static readonly char[] ApostropheLike = ['‘', '’', '`', '´', 'ʹ'];

    private static string NormalizeApostrophe(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (Array.IndexOf(ApostropheLike, ch) >= 0)
                sb.Append('\'');
            else
                sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string ResolveApostrophe(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '\'')
            {
                char prev = i > 0 ? char.ToLower(text[i - 1]) : '\0';
                sb.Append(prev is 'o' or 'g' ? 'ʻ' : 'ʼ');
            }
            else
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    public static string NormalizeApostrophes(string text) =>
        ResolveApostrophe(NormalizeApostrophe(text));

    // ── Public API ────────────────────────────────────────────────────────

    public static string CyrToLat(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var result = text;
        foreach (var (cyr, lat) in CyrToLatTable)
            result = result.Replace(cyr, lat, StringComparison.Ordinal);
        return result;
    }

    public static string LatToCyr(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        text = NormalizeApostrophes(text);

        var sb = new StringBuilder(text.Length);
        int i = 0;
        while (i < text.Length)
        {
            bool matched = false;
            foreach (var (lat, cyr) in LatToCyrMulti)
            {
                if (text.AsSpan(i).StartsWith(lat, StringComparison.Ordinal))
                {
                    sb.Append(cyr);
                    i += lat.Length;
                    matched = true;
                    break;
                }
            }
            if (!matched)
            {
                if (LatToCyrSingle.TryGetValue(text[i], out var cyr))
                    sb.Append(cyr);
                else
                    sb.Append(text[i]);
                i++;
            }
        }
        return sb.ToString();
    }

    public static bool HasCyrillic(string text) =>
        text.Any(c => c is >= 'Ѐ' and <= 'ӿ');

    public static bool HasLatin(string text) =>
        text.Any(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z');

    public static string NormalizeScript(string text, bool toLatin)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return toLatin ? CyrToLat(text) : LatToCyr(text);
    }
}
