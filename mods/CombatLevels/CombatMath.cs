using System.Globalization;
using System.Numerics;

namespace Meitou.CombatLevels;

/// <summary>
/// The thirteen stats the level is made of.
/// </summary>
readonly record struct LevelStats(float Strength, float Dexterity, float Toughness, float Dodge, float Attack, float Defence, float MartialArts,
    float Katanas, float Sabres, float Hackers, float Blunt, float Heavy, float Polearms);

/// <summary>
/// The combat level and its colours (<b>Verified</b>, the original's <c>source/cl_math.h</c>): an Old School RuneScape style level from the melee
/// stats, fractions kept. Each stat counts as 0 when negative or not a number and at most 100000. Guard is the higher of melee defence and dodge,
/// off-guard the lower; the base is a quarter of (guard + toughness + half the off-guard); armed is 0.325 of (melee attack + half of (the best of
/// the six weapon skills + the higher of strength and dexterity)); unarmed 0.325 of (martial arts + half of (strength + dexterity)); the level is
/// the base plus the higher of armed and unarmed.
/// </summary>
static class CombatMath
{
    /// <summary>
    /// The level of 100 in every stat: the most a player character's level is shown at with "Max Combat Lvl. 127" on.
    /// </summary>
    public const float ShownCap = 127.5f;

    /// <summary>
    /// The most a stat counts for.
    /// </summary>
    const float Ceiling = 100000;

    /// <summary>
    /// The combat level of <paramref name="s"/>.
    /// </summary>
    public static float Level(in LevelStats s)
    {
        float dodge = Clean(s.Dodge), defence = Clean(s.Defence), strength = Clean(s.Strength), dexterity = Clean(s.Dexterity);
        float weapon = Max(Clean(s.Katanas), Clean(s.Sabres), Clean(s.Hackers), Clean(s.Blunt), Clean(s.Heavy), Clean(s.Polearms));
        float guard = MathF.Max(defence, dodge), offGuard = MathF.Min(defence, dodge);
        float baseLevel = 0.25f * (guard + Clean(s.Toughness) + offGuard / 2);
        float armed = 0.325f * (Clean(s.Attack) + (weapon + MathF.Max(strength, dexterity)) / 2);
        float unarmed = 0.325f * (Clean(s.MartialArts) + (strength + dexterity) / 2);
        return baseLevel + MathF.Max(armed, unarmed);
    }

    /// <summary>
    /// A stat now, with gear and injuries both (<c>cl_math.h</c>): the geared figure times the injured share of the trained one (at most 1); a
    /// geared figure that is missing, not a number, below 0 or above twice the trained one plus 100 gives the injured figure; with nothing trained,
    /// the geared figure.
    /// </summary>
    public static float GearAndInjury(float trained, float injured, float? geared)
    {
        trained = Clean(trained);
        injured = Clean(injured);
        if (geared is not { } g || float.IsNaN(g) || g < 0 || g > trained * 2 + 100) return injured;

        return trained > 0 ? g * MathF.Min(injured / trained, 1) : g;
    }

    /// <summary>
    /// The level in hundredths, rounded half up: what is shown.
    /// </summary>
    public static long Hundredths(float level) => (long)(Clean(level) * 100 + 0.5f);

    /// <summary>
    /// "124.37".
    /// </summary>
    public static string TwoDecimals(float level)
    {
        long hundredths = Hundredths(level);
        return (hundredths / 100).ToString(CultureInfo.InvariantCulture) + "." + (hundredths % 100).ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// How many colour steps <paramref name="level"/> is from <paramref name="mine"/>: the whole levels between them rounded half up, at most
    /// <paramref name="range"/>, negative below; 0 without a level of mine.
    /// </summary>
    public static int Step(float level, float mine, int range)
    {
        if (!(mine > 0)) return 0;

        float gap = level - mine;
        int steps = Math.Min((int)(MathF.Abs(gap) + 0.5f), range);
        return gap < 0 ? -steps : steps;
    }

    /// <summary>
    /// The colour of a step: yellow at 0; below, red falls from 192/255 one step down to 0 at the full range (green); above, green falls from
    /// 176/255 one step up to 0 at the full range (red).
    /// </summary>
    public static Vector4 Colour(int step, int range)
    {
        float span = range > 1 ? range - 1 : 1;
        step = Math.Clamp(step, -range, range);
        if (step < 0) return new Vector4(192f / 255 * (range + step) / span, 1, 0, 1);
        if (step > 0) return new Vector4(1, 176f / 255 * (range - step) / span, 0, 1);

        return new Vector4(1, 1, 0, 1);
    }

    /// <summary>
    /// A stat as counted: 0 when negative or not a number, at most the ceiling.
    /// </summary>
    static float Clean(float value) => value > 0 ? MathF.Min(value, Ceiling) : 0;

    /// <summary>
    /// The largest of <paramref name="values"/> (0 for none).
    /// </summary>
    static float Max(params ReadOnlySpan<float> values)
    {
        float most = 0;
        foreach (float v in values)
        {
            most = MathF.Max(most, v);
        }

        return most;
    }
}
