using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using Meitou.Modding;

namespace Meitou.Nitoryu;

/// <summary>
/// Joins the Mods page's settings (<see cref="NitoryuSettings"/>) to the original's settings (<see cref="NitoryuConfig"/>): each <c>[Ini]</c>
/// setting starts at the value the data and <c>Nitoryu.ini</c> give it (<see cref="Seed"/>); the player's saved values, and each change on the
/// page, are set as that ini key (the <c>run_stances</c> bits as one list), read again in the system's serial step (<see cref="ApplyPending"/>).
/// The labels, hints, choices and headers show the original's <c>mcm.*</c> texts of the player's language (<see cref="Translations"/>).
/// </summary>
sealed class SettingsBridge(NitoryuSettings settings, NitoryuConfig config)
{
    /// <summary>The sub-groups' English names (the attributes') and the original's header ids (<c>mcm.h.&lt;id&gt;</c>).</summary>
    static readonly Dictionary<string, string> Headers = new(StringComparer.Ordinal)
    {
        ["Main"] = "main",
        ["Animations: run"] = "anim_run",
        ["Balance (a modpack may set these in FCS)"] = "tuning",
        ["Animations: blocks and hits"] = "anim_blocks",
        ["Animations: draw, sheathe, stances"] = "anim_draw",
        ["Animations: strikes (off = the move is not used)"] = "anim_strikes",
        ["Animations: the specials (off = the game's animation)"] = "anim_specials",
        ["Inventory buttons"] = "buttons",
        ["NPCs"] = "npc",
        ["Speed caps"] = "speed",
        ["Left arm (leave it alone unless a race looks wrong)"] = "offhand",
        ["Marks above the heads"] = "marks",
        ["Stats window"] = "stats",
    };

    static readonly (PropertyInfo Property, IniAttribute Ini, SettingAttribute Setting)[] Rows =
    [
        .. typeof(NitoryuSettings).GetProperties()
            .Select(p => (p, p.GetCustomAttribute<IniAttribute>(), p.GetCustomAttribute<SettingAttribute>()))
            .Where(r => r.Item2 is not null && r.Item3 is not null)
            .Select(r => (r.p, r.Item2!, r.Item3!)),
    ];

    readonly ConcurrentQueue<(string Key, string Value)> _pending = new();
    readonly Dictionary<string, string> _seeded = new(StringComparer.Ordinal);

    #region Values

    /// <summary>Sets every row to the value the data and the ini give it, before the page sets the player's saved ones.</summary>
    public void Seed()
    {
        foreach (var (property, ini, setting) in Rows)
        {
            if (SeedValue(property, ini, setting) is { } value) property.SetValue(settings, value);
            _seeded[property.Name] = Text(property, ini);
        }
    }

    object? SeedValue(PropertyInfo property, IniAttribute ini, SettingAttribute setting)
    {
        if (ini.Bit > 0) return config.RunStances.Contains(ini.Bit);

        string text = config.Current(ini.Key).Trim();
        if (text.Length == 0) return null;

        var type = property.PropertyType;
        if (type == typeof(bool)) return text.ToLowerInvariant() is "1" or "true" or "on" or "yes";
        if (type == typeof(string)) return Option(ini, setting, text);
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return null;

        double clamped = Math.Clamp(f, setting.Min, setting.Max);
        // Boxed per branch: a conditional of int and float would make the int a float too.
        return type == typeof(int) ? (object)(int)Math.Round(clamped) : (float)clamped;
    }

    /// <summary>The option whose ini value is <paramref name="text"/> (ignoring case); null for none.</summary>
    static string? Option(IniAttribute ini, SettingAttribute setting, string text)
    {
        int i = Array.FindIndex(ini.Values, v => v.Equals(text, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i < setting.Options.Length ? setting.Options[i] : null;
    }

    /// <summary>
    /// After the page set the player's saved values: each one that differs from its seed wins at once (no world runs yet); then each change of
    /// the page is queued for the serial step.
    /// </summary>
    public void Attach(ModSettingsGroup group)
    {
        var changed = Rows.Where(r => Text(r.Property, r.Ini) != _seeded[r.Property.Name]).Select(r => Pair(r.Property, r.Ini)).ToList();
        if (changed.Count > 0) config.Override(changed);

        group.Changed += setting => Queue(setting.Key);
    }

    void Queue(string property)
    {
        foreach (var (p, ini, _) in Rows)
        {
            if (p.Name == property) _pending.Enqueue(Pair(p, ini));
        }
    }

    /// <summary>Sets the changes the page made since the last call (serial).</summary>
    public void ApplyPending()
    {
        if (_pending.IsEmpty) return;

        var values = new List<(string, string)>();
        while (_pending.TryDequeue(out var value)) values.Add(value);
        config.Override(values);
    }

    (string Key, string Value) Pair(PropertyInfo property, IniAttribute ini) => (ini.Key, ini.Bit > 0 ? Stances(ini.Key) : Text(property, ini));

    /// <summary>A row's value as its ini key writes it.</summary>
    string Text(PropertyInfo property, IniAttribute ini)
    {
        object? value = property.GetValue(settings);
        if (ini.Bit > 0) return value is true ? "1" : "0";

        return value switch
        {
            bool b => b ? "1" : "0",
            int i => i.ToString(CultureInfo.InvariantCulture),
            float f => f.ToString("R", CultureInfo.InvariantCulture),
            string s => ChoiceValue(property, ini, s),
            _ => "",
        };
    }

    static string ChoiceValue(PropertyInfo property, IniAttribute ini, string option)
    {
        var options = property.GetCustomAttribute<SettingAttribute>()!.Options;
        int i = Array.IndexOf(options, option);
        return i >= 0 && i < ini.Values.Length ? ini.Values[i] : option;
    }

    /// <summary>The ticked bits of the list <paramref name="key"/> as its value ("1,3"); none ticked is "0" (stance 4, as the original).</summary>
    string Stances(string key)
    {
        var ticked = Rows.Where(r => r.Ini.Key == key && r.Ini.Bit > 0 && r.Property.GetValue(settings) is true)
            .Select(r => r.Ini.Bit.ToString(CultureInfo.InvariantCulture));
        string list = string.Join(",", ticked);
        return list.Length > 0 ? list : "0";
    }

    #endregion

    #region Texts

    /// <summary>
    /// Each label, hint, choice and header's English (as the attributes write it) to the original's text of the player's language
    /// (<c>mcm.&lt;section&gt;.&lt;key&gt;</c>, <c>.tip</c>, <c>.&lt;value&gt;</c> or <c>.&lt;bit&gt;</c>, <c>mcm.h.&lt;id&gt;</c>), where
    /// they differ.
    /// </summary>
    public static Dictionary<string, string> Translations(NitoryuText text)
    {
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (_, ini, setting) in Rows)
        {
            string key = "mcm." + ini.Key.ToLowerInvariant() + (ini.Bit > 0 ? "." + ini.Bit.ToString(CultureInfo.InvariantCulture) : "");
            Add(pairs, text, setting.Label, key);
            Add(pairs, text, setting.Hint, key + ".tip");
            for (int i = 0; i < setting.Options.Length && i < ini.Values.Length; i++) Add(pairs, text, setting.Options[i], key + "." + ini.Values[i]);
        }

        foreach (var (english, id) in Headers) Add(pairs, text, english, "mcm.h." + id);
        return pairs;
    }

    static void Add(Dictionary<string, string> pairs, NitoryuText text, string english, string key)
    {
        if (english.Length == 0 || !text.Has(key)) return;

        string shown = text[key, english];
        if (shown != english) pairs.TryAdd(english, shown);
    }

    #endregion
}
