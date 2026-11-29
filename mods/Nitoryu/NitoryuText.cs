using System.Text;

namespace Meitou.Nitoryu;

/// <summary>
/// The original's texts (its <c>lang\TRANSLATING.md</c>): <c>key=text</c> lines of <c>lang\en.ini</c>, then of <c>lang\&lt;code&gt;.ini</c> for
/// the language, read from the installed original. <c>[General] language</c> <c>auto</c> takes the game's (the first part of its locale,
/// <c>de_DE</c> = <c>de</c>); a missing or empty text shows in English, and a key the files lack shows the port's own English. <c>\n</c> in a
/// text is a line break; <c>{name}</c> fields are filled by <see cref="Format"/>.
/// </summary>
sealed class NitoryuText
{
    readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);

    /// <summary>The language code the texts were read for (<c>en</c> when none other has a file).</summary>
    public string Language { get; private set; } = "en";

    /// <summary>The texts for <paramref name="setting"/> (<c>auto</c> or a code), from <paramref name="langFolder"/>; none: the port's English.</summary>
    public static NitoryuText Load(string? langFolder, string setting, string gameLocale, Action<string> log)
    {
        var text = new NitoryuText();
        if (langFolder is null) return text;

        string code = setting is "" or "auto" ? Code(gameLocale) : setting;
        int english = text.Read(Path.Combine(langFolder, "en.ini"), log);
        int own = code == "en" ? 0 : text.Read(Path.Combine(langFolder, code + ".ini"), log);
        if (own > 0) text.Language = code;

        log($"language {text.Language} (asked {code}), {own} texts from {code}.ini, en.ini {(english > 0 ? $"{english} texts" : "missing")}");
        return text;
    }

    /// <summary>The <c>[Stats]</c> keys that are settings, not texts.</summary>
    static readonly HashSet<string> StatsSettings =
        new(["show", "group", "rank_colours", "rank_in_title", "rank_up_message", "panel_pair_bonus"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The original's own overrides: a non-empty <c>Nitoryu.ini</c> <c>[Stats]</c> key named as a <c>stats.*</c> text without the prefix
    /// (<c>label=</c>, <c>in_fight=</c>, <c>rank3_opens=</c>) replaces that text in every language.
    /// </summary>
    public void OverrideStats(IEnumerable<(string Key, string Value)> section)
    {
        foreach (var (key, value) in section)
        {
            if (value.Length == 0 || StatsSettings.Contains(key)) continue;

            _texts["stats." + key.ToLowerInvariant()] = value.Replace("\\n", "\n", StringComparison.Ordinal);
        }
    }

    /// <summary>The two-letter code of a locale (<c>ru_RU</c> = <c>ru</c>); <c>en</c> for none.</summary>
    static string Code(string locale)
    {
        string code = locale.Split('_', '-', '.')[0].Trim().ToLowerInvariant();
        return code.Length > 0 ? code : "en";
    }

    int Read(string path, Action<string> log)
    {
        if (!File.Exists(path)) return 0;

        try
        {
            int n = 0;
            foreach (string raw in File.ReadLines(path, Encoding.UTF8))
            {
                if (Line(raw.Trim()) is not var (key, value) || value.Length == 0) continue;

                _texts[key] = value;
                n++;
            }

            return n;
        }
        catch (IOException e)
        {
            log($"{Path.GetFileName(path)} not read: {e.Message}");
            return 0;
        }
    }

    static (string Key, string Value)? Line(string line)
    {
        if (line.Length == 0 || line[0] is ';' or '#' or '[') return null;

        int eq = line.IndexOf('=');
        if (eq <= 0) return null;

        return (line[..eq].Trim(), line[(eq + 1)..].Trim().Replace("\\n", "\n", StringComparison.Ordinal));
    }

    /// <summary>The text of <paramref name="key"/>, else <paramref name="english"/>.</summary>
    public string this[string key, string english] => _texts.GetValueOrDefault(key, english);

    /// <summary>Whether the files have <paramref name="key"/>.</summary>
    public bool Has(string key) => _texts.ContainsKey(key);

    /// <summary>The text of <paramref name="key"/> (else <paramref name="english"/>) with each <c>{name}</c> of <paramref name="fields"/> filled.</summary>
    public string Format(string key, string english, params (string Name, string Value)[] fields)
    {
        var sb = new StringBuilder(this[key, english]);
        foreach (var (name, value) in fields) sb.Replace("{" + name + "}", value);
        return sb.ToString();
    }
}
