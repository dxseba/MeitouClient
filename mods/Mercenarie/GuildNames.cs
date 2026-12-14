using System.Globalization;
using System.Text;
using System.Text.Json;
using Meitou.Content;
using Meitou.Localisation;
using Meitou.Modding;

namespace Meitou.Mercenarie;

/// <summary>
/// The original's records in the player's language. Its data is written in French (the guild's armour, robotic arms, vendor and the Guild Armour
/// research, from <c>Holy Nation Mercenary Plastron.mod</c>), and it ships record catalogs (<c>locale/&lt;code&gt;/gamedata.po</c>,
/// <see cref="RecordCatalog"/>): a record text it lists is shown as that catalog gives it, by record id and field. Any other record text of the
/// original's that matches a value of its interface catalog <c>Localization/fr.json</c> (accents, case and spacing aside) is shown as the same
/// key's value in the game's language (<c>en.json</c> when the original has no catalog for it). Display only.
/// </summary>
sealed class GuildNames
{
    const string OriginalItem = "3798671709", OriginalName = "Guild Escort Contracts";
    static readonly string[] Files = ["-Guild Escort Contracts.mod", "-Holy Nation Mercenary Plastron.mod"];

    readonly Dictionary<string, string> _shown = new(StringComparer.Ordinal);
    readonly Dictionary<(string Id, string Field), string> _records;

    GuildNames(Dictionary<(string, string), string>? records, Dictionary<string, string> french, Dictionary<string, string> target)
    {
        _records = records ?? [];
        foreach (var (key, text) in french)
        {
            if (target.TryGetValue(key, out string? shown) && shown.Length > 0) _shown.TryAdd(Normal(text), shown);
        }
    }

    /// <summary>The names from the installed original's catalogs; null (logged) when it or all its catalogs are missing.</summary>
    public static GuildNames? Load(ModContext context)
    {
        if (OriginalFolder(context) is not { } folder)
        {
            context.Log("the original's folder was not found: its French item and research names stay as they are");
            return null;
        }

        var records = RecordCatalog.Read(folder, context.Language);
        string language = context.Language.Length >= 2 ? context.Language[..2].ToLowerInvariant() : "en";
        var french = language == "fr" ? null : Catalog(folder, "fr");
        var target = french is null ? null : Catalog(folder, language) ?? Catalog(folder, "en");
        if (records is null && target is null)
        {
            context.Log("the original's locale/<language>/gamedata.po and Localization/fr.json were not found: its French names stay as they are");
            return null;
        }

        context.Log($"{records?.Count ?? 0} record texts from the original's gamedata.po");
        return new GuildNames(records, french ?? [], target ?? []);
    }

    /// <summary>The shown-text source: a record text the original's record catalog lists, else one its French interface catalog holds.</summary>
    public string? Text(ShownTextContext c)
    {
        if (c.Kind != ShownTextKind.Record) return null;
        if (_records.TryGetValue((c.Key, c.Field), out string? listed)) return listed;
        if (!Files.Any(f => c.Key.Contains(f, StringComparison.Ordinal))) return null;

        return _shown.GetValueOrDefault(Normal(c.Text));
    }

    internal static Dictionary<string, string>? Catalog(string folder, string language)
    {
        string path = Path.Combine(folder, "Localization", language + ".json");
        if (!File.Exists(path)) return null;

        try
        {
            using var stream = File.OpenRead(path);
            var all = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(stream) ?? [];
            return all.Where(e => e.Value.ValueKind == JsonValueKind.String).ToDictionary(e => e.Key, e => e.Value.GetString()!, StringComparer.Ordinal);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>A text without accents, in lower case, with its spaces collapsed.</summary>
    static string Normal(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (char ch in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) plain.Append(char.ToLowerInvariant(ch));
        }

        return string.Join(' ', plain.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The original's folder: its Workshop folder beside this mod's, else the mod of its name; null when absent.</summary>
    internal static string? OriginalFolder(ModContext context)
    {
        string? beside = Path.GetDirectoryName(Path.GetFullPath(context.Folder)) is { } parent ? Path.Combine(parent, OriginalItem) : null;
        if (beside is not null && Directory.Exists(beside)) return beside;

        try
        {
            return GameInstall.Locate() is { } install ? ModList.Discover(install).FirstOrDefault(m => m.Name == OriginalName)?.Folder : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            context.Log($"mod folders not read: {e.Message}");
            return null;
        }
    }
}
