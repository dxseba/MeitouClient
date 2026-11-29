using System.Globalization;
using System.Text;
using System.Text.Json;
using Meitou.Content;
using Meitou.Localisation;
using Meitou.Modding;

namespace Meitou.Mercenarie;

/// <summary>
/// The original's records in the player's language. Its data is written in French (the guild's armour, robotic arms, vendor and the Guild Armour
/// research, from <c>Holy Nation Mercenary Plastron.mod</c>), and its DLL shows them through its own catalogs (<c>Localization/&lt;lang&gt;.json</c>,
/// the French texts its source strings). Here a record text of the original's that matches a value of <c>fr.json</c> (accents, case and spacing
/// aside) is shown as the same key's value in the game's language (<c>en.json</c> when the original has no catalog for it). Display only.
/// </summary>
sealed class GuildNames
{
    const string OriginalItem = "3798671709", OriginalName = "Guild Escort Contracts";
    static readonly string[] Files = ["-Guild Escort Contracts.mod", "-Holy Nation Mercenary Plastron.mod"];

    readonly Dictionary<string, string> _shown = new(StringComparer.Ordinal);

    GuildNames(Dictionary<string, string> french, Dictionary<string, string> target)
    {
        foreach (var (key, text) in french)
        {
            if (target.TryGetValue(key, out string? shown) && shown.Length > 0) _shown.TryAdd(Normal(text), shown);
        }
    }

    /// <summary>The names from the installed original's catalogs; null (logged) when it or its catalogs are missing, or the game is in French.</summary>
    public static GuildNames? Load(ModContext context)
    {
        string language = context.Language.Length >= 2 ? context.Language[..2].ToLowerInvariant() : "en";
        if (language == "fr") return null;

        if (OriginalFolder(context) is not { } folder || Catalog(folder, "fr") is not { } french)
        {
            context.Log("the original's Localization/fr.json was not found: its French item and research names stay as they are");
            return null;
        }

        var target = Catalog(folder, language) ?? Catalog(folder, "en");
        return target is null ? null : new GuildNames(french, target);
    }

    /// <summary>The shown-text source: a record of the original's whose text the French catalog holds.</summary>
    public string? Text(ShownTextContext c)
    {
        if (c.Kind != ShownTextKind.Record || !Files.Any(f => c.Key.Contains(f, StringComparison.Ordinal))) return null;

        return _shown.GetValueOrDefault(Normal(c.Text));
    }

    static Dictionary<string, string>? Catalog(string folder, string language)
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
    static string? OriginalFolder(ModContext context)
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
