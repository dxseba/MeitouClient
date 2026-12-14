using Meitou.Data.Gameplay.Bodies;

namespace Meitou.MultiXpMining;

/// <summary>
/// One trained skill's numbers at a source: extra raw ticks per Labouring tick and the base level the extra training stops at.
/// </summary>
readonly record struct SkillRule(float Multiplier, float Cap);

/// <summary>
/// A source's rule as a SourceData section or <c>[Defaults]</c> gives it: on or off, its shown name, and the numbers of the trained skills in
/// <see cref="TrainedSkills"/> order.
/// </summary>
sealed record SourceRule(bool Enabled, string DisplayName, IReadOnlyList<SkillRule> Skills);

/// <summary>
/// The skills the extra experience trains, their INI key prefixes (the original's order) and the ranges its INI reader clamps to.
/// </summary>
static class TrainedSkills
{
    /// <summary>
    /// The largest multiplier the reader keeps (<b>Verified</b>: the float in the plugin's data, 10).
    /// </summary>
    public const float MaxMultiplier = 10;

    /// <summary>
    /// The largest cap the reader keeps (<b>Verified</b>: the float in the plugin's data, 1000).
    /// </summary>
    public const float MaxCap = 1000;

    /// <summary>
    /// The trained stats.
    /// </summary>
    public static readonly StatsEnumerated[] Stats = [StatsEnumerated.Strength, StatsEnumerated.Toughness, StatsEnumerated.Dexterity];

    /// <summary>
    /// Their key prefixes (<c>StrengthMultiplier</c>, <c>StrengthCap</c>, ...).
    /// </summary>
    public static readonly string[] Keys = ["Strength", "Toughness", "Dexterity"];
}
