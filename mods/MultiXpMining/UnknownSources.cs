using System.Collections.Concurrent;
using Meitou.Modding;

namespace Meitou.MultiXpMining;

/// <summary>
/// The original's <c>UnknownSources.ini</c>: buildings worked with Labouring that have no rule are written to the file in the port's folder,
/// disabled, on the interface's thread (never in the simulation step), at most 16 a frame. Only keys a section lacks are written, so the player's
/// values stay; a failed write is logged and retried after 5 s.
/// </summary>
sealed class UnknownSources(string path, Action<string> logError)
{
    /// <summary>
    /// The most sources written in one frame.
    /// </summary>
    const int PerFrame = 16;

    /// <summary>
    /// The wait before a failed write is retried (ms).
    /// </summary>
    const long RetryMilliseconds = 5000;

    /// <summary>
    /// Sources noted by the simulation, not yet taken by the interface.
    /// </summary>
    readonly ConcurrentQueue<Entry> _incoming = new();

    /// <summary>
    /// Sources waiting to be written.
    /// </summary>
    readonly Queue<Entry> _pending = new();

    /// <summary>
    /// When the next write may be tried (wall clock, ms).
    /// </summary>
    long _retryAt;

    /// <summary>
    /// Notes a source to record (any thread): its id, its name and the <c>[Defaults]</c> numbers written with it.
    /// </summary>
    public void Note(string id, string name, SourceRule defaults) => _incoming.Enqueue(new(id, name, defaults));

    /// <summary>
    /// The frame step: writes up to <see cref="PerFrame"/> waiting sources.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        while (_incoming.TryDequeue(out var entry)) _pending.Enqueue(entry);
        if (_pending.Count == 0 || Environment.TickCount64 < _retryAt) return;

        var batch = _pending.Take(PerFrame).ToList();
        try
        {
            Write(batch);
            foreach (var _ in batch) _pending.Dequeue();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logError($"cannot write discovery data: {path}: {e.Message}");
            _retryAt = Environment.TickCount64 + RetryMilliseconds;
        }
    }

    /// <summary>
    /// Adds the batch's missing keys to the file in one write.
    /// </summary>
    void Write(IReadOnlyList<Entry> batch)
    {
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : [];
        foreach (var entry in batch) AddMissing(lines, entry.Id, Pairs(entry));

        File.WriteAllLines(path, lines);
    }

    /// <summary>
    /// The keys of a recorded source: <c>Enabled=0</c>, its name and the <c>[Defaults]</c> numbers.
    /// </summary>
    static List<(string Key, string Value)> Pairs(Entry entry)
    {
        var pairs = new List<(string, string)> { ("Enabled", "0"), ("DisplayName", entry.Name) };
        for (int i = 0; i < TrainedSkills.Keys.Length; i++)
        {
            pairs.Add((TrainedSkills.Keys[i] + "Multiplier", Ini.Format(entry.Defaults.Skills[i].Multiplier)));
            pairs.Add((TrainedSkills.Keys[i] + "Cap", Ini.Format(entry.Defaults.Skills[i].Cap)));
        }

        return pairs;
    }

    /// <summary>
    /// Adds the pairs the section lacks at its end, or the whole section at the file's end.
    /// </summary>
    static void AddMissing(List<string> lines, string section, List<(string Key, string Value)> pairs)
    {
        int start = lines.FindIndex(l => string.Equals(Ini.SectionName(l.Trim()), section, StringComparison.OrdinalIgnoreCase));
        if (start < 0)
        {
            if (lines.Count > 0 && lines[^1].Trim().Length > 0) lines.Add("");
            lines.Add($"[{section}]");
            lines.AddRange(pairs.Select(p => $"{p.Key}={p.Value}"));
            return;
        }

        int end = start + 1;
        while (end < lines.Count && Ini.SectionName(lines[end].Trim()) is null) end++;

        var have = lines.Skip(start + 1).Take(end - start - 1).Select(l => Ini.KeyOf(l.Trim())).OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        int at = end;
        while (at > start + 1 && lines[at - 1].Trim().Length == 0) at--;

        lines.InsertRange(at, pairs.Where(p => !have.Contains(p.Key)).Select(p => $"{p.Key}={p.Value}"));
    }

    /// <summary>
    /// A source to record.
    /// </summary>
    sealed record Entry(string Id, string Name, SourceRule Defaults);
}
