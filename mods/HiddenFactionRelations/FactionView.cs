using System.Globalization;
using Meitou.Simulation.Population;

namespace Meitou.HiddenFactionRelations;

/// <summary>
/// The sort choices, in the original's order (index 0 the default).
/// </summary>
enum FactionSort
{
    /// <summary>
    /// Relation, lowest first.
    /// </summary>
    RelationAscending,

    /// <summary>
    /// Relation, highest first.
    /// </summary>
    RelationDescending,

    /// <summary>
    /// Name A to Z.
    /// </summary>
    NameAscending,

    /// <summary>
    /// Name Z to A.
    /// </summary>
    NameDescending,
}

/// <summary>
/// One faction of the list: its index, shown name, origin (the data file its record comes from) and the relation with the player.
/// </summary>
readonly record struct FactionRow(int Faction, string Name, string Origin, float Relation);

/// <summary>
/// What the window shows: the rows after every filter, sorted; <see cref="Total"/> the count after the scope alone; the sign counts of the rows.
/// </summary>
sealed record FactionViewResult(IReadOnlyList<FactionRow> Rows, int Total, int Hostile, int Friendly, int Neutral);

/// <summary>
/// The view's choices: hidden factions only or all, non-zero relations only, the search text and the sort.
/// </summary>
readonly record struct FactionQuery(bool HiddenOnly, bool NonZeroOnly, string Search, FactionSort Sort);

/// <summary>
/// Builds the list as the original does (decompile of its view refresh): every faction but the player's; the scope keeps the hidden ones (the
/// data's <c>not real</c>) or all, counted as the total; then non-zero (|relation| above 0.001) and the search; then the sort.
/// </summary>
static class FactionView
{
    /// <summary>
    /// Relations this close to 0 count as 0 for the non-zero filter and the value text.
    /// </summary>
    const float Epsilon = 0.001f;

    /// <summary>
    /// The origin of a record id without a file part.
    /// </summary>
    public const string UnknownOrigin = "Unknown origin";

    /// <summary>
    /// The rows for <paramref name="query"/> against the player's faction.
    /// </summary>
    public static FactionViewResult Build(PopulationData data, FactionQuery query)
    {
        var scoped = Scoped(data, query.HiddenOnly);
        string needle = query.Search.ToLowerInvariant();
        var rows = scoped
            .Where(r => !query.NonZeroOnly || MathF.Abs(r.Relation) > Epsilon)
            .Where(r => Matches(r, needle))
            .ToList();
        Sort(rows, query.Sort);

        int hostile = rows.Count(r => r.Relation < 0);
        int friendly = rows.Count(r => r.Relation > 0);
        return new FactionViewResult(rows, scoped.Count, hostile, friendly, rows.Count - hostile - friendly);
    }

    /// <summary>
    /// A relation as text: one decimal when it has a fraction, else the whole number.
    /// </summary>
    public static string ValueText(float relation)
    {
        bool fraction = MathF.Abs(relation - MathF.Truncate(relation)) > Epsilon;
        return fraction
            ? relation.ToString("F1", CultureInfo.InvariantCulture)
            : ((int)relation).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The relation's band word.
    /// </summary>
    public static string Band(float relation) => relation switch
    {
        <= -75f => "HATED",
        < 0f => "HOSTILE",
        0f => "NEUTRAL",
        < 75f => "FRIENDLY",
        _ => "ALLIED",
    };

    /// <summary>
    /// The text after the first '-' of a record id (its data file), or <see cref="UnknownOrigin"/>.
    /// </summary>
    public static string Origin(string id)
    {
        int dash = id.IndexOf('-');
        return dash >= 0 && dash < id.Length - 1 ? id[(dash + 1)..] : UnknownOrigin;
    }

    /// <summary>
    /// Every faction in scope but the player's, with its relation.
    /// </summary>
    static List<FactionRow> Scoped(PopulationData data, bool hiddenOnly)
    {
        var relations = data.Relations;
        int player = data.PlayerFaction;
        var rows = new List<FactionRow>();
        if (!relations.Contains(player))
        {
            return rows;
        }

        for (int i = 0; i < relations.Count; i++)
        {
            var faction = relations.Factions[i];
            if (i != player && (!hiddenOnly || faction.NotReal))
            {
                rows.Add(new FactionRow(i, data.ShownFactionName(i), Origin(faction.Id), relations.Get(player, i)));
            }
        }

        return rows;
    }

    /// <summary>
    /// Whether the lower-cased name, or else the lower-cased origin, contains <paramref name="needle"/> (empty: every row).
    /// </summary>
    static bool Matches(FactionRow row, string needle) =>
        needle.Length == 0
        || row.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
        || row.Origin.Contains(needle, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Sorts by relation (ties by name) or by name.
    /// </summary>
    static void Sort(List<FactionRow> rows, FactionSort sort)
    {
        Comparison<FactionRow> byName = (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        Comparison<FactionRow> comparison = sort switch
        {
            FactionSort.RelationAscending => (a, b) => a.Relation != b.Relation ? a.Relation.CompareTo(b.Relation) : byName(a, b),
            FactionSort.RelationDescending => (a, b) => a.Relation != b.Relation ? b.Relation.CompareTo(a.Relation) : byName(a, b),
            FactionSort.NameAscending => byName,
            _ => (a, b) => byName(b, a),
        };
        rows.Sort(comparison);
    }
}
