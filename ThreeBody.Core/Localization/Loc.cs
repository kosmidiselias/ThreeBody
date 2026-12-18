using System.Globalization;

namespace ThreeBody.Core;

/// <summary>
/// The app's words in English, French, Greek, German, Spanish and Chinese (simplified). The math pages stay in
/// English. Every text has a key; each language's table holds the same keys (checked by the tests).
/// </summary>
public static class Loc
{
    /// <summary>The languages offered, as (code, name in that language).</summary>
    public static IReadOnlyList<(string Code, string Name)> Languages { get; } =
    [
        ("en", "English"),
        ("fr", "Français"),
        ("el", "Ελληνικά"),
        ("de", "Deutsch"),
        ("es", "Español"),
        ("zh", "中文"),
    ];

    internal static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Tables =
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = Strings.En,
            ["fr"] = Strings.Fr,
            ["el"] = Strings.El,
            ["de"] = Strings.De,
            ["es"] = Strings.Es,
            ["zh"] = Strings.Zh,
        };

    /// <summary>The table of one language, for the tests.</summary>
    public static IReadOnlyDictionary<string, string> Table(string code) => Tables[code];

    private static IReadOnlyList<string> _preferred = [CultureInfo.CurrentUICulture.Name];

    /// <summary>The language the user chose in Settings, or null to follow the device.</summary>
    public static string? Chosen { get; private set; }

    /// <summary>The language in use.</summary>
    public static string Code { get; private set; } = Detect([CultureInfo.CurrentUICulture.Name]);

    /// <summary>
    /// Sets the language: <paramref name="chosen"/> if it is one of <see cref="Languages"/>, otherwise the first of the
    /// device's <paramref name="preferred"/> languages that the app has, otherwise English.
    /// </summary>
    public static void Set(string? chosen, IReadOnlyList<string>? preferred = null)
    {
        if (preferred is not null) _preferred = preferred;
        Chosen = chosen is not null && Tables.ContainsKey(chosen) ? chosen : null;
        Code = Chosen ?? Detect(_preferred);
    }

    /// <summary>The first supported language among BCP-47 tags such as "el-GR" or "zh-Hans-CN"; English if none.</summary>
    public static string Detect(IEnumerable<string> preferred)
    {
        foreach (var tag in preferred)
        {
            if (string.IsNullOrEmpty(tag)) continue;
            string lang = tag.Split('-', '_')[0].ToLowerInvariant();
            if (Tables.ContainsKey(lang)) return lang;
        }
        return "en";
    }

    /// <summary>
    /// How numbers are written: the device's own format when following the device, otherwise that of the chosen
    /// language (a decimal comma in French, Greek, German and Spanish).
    /// </summary>
    public static CultureInfo Culture =>
        Chosen is null ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo(Code == "zh" ? "zh-Hans" : Code);

    /// <summary>The text for <paramref name="key"/> in the current language (English if it has none).</summary>
    public static string T(string key) =>
        Tables[Code].TryGetValue(key, out var s) ? s : Strings.En.TryGetValue(key, out var en) ? en : key;

    /// <summary>The text for <paramref name="key"/> with its {0}, {1}… filled in.</summary>
    public static string F(string key, params object?[] args) => string.Format(Culture, T(key), args);

    /// <summary>A short label that comes from the physics code ("Earth", "perigee", "Jacobi constant"); unchanged if it has no translation ("L4").</summary>
    public static string Phrase(string english) =>
        Tables[Code].TryGetValue("~" + english, out var s) ? s : english;

    private static readonly HashSet<string> SuvakovIds = ["butterfly", "moth", "yinyang", "dragonfly", "goggles"];

    /// <summary>A system's name in the current language.</summary>
    public static string Name(Scenario s) => T("name." + s.Id);

    /// <summary>A system's name, with its seed for a random one ("Random triple #42").</summary>
    public static string Title(Scenario s, int seed) => s.IsRandom ? $"{Name(s)} #{seed}" : Name(s);

    /// <summary>A system's description in the current language.</summary>
    public static string Description(Scenario s) =>
        SuvakovIds.Contains(s.Id) && s.Period is double p ? F("desc.suvakov", p.ToString("0.##", Culture)) : T("desc." + s.Id);
}
