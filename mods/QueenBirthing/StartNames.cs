using Meitou.Localisation;

namespace Meitou.QueenBirthing;

/// <summary>
/// Tells apart the two game starts called Exiled Queen: <c>QueenBirth.mod</c>'s (<c>11-test.mod</c>, Da Queen, the start this port is made for)
/// and the separate <i>Exiled Queen</i> mod's (<c>31-Exiled Queen.mod</c>, its Exile Hive Queen and fogmen recruiting). The new-game list
/// shows only a start's name, so each gets a word after it. Display only: neither mod's data changes.
/// </summary>
static class StartNames
{
    const string BirthStart = "11-test.mod", OtherStart = "31-Exiled Queen.mod";

    /// <summary>The shown-text source: a start's name with its mark; null for any other text.</summary>
    public static string? Text(ShownTextContext c)
    {
        if (c.Kind != ShownTextKind.Record || c.Field != "name" || c.Text.Length == 0) return null;

        return c.Key switch
        {
            // A generic id other mods made in a file called test.mod may use too: only the queen start's.
            BirthStart when c.Text.Contains("Queen", StringComparison.Ordinal) => $"{c.Text} (Birthing)",
            OtherStart => $"{c.Text} (Fogmen)",
            _ => null,
        };
    }
}
