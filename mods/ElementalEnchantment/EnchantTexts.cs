using System.Globalization;
using System.Text;

namespace Meitou.ElementalEnchantment;

/// <summary>
/// The window's texts as the original composes them (README "Window"), in the plugin's words (<see cref="Translations"/>): the next unlocks,
/// the level, the summary, the bar, the two effect lines of the slot viewed and the resonance's bonus lines.
/// </summary>
static class EnchantTexts
{
    /// <summary>The element's name ("None" for none).</summary>
    public static string Name(Element e) => T(e.ToString());

    /// <summary>ELEMENTAL MASTER at level 100; else up to three next unlocks, "TRAIL LV20  >  HIT GLOW LV40  >  DUAL LV50".</summary>
    public static string Rank(int level)
    {
        if (level >= Elements.MaxLevel) return T("ELEMENTAL MASTER");

        var items = new List<string>(3);
        while (items.Count < 3 && level < Elements.MaxLevel)
        {
            var (tier, at, weight) = Unlock(level);
            string share = weight > 0 ? $" {weight}%" : "";
            items.Add($"{T(tier)}{share} {T("LV")}{at}");
            level = at;
        }

        return string.Join("  >  ", items);
    }

    /// <summary>The unlock after <paramref name="level"/>: its tier word, its level and the secondary share it brings (0 for none).</summary>
    static (string Tier, int At, int Weight) Unlock(int level) => level switch
    {
        < Elements.TrailLevel => ("TRAIL", Elements.TrailLevel, 0),
        < Elements.ImpactLevel => ("HIT GLOW", Elements.ImpactLevel, 0),
        < Elements.SecondaryLevel => ("DUAL", Elements.SecondaryLevel, 0),
        _ => ("SUB", level / 10 * 10 + 10, Share(level / 10 * 10 + 10)),
    };

    /// <summary>The secondary's share at a level, percent (0 below 50).</summary>
    public static int Share(int level) => (int)MathF.Round(Elements.SecondaryShare(level) * 100);

    /// <summary>"ELEMENTAL   100".</summary>
    public static string Level(int level) => $"{T("ELEMENTAL")}   {level}";

    /// <summary>The SUB tab: "SUB" below level 50, else with its share, "SUB 75%".</summary>
    public static string SubTab(int level) => level < Elements.SecondaryLevel ? T("SUB") : $"{T("SUB")} {Share(level)}%";

    /// <summary>"MAIN  Fire     SUB  Wind" (Locked below level 50).</summary>
    public static string Summary(Element main, Element second, int level) =>
        $"{T("MAIN")}  {Name(main)}     {T("SUB")}  {(level < Elements.SecondaryLevel ? T("Locked") : Name(second))}";

    /// <summary>The bar's percent: 0 without a main element, 100 at level 100, else the way through the level.</summary>
    public static int Bar(Element main, int level, int xp)
    {
        if (main == Element.None) return 0;
        if (level >= Elements.MaxLevel) return 100;

        int from = Elements.XpFor(level), to = Elements.XpFor(level + 1);
        return Math.Clamp((xp - from) * 100 / Math.Max(1, to - from), 0, 100);
    }

    public static string BarLabel(int level) => T(level >= Elements.MaxLevel ? "MAX LEVEL" : "Next Level");

    /// <summary>
    /// The two effect lines of the slot viewed: the main (its secondary counts at its share) or the secondary alone, at the effect
    /// strength (tenths, at most 5x).
    /// </summary>
    public static (string First, string Second) Effect(Element viewed, Element main, Element second, int level, bool subView, float strength)
    {
        if (viewed == Element.None) return (T("No active element"), T("Select an element above."));

        int tenths = Math.Clamp((int)MathF.Round(strength * 10), 0, 50);
        int weight = subView ? Share(level) : 100;
        float s = tenths * weight / 1000f;
        var a = subView ? new Strengths(Element.None, viewed, 1) : new Strengths(main, second, Share(level) / 100f);
        return Lines(viewed, a, level, s, Math.Min(s, Elements.MaxStrength));
    }

    static (string, string) Lines(Element viewed, Strengths a, int level, float s, float m)
    {
        float k1 = Elements.Percent(level), k2 = Elements.Minor(level), k3 = Elements.LightningSpeed(level), k4 = Elements.IceBleed(level);
        bool none = s <= 0 || a[Element.Fire] + a[Element.Lightning] + a[Element.Water] + a[Element.Ice] <= 0;
        float cut = none ? 0 : (a[Element.Ice] * k2 + a[Element.Water] * k1) * m;
        return viewed switch
        {
            Element.Fire => (P("Blunt damage", none ? 0 : a[Element.Fire] * k1 * m), T("Percent of base damage.")),
            Element.Lightning => (P("Armour penetration", a[Element.Lightning] * k1 * m),
                P("Attack / bolt speed", (a[Element.Wind] * k2 + a[Element.Lightning] * k3) * m)),
            Element.Wind => (P("Attack / block speed", a[Element.Wind] * k2 * m), T("Also improves bolt and reload speed.")),
            Element.Water => (P("Cutting damage", cut), T("Percent of base damage.")),
            _ => (B("Bleed multiplier", none ? 0 : a[Element.Ice] * k4 * m), P("Cutting damage", cut)),
        };
    }

    /// <summary>The resonance's bonus lines, one per element in it (Fire, Lightning, Wind, Water, Ice), at <paramref name="r"/> (at most 5).</summary>
    public static IEnumerable<string> Bonuses(Element main, Element second, Element ward, float r)
    {
        if (r <= 0) yield break;

        float capped = Math.Min(r, Elements.MaxStrength);
        foreach (var e in Elements.All.Where(e => e == main || e == second || e == ward))
        {
            yield return e switch
            {
                Element.Fire => Tenth("Blunt damage", capped * 20),
                Element.Lightning => Tenth("Armour penetration", capped * 20),
                Element.Wind => Tenth("Attack / block speed", capped * 20),
                Element.Water => Tenth("Cutting damage", capped * 20),
                _ => Hundredth("Bleed multiplier", (int)(capped * 5 + 0.5f)),
            };
        }
    }

    /// <summary>"Label +12.5%": the value in thousandths, rounded.</summary>
    static string P(string label, float value) => Tenth(label, value * 1000 + 0.0001f);

    /// <summary>"Label +0.45": the value in hundredths, rounded.</summary>
    static string B(string label, float value) => Hundredth(label, (int)(value * 100 + 0.5001f));

    static string Tenth(string label, float tenths)
    {
        int n = (int)(tenths + 0.5f);
        return $"{T(label)} +{n / 10}.{n % 10}%";
    }

    static string Hundredth(string label, int n) => $"{T(label)} +{n / 100}.{(n % 100).ToString("00", CultureInfo.InvariantCulture)}";

    static string T(string english) => Translations.T(english);

    /// <summary>Each element's strength in the slot viewed: the main 1, the secondary its share (or 1 viewed alone), the rest 0.</summary>
    readonly struct Strengths(Element main, Element second, float secondShare)
    {
        public float this[Element e] => e == Element.None ? 0 : e == main ? 1 : e == second ? secondShare : 0;
    }
}
