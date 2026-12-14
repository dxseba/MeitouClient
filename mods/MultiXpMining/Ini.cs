using System.Globalization;

namespace Meitou.MultiXpMining;

/// <summary>
/// One INI section: its name and its keys (names ignoring case; a key's first value wins, as Windows' profile reader reads it).
/// </summary>
sealed record IniSection(string Name, IReadOnlyDictionary<string, string> Keys);

/// <summary>
/// The INI reading and writing the original does through Windows' profile functions: <c>[section]</c> lines, <c>key=value</c> lines under them
/// (trimmed, surrounding quotes dropped), <c>;</c> comments; numbers and switches parsed as its reader parses them.
/// </summary>
static class Ini
{
    /// <summary>
    /// The sections of an INI file's lines, in file order.
    /// </summary>
    public static List<IniSection> Read(IEnumerable<string> lines)
    {
        var sections = new List<IniSection>();
        Dictionary<string, string>? keys = null;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';') continue;

            if (SectionName(line) is { } name)
            {
                keys = new(StringComparer.OrdinalIgnoreCase);
                sections.Add(new(name, keys));
                continue;
            }

            int eq = line.IndexOf('=');
            if (keys is not null && eq > 0) keys.TryAdd(line[..eq].Trim(), Unquoted(line[(eq + 1)..].Trim()));
        }

        return sections;
    }

    /// <summary>
    /// The section a trimmed line opens; null for any other line.
    /// </summary>
    public static string? SectionName(string line)
    {
        int close = line.IndexOf(']');
        return line.StartsWith('[') && close > 1 ? line[1..close].Trim() : null;
    }

    /// <summary>
    /// The key a trimmed <c>key=value</c> line sets; null for any other line.
    /// </summary>
    public static string? KeyOf(string line)
    {
        int eq = line.IndexOf('=');
        return eq > 0 && line[0] != ';' ? line[..eq].Trim() : null;
    }

    /// <summary>
    /// A number key: the fallback when missing, empty, not wholly a finite number; else held to 0..<paramref name="max"/>.
    /// </summary>
    public static float Number(IReadOnlyDictionary<string, string> keys, string key, float fallback, float max)
    {
        if (!keys.TryGetValue(key, out string? text) || text.Length == 0) return fallback;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value)) return fallback;

        return (float)Math.Clamp(value, 0, max);
    }

    /// <summary>
    /// A switch key: <c>true</c>, <c>yes</c>, <c>on</c>, <c>1</c> or <c>false</c>, <c>no</c>, <c>off</c>, <c>0</c> (ignoring case); the fallback
    /// for anything else or a missing key.
    /// </summary>
    public static bool Switch(IReadOnlyDictionary<string, string> keys, string key, bool fallback)
    {
        if (!keys.TryGetValue(key, out string? text)) return fallback;

        return text.ToLowerInvariant() switch
        {
            "true" or "yes" or "on" or "1" => true,
            "false" or "no" or "off" or "0" => false,
            _ => fallback,
        };
    }

    /// <summary>
    /// A number as the original writes one (<c>%.6g</c>).
    /// </summary>
    public static string Format(float value) => value.ToString("G6", CultureInfo.InvariantCulture);

    /// <summary>
    /// A value without the quotes around it.
    /// </summary>
    static string Unquoted(string value) =>
        value.Length >= 2 && value[0] == value[^1] && value[0] is '"' or '\'' ? value[1..^1] : value;
}
