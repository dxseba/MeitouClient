using System.Text;
using Meitou.Localisation;

namespace Meitou.Mercenarie;

/// <summary>
/// The original's record catalog in the game's language: <c>locale/&lt;code&gt;/gamedata.po</c> (Kenshi's game-data catalog format), each entry
/// named by its record's string id (<c>#:</c>, a <c>:n</c> suffix numbering the record's further texts) and field (the <c>msgctxt</c> after its
/// last comma; empty for the name). The game's language folder by its code, else one of the same language, else <c>en_GB</c>.
/// </summary>
static class RecordCatalog
{
    const string Fallback = "en_GB";

    /// <summary>The translated texts by (record string id, field); null when the original ships no catalog for the language.</summary>
    public static Dictionary<(string Id, string Field), string>? Read(string folder, string language)
    {
        string root = Path.Combine(folder, "locale");
        if (!Directory.Exists(root)) return null;

        string? found = LanguageFolder(root, language) ?? LanguageFolder(root, Fallback);
        string? path = found is null ? null : Path.Combine(found, "gamedata.po");
        if (path is null || !File.Exists(path)) return null;

        try
        {
            return Parse(File.ReadAllLines(path, Encoding.UTF8));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The folder of <paramref name="language"/>: its exact name ignoring case, else the first of the same language part.</summary>
    static string? LanguageFolder(string root, string language)
    {
        var folders = Directory.GetDirectories(root).Order(StringComparer.Ordinal).ToArray();
        string part = language.Split('_')[0];

        return folders.FirstOrDefault(f => Path.GetFileName(f).Equals(language, StringComparison.OrdinalIgnoreCase))
            ?? folders.FirstOrDefault(f => Path.GetFileName(f).Split('_')[0].Equals(part, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The entries with a reference, a context and a translation; a later entry of the same id and field wins.</summary>
    static Dictionary<(string, string), string> Parse(IEnumerable<string> lines)
    {
        var texts = new Dictionary<(string, string), string>();
        var entry = new Entry();
        foreach (string raw in lines.Append(""))
        {
            string line = raw.Trim();
            if (line.Length == 0)
            {
                entry.AddTo(texts);
                entry = new Entry();
            }
            else entry.Read(line);
        }

        return texts;
    }

    /// <summary>One catalog entry being read: its reference and the field the last keyword line started.</summary>
    sealed class Entry
    {
        string? _reference, _context, _translation;
        string _field = "";

        public void Read(string line)
        {
            if (line.StartsWith("#:", StringComparison.Ordinal)) _reference ??= line[2..].Trim();
            else if (line.StartsWith('"')) Append(Unquote(line));
            else if (line.StartsWith("msgctxt ", StringComparison.Ordinal)) Start("msgctxt", line[8..]);
            else if (line.StartsWith("msgid ", StringComparison.Ordinal)) Start("msgid", line[6..]);
            else if (line.StartsWith("msgstr ", StringComparison.Ordinal)) Start("msgstr", line[7..]);
        }

        public void AddTo(Dictionary<(string, string), string> texts)
        {
            if (_reference is null || _context is null || string.IsNullOrEmpty(_translation)) return;

            string id = RecordId(_reference), field = _context[(_context.LastIndexOf(',') + 1)..];
            texts[(id, field.Length == 0 ? ShownText.RecordName : field)] = _translation;
        }

        void Start(string field, string quoted)
        {
            _field = field;
            Append(Unquote(quoted));
        }

        void Append(string text)
        {
            if (_field == "msgctxt") _context += text;
            else if (_field == "msgstr") _translation += text;
        }
    }

    /// <summary>A reference without its <c>:n</c> suffix (the record's further texts).</summary>
    static string RecordId(string reference)
    {
        int colon = reference.LastIndexOf(':');
        return colon > 0 && reference[(colon + 1)..].All(char.IsAsciiDigit) ? reference[..colon] : reference;
    }

    /// <summary>A quoted PO string's text: the quotes off, <c>\n</c>, <c>\t</c>, <c>\"</c> and <c>\\</c> read.</summary>
    static string Unquote(string quoted)
    {
        string s = quoted.Trim();
        if (s.Length < 2 || s[0] != '"' || s[^1] != '"') return "";

        var text = new StringBuilder(s.Length);
        for (int i = 1; i < s.Length - 1; i++)
        {
            char c = s[i];
            if (c != '\\' || i + 1 >= s.Length - 1)
            {
                text.Append(c);
                continue;
            }

            char next = s[++i];
            text.Append(next switch { 'n' => '\n', 't' => '\t', _ => next });
        }

        return text.ToString();
    }
}
