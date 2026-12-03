namespace Meitou.MultiXpMining;

/// <summary>
/// The SourceData tables: every <c>*.ini</c> of the original's <c>SourceData</c> folder in file-name order, then those of the port's own
/// <c>SourceData</c> folder the same way. Read on the interface's thread; fixed once read.
/// </summary>
sealed class SourceTables(IReadOnlyList<IniSection> sections, int files)
{
    /// <summary>
    /// The tables' folder under a mod's.
    /// </summary>
    const string Folder = "SourceData";

    /// <summary>
    /// The section the reader skips (the tables' version).
    /// </summary>
    const string Metadata = "Metadata";

    /// <summary>
    /// The files' sections in reading order.
    /// </summary>
    public IReadOnlyList<IniSection> Sections { get; } = sections;

    /// <summary>
    /// How many files were read.
    /// </summary>
    public int Files { get; } = files;

    /// <summary>
    /// Reads the tables of the given mod folders (a null folder is skipped); a file that cannot be read is logged and left out.
    /// </summary>
    public static SourceTables Load(IEnumerable<string?> roots, Action<string> logError)
    {
        var sections = new List<IniSection>();
        int files = 0;
        foreach (string path in roots.OfType<string>().SelectMany(root => FilesOf(Path.Combine(root, Folder))))
        {
            try
            {
                sections.AddRange(Ini.Read(File.ReadAllLines(path)));
                files++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logError($"cannot read {path}: {e.Message}");
            }
        }

        return new(sections, files);
    }

    /// <summary>
    /// The rules by source id (ignoring case): each section in order over the rule an earlier section of the same id left, else over
    /// <paramref name="defaults"/>, key by key.
    /// </summary>
    public IReadOnlyDictionary<string, SourceRule> Rules(SourceRule defaults)
    {
        var rules = new Dictionary<string, SourceRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in Sections)
        {
            if (string.Equals(section.Name, Metadata, StringComparison.OrdinalIgnoreCase)) continue;

            rules[section.Name] = Read(rules.GetValueOrDefault(section.Name) ?? defaults, section.Keys);
        }

        return rules;
    }

    /// <summary>
    /// A folder's INI files in file-name order; none when it does not exist.
    /// </summary>
    static IEnumerable<string> FilesOf(string folder) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, "*.ini").OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase) : [];

    /// <summary>
    /// A section's keys over <paramref name="start"/>.
    /// </summary>
    static SourceRule Read(SourceRule start, IReadOnlyDictionary<string, string> keys)
    {
        var skills = new SkillRule[TrainedSkills.Keys.Length];
        for (int i = 0; i < skills.Length; i++)
        {
            string name = TrainedSkills.Keys[i];
            var was = start.Skills[i];
            skills[i] = new(Ini.Number(keys, name + "Multiplier", was.Multiplier, TrainedSkills.MaxMultiplier),
                Ini.Number(keys, name + "Cap", was.Cap, TrainedSkills.MaxCap));
        }

        string displayName = keys.GetValueOrDefault("DisplayName") ?? start.DisplayName;
        return new(Ini.Switch(keys, "Enabled", start.Enabled), displayName, skills);
    }
}
