using System.Globalization;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace Meitou.Nitoryu;

/// <summary>
/// The original's settings (<see cref="SettingsTable"/>): each <c>nitoryu ...</c> field of GLOBAL CONSTANTS (the data, which a later mod may
/// change) at its shipped default, overridden by the matching uncommented key of the original's <c>Nitoryu.ini</c>, then clamped to its
/// range, logged once per field as the original does (<c>setting_clamped</c>). The ini keys with no field are read with their defaults.
/// </summary>
sealed partial class NitoryuConfig
{
    static readonly Dictionary<string, Setting> ByField = SettingsTable.Fields.ToDictionary(s => s.Field, StringComparer.Ordinal);
    static readonly Dictionary<string, string> IniDefaults =
        SettingsTable.IniOnly.ToDictionary(k => k.Key, k => k.Default, StringComparer.OrdinalIgnoreCase);

    readonly GameRecord? _constants;
    readonly Dictionary<string, string> _ini;
    readonly Action<string> _log;

    NitoryuConfig(GameRecord? constants, Dictionary<string, string> ini, Action<string> log)
    {
        _constants = constants;
        _ini = ini;
        _log = log;
    }

    /// <summary>The settings from <paramref name="db"/>'s GLOBAL CONSTANTS and the ini at <paramref name="iniPath"/> (none: the data alone).</summary>
    public static NitoryuConfig Load(GameDatabase db, string? iniPath, Action<string> log)
    {
        var constants = db.OfType(FcsRecordType.Constants).FirstOrDefault(r => r.Name == "GLOBAL CONSTANTS")
            ?? db.OfType(FcsRecordType.Constants).FirstOrDefault();
        var config = new NitoryuConfig(constants, ReadIni(iniPath, log), log);
        config.Fill();
        return config;
    }

    /// <summary>The ini's <c>section.key</c> values, comment lines left out.</summary>
    static Dictionary<string, string> ReadIni(string? path, Action<string> log)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (path is null || !File.Exists(path)) return values;

        try
        {
            string section = "";
            foreach (string raw in File.ReadLines(path))
            {
                ReadIniLine(raw.Trim(), ref section, values);
            }
        }
        catch (IOException e)
        {
            log($"Nitoryu.ini not read: {e.Message}");
        }

        return values;
    }

    static void ReadIniLine(string line, ref string section, Dictionary<string, string> values)
    {
        if (line.Length == 0 || line[0] is ';' or '#') return;

        if (line[0] == '[' && line.EndsWith(']'))
        {
            section = line[1..^1].Trim();
            return;
        }

        int eq = line.IndexOf('=');
        if (eq > 0) values[$"{section}.{line[..eq].Trim()}"] = line[(eq + 1)..].Trim();
    }

    /// <summary>Whether the ini sets <paramref name="sectionKey"/> (uncommented).</summary>
    public bool IniHas(string sectionKey) => _ini.ContainsKey(sectionKey);

    /// <summary>The ini's uncommented keys of <paramref name="section"/> (without the section), with their values.</summary>
    public IEnumerable<(string Key, string Value)> IniSection(string section)
    {
        string prefix = section + ".";
        foreach (var (key, value) in _ini)
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) yield return (key[prefix.Length..], value);
        }
    }

    /// <summary>
    /// The text <paramref name="sectionKey"/> has now: the ini's, else (for a key with a field) the data's or the shipped default, else the ini
    /// key's shipped default; "" for a key neither has (the <c>[Animations]</c> switches).
    /// </summary>
    public string Current(string sectionKey)
    {
        var field = SettingsTable.Fields.FirstOrDefault(s => s.Ini.Equals(sectionKey, StringComparison.OrdinalIgnoreCase));
        return field.Field is not null ? Raw(field) : IniRaw(sectionKey);
    }

    /// <summary>
    /// Sets ini keys as the Mods page's settings give them (each wins as an uncommented key would) and reads every setting again. Serial: the
    /// simulation reads the settings while a tick runs.
    /// </summary>
    public void Override(IEnumerable<(string Key, string Value)> values)
    {
        foreach (var (key, value) in values) _ini[key] = value;
        Fill();
    }

    /// <summary>An ini key with no constants field: its value, else its shipped default (<see cref="SettingsTable.IniOnly"/>), else "".</summary>
    public string IniRaw(string sectionKey) =>
        _ini.TryGetValue(sectionKey, out var v) ? v : IniDefaults.GetValueOrDefault(sectionKey, "");

    bool IniBool(string sectionKey) => IsTrue(IniRaw(sectionKey));

    float IniFloat(string sectionKey) => ParseFloat(IniRaw(sectionKey)) ?? ParseFloat(IniDefaults.GetValueOrDefault(sectionKey, "")) ?? 0;

    int IniInt(string sectionKey) => (int)MathF.Round(IniFloat(sectionKey));

    static bool IsTrue(string text) => text.Trim().ToLowerInvariant() is "1" or "true" or "on" or "yes";

    static float? ParseFloat(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : null;

    /// <summary>The raw text of <paramref name="s"/>: the ini key's, else the data's field, else the shipped default.</summary>
    string Raw(Setting s)
    {
        if (s.Ini.Length > 0 && _ini.TryGetValue(s.Ini, out var text)) return text;
        if (_constants is null) return s.Default;

        string key = "nitoryu " + s.Field;
        return s.Kind switch
        {
            SettingKind.Bool => _constants.GetBool(key, IsTrue(s.Default)) ? "1" : "0",
            SettingKind.Int or SettingKind.Float => DataNumber(key)?.ToString(CultureInfo.InvariantCulture) ?? s.Default,
            _ => _constants.GetString(key, s.Default),
        };
    }

    float? DataNumber(string key)
    {
        float f = _constants!.GetFloat(key, float.NaN);
        if (!float.IsNaN(f)) return f;

        int i = _constants.GetInt(key, int.MinValue);
        return i != int.MinValue ? i : null;
    }

    readonly HashSet<string> _clampLogged = new(StringComparer.Ordinal);

    float Clamp(Setting s, float v)
    {
        float c = Math.Min(Math.Max(v, s.Min ?? v), s.Max ?? v);
        if (c != v) LogClamp(s, v.ToString(CultureInfo.InvariantCulture));
        return c;
    }

    void LogClamp(Setting s, string value)
    {
        if (_clampLogged.Add(s.Field)) _log($"setting clamped: nitoryu {s.Field} = {value}, range {s.Min?.ToString() ?? "-"}..{s.Max?.ToString() ?? "-"}");
    }

    float F(string field)
    {
        var s = ByField[field];
        return Clamp(s, ParseFloat(Raw(s)) ?? ParseFloat(s.Default) ?? 0);
    }

    int I(string field) => (int)MathF.Round(F(field));

    bool B(string field)
    {
        var s = ByField[field];
        return IsTrue(Raw(s));
    }

    string S(string field) => Raw(ByField[field]).Trim();

    Curve C(string field)
    {
        var s = ByField[field];
        var (curve, clamped) = Curve.Parse(Raw(s), s.Default).Clamp(s.Min, s.Max);
        if (clamped) LogClamp(s, Raw(s));
        return curve;
    }

    float[] L(string field)
    {
        var s = ByField[field];
        var values = Floats(Raw(s));
        if (values.Length == 0) values = Floats(s.Default);
        return [.. values.Select(v => Clamp(s, v))];
    }

    static float[] Floats(string text) => [.. text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(t => ParseFloat(t) ?? 0)];
}
