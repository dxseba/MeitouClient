using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Meitou.Kenshi200Lvl;

/// <summary>
/// The settings the curve reads, fixed when made (the filter runs on any thread): the fade level held below 101 as the original's hook holds it,
/// Max Level and the skills' own caps at least 101 as its reader holds them.
/// </summary>
sealed record LevelRules(bool Enabled, float MaxLevel, float Fade, bool PlayerOnly, IReadOnlyDictionary<StatsEnumerated, float> SkillCaps)
{
    /// <summary>
    /// The rules of <paramref name="s"/>.
    /// </summary>
    public static LevelRules From(LevelSettings s)
    {
        float fade = MathF.Min(Math.Clamp(s.FadeLevel, 0, CharacterStats.XpCap), MathF.BitDecrement(CharacterStats.XpCap));
        return new(s.Enabled, MathF.Max(s.MaxLevel, CharacterStats.XpCap), fade, s.PlayerCharactersOnly, SkillCapsOf(s));
    }

    /// <summary>
    /// The level a gain of <paramref name="skill"/> may not pass on the stretched curve: Max Level, or the skill's own cap when lower.
    /// </summary>
    public float TopOf(StatsEnumerated skill) =>
        SkillCaps.TryGetValue(StatsInfo.StorageOf(skill), out float cap) ? MathF.Min(MaxLevel, cap) : MaxLevel;

    /// <summary>
    /// The per-skill caps by stored stat (medic covers hive medic and vet, which read its storage), the original's table order.
    /// </summary>
    static Dictionary<StatsEnumerated, float> SkillCapsOf(LevelSettings s)
    {
        var caps = new Dictionary<StatsEnumerated, float>
        {
            [StatsEnumerated.Science] = s.Science,
            [StatsEnumerated.Engineering] = s.Engineer,
            [StatsEnumerated.SmithingWeapon] = s.WeaponSmith,
            [StatsEnumerated.SmithingArmour] = s.ArmourSmith,
            [StatsEnumerated.SmithingBow] = s.BowSmith,
            [StatsEnumerated.Robotics] = s.Robotics,
            [StatsEnumerated.Labouring] = s.Labouring,
            [StatsEnumerated.Farming] = s.Farming,
            [StatsEnumerated.Cooking] = s.Cooking,
            [StatsEnumerated.Medic] = s.Medic,
            [StatsEnumerated.Stealth] = s.Stealth,
            [StatsEnumerated.Thieving] = s.Thieving,
            [StatsEnumerated.Assassination] = s.Assassin,
            [StatsEnumerated.Lockpicking] = s.Lockpicking,
        };

        foreach (var skill in caps.Keys.ToList()) caps[skill] = MathF.Max(caps[skill], CharacterStats.XpCap);
        return caps;
    }
}

/// <summary>
/// The original's replacement of the core XP curve, as an experience filter. Below the fade level a gain is the game's. From it, for a character
/// it applies to, the curve's factor is the game's factor at the fade level times ((top - level) / (top - fade))^2, reaching 0 at the top (Max
/// Level or the skill's cap). Meitou's curve is ((cap - level) / cap)^2, so the filter answers the cap <c>top</c> and the amount times
/// g x (top / (top - fade))^2 (g the game's factor at the fade level), which gives the same rise. Gains added straight (first aid, mass combat),
/// which the original's hook never sees, are left alone. A pure read of the gain, the rules and the character's side.
/// </summary>
sealed class LevelCurve(LevelRules rules) : IExperienceFilter
{
    /// <summary>
    /// The largest amount, and factor, the core curve takes (<see cref="CharacterStats.CoreGain"/>).
    /// </summary>
    const float MaxCoreGain = 20;

    /// <summary>
    /// The rules in force.
    /// </summary>
    LevelRules _rules = rules;

    /// <summary>
    /// The rules in force; replaced whole on the interface's thread when a setting changes.
    /// </summary>
    public LevelRules Rules
    {
        get => Volatile.Read(ref _rules);
        set => Volatile.Write(ref _rules, value);
    }

    public float Gain(World world, in ExperienceGain gain) => Adjust(world, gain).Amount;

    public ExperienceGain Adjust(World world, in ExperienceGain gain)
    {
        var r = Rules;
        if (!r.Enabled || gain.Source == ExperienceSource.FirstAid || !float.IsFinite(gain.Cap)) return gain;

        var answer = Curve(world, gain, r);
        return answer.Amount > 0 ? AtLeastOneStep(answer) : answer;
    }

    /// <summary>
    /// The hook's choice of curve for <paramref name="gain"/>.
    /// </summary>
    static ExperienceGain Curve(World world, in ExperienceGain gain, LevelRules r)
    {
        // No gain at all at Max Level, whoever it is (the hook's first test).
        if (gain.Level >= r.MaxLevel) return gain with { Amount = 0 };
        if (gain.Level < r.Fade) return gain;
        if (r.PlayerOnly && !IsPlayer(world, gain.Character)) return gain.Level >= gain.Cap ? gain with { Amount = 0 } : gain;

        return Stretched(gain, r.Fade, r.TopOf(gain.Skill));
    }

    /// <summary>
    /// A gain at or past the fade level on the curve stretched to <paramref name="top"/>; none at the top.
    /// </summary>
    static ExperienceGain Stretched(in ExperienceGain gain, float fade, float top)
    {
        if (gain.Level >= top) return gain with { Amount = 0 };

        float atFade = Square((gain.Cap - fade) / gain.Cap);
        float scale = atFade * Square(top / (top - fade));
        return gain with { Amount = gain.Amount * scale, Cap = top };
    }

    /// <summary>
    /// The hook's last step: a gain the curve makes that is too small to change the stored float moves the stat one float step up instead. The
    /// port raises the amount to what Meitou's curve (<see cref="CharacterStats.CoreGain"/>) needs for one step, when that is within the curve's
    /// limit of 20; past it the gain stays as it is (very near the top).
    /// </summary>
    static ExperienceGain AtLeastOneStep(in ExperienceGain gain)
    {
        float level = gain.Level;
        float f = Square((gain.Cap - level) / gain.Cap);
        if (!(f > 0 && f <= MaxCoreGain) || level + gain.Amount * f != level) return gain;

        float step = MathF.BitIncrement(level) - level;
        float needed = step / f;
        if (level + needed * f == level) needed = MathF.BitIncrement(needed);

        return needed <= MaxCoreGain ? gain with { Amount = needed } : gain;
    }

    /// <summary>
    /// Whether the character is the player's (the hook's <c>isPlayerCharacter</c>).
    /// </summary>
    static bool IsPlayer(World world, CharacterId id) => world.Characters.Cold(id.Slot) is { IsPlayer: true };

    /// <summary>
    /// <paramref name="x"/> squared.
    /// </summary>
    static float Square(float x) => x * x;
}
