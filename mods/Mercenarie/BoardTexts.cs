namespace Meitou.Mercenarie;

/// <summary>
/// The board's labels from the original's own interface catalog (<c>Localization/&lt;lang&gt;.json</c>, keys such as <c>board.design.title</c>),
/// in the game's language, else English, else the text given; so the board reads as the original's in its six languages.
/// </summary>
sealed class BoardTexts
{
    public static BoardTexts Empty { get; } = new([], []);

    readonly Dictionary<string, string> _language, _english;

    BoardTexts(Dictionary<string, string> language, Dictionary<string, string> english) => (_language, _english) = (language, english);

    /// <summary>The catalogs under <paramref name="originalFolder"/> for the game language <paramref name="code"/> (<c>de_DE</c>, <c>fr</c>...).</summary>
    public static BoardTexts Load(string? originalFolder, string code)
    {
        if (originalFolder is null) return Empty;

        string language = code.Length >= 2 ? code[..2].ToLowerInvariant() : "en";
        var english = GuildNames.Catalog(originalFolder, "en") ?? [];
        return new BoardTexts(GuildNames.Catalog(originalFolder, language) ?? english, english);
    }

    /// <summary>The text of <paramref name="key"/>; <paramref name="fallback"/> when neither catalog has it.</summary>
    public string this[string key, string fallback] =>
        _language.GetValueOrDefault(key) is { Length: > 0 } text ? text : _english.GetValueOrDefault(key) is { Length: > 0 } en ? en : fallback;
}
