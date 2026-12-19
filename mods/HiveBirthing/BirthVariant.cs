namespace Meitou.HiveBirthing;

/// <summary>
/// One hive birthing mod's rules (its README "Rules"): which player characters are its queens, what each may birth and at what cost, and its
/// menu's timing. The rest (the button, the popup, the birth itself) is shared by the hive birthing ports.
/// </summary>
abstract class BirthVariant
{
    /// <summary>
    /// The name the original logs under, used for this port's log lines.
    /// </summary>
    public abstract string LogName { get; }

    /// <summary>
    /// How long the queen is knocked out after a birth (seconds).
    /// </summary>
    public abstract float QueenKnockout { get; }

    /// <summary>
    /// The popup's width (pixels; its height is 100 in every original).
    /// </summary>
    public abstract float MenuWidth { get; }

    /// <summary>
    /// Every template a birth may use, checked once against the data so missing ones are logged and not offered.
    /// </summary>
    public abstract IReadOnlyList<string> Templates { get; }

    /// <summary>
    /// The frames the pointer may be off the popup before it hides, by whether it has been over the popup since it opened.
    /// </summary>
    public abstract int HideFrames(bool hovered);

    /// <summary>
    /// What a character whose <see cref="NamePool"/> is <paramref name="pool"/> may birth; null when it is not this mod's queen.
    /// </summary>
    public abstract BirthPlan? Plan(string pool);
}

/// <summary>
/// What a queen pays with: hunger (raw 0 to 3) or blood (an organic queen's and a robotic queen's "oil").
/// </summary>
enum BirthResource
{
    Hunger,
    Blood,
}

/// <summary>
/// A queen's births: what she pays with, the least of it that shows GIVE BIRTH (else <paramref name="LowCaption"/>), and the menu's rows in
/// order (worker, soldier, prince).
/// </summary>
sealed record BirthPlan(BirthResource Resource, float ReadyAt, string LowCaption, IReadOnlyList<BirthKind> Kinds);

/// <summary>
/// One menu row: its index in the original menu (0 worker, 1 soldier, 2 prince), caption, CHARACTER template and cost.
/// </summary>
sealed record BirthKind(int Index, string Caption, string Template, float Cost);

/// <summary>
/// The text the originals match their rules against: a space, then the race's name, the character's template's name and the character's name,
/// each after a space and left out when missing, lower-cased (ASCII letters only, as the C runtime's <c>tolower</c>).
/// </summary>
static class NamePool
{
    public static string Of(string? race, string? template, string name)
    {
        var pool = new System.Text.StringBuilder();
        if (race is not null) pool.Append(' ').Append(race);
        if (template is not null) pool.Append(' ').Append(template);
        pool.Append(' ').Append(name);
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] is >= 'A' and <= 'Z') pool[i] = (char)(pool[i] + ('a' - 'A'));
        }

        return pool.ToString();
    }

    /// <summary>
    /// The Dark and Radiant mods' "any queen" test: no drone word (worker, soldier, drone, or prince outside "princess"), and a queen word
    /// (queen, quen, mother or princess).
    /// </summary>
    public static bool IsAnyQueen(string pool)
    {
        if (pool.Contains("worker", StringComparison.Ordinal) || pool.Contains("soldier", StringComparison.Ordinal)) return false;
        if (pool.Contains("drone", StringComparison.Ordinal)) return false;
        if (pool.Replace("princess", "________", StringComparison.Ordinal).Contains("prince", StringComparison.Ordinal)) return false;

        return pool.Contains("queen", StringComparison.Ordinal) || pool.Contains("quen", StringComparison.Ordinal)
            || pool.Contains("mother", StringComparison.Ordinal) || pool.Contains("princess", StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether <paramref name="pool"/> contains any of <paramref name="words"/>.
    /// </summary>
    public static bool HasAny(string pool, params ReadOnlySpan<string> words)
    {
        foreach (string word in words)
        {
            if (pool.Contains(word, StringComparison.Ordinal)) return true;
        }

        return false;
    }
}
