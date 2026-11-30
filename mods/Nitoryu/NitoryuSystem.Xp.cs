using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>The original's Dual Wielding experience events (its <c>hitByMeleeAttack</c> hook), each with its base.</summary>
enum XpDeed
{
    /// <summary>The fighter's blow landed (base 1).</summary>
    Hit,
    /// <summary>The fighter's blow was blocked (0.4).</summary>
    WasBlocked,
    /// <summary>The fighter's blow missed or was dodged (0.1).</summary>
    Missed,
    /// <summary>The fighter blocked a blow (0.1).</summary>
    BlockedIt,
    /// <summary>A blow landed on the fighter (2).</summary>
    HitTaken,
}

/// <summary>
/// Dual Wielding experience, as the original gives it (README "Facts"): per melee outcome of a fighter in the dual stance or fighting
/// left-handed, XP = deed x Global damage multiplier x <c>exp gain multiplier</c> x 0.1 x the event's base x the skill-difference factor
/// (Dual Wielding against the other's melee defence when attacking, melee attack when defending) x the race's factor (of the weapon skill;
/// for a hit taken <c>xp hit taken</c> x the race's melee defence factor) x <c>xp share</c> x 0.5 x both weapons' <c>nitoryu dual wielding
/// xp</c> x the pull (when <c>xp pull</c> is on: 1 + (lower weapon skill - Dual Wielding) / 50, 0.25 to 2). The deed: a second-blade parry
/// <c>xp parry</c>; a landed twin, finisher or opener <c>xp twin</c>; a riposte's impacts <c>xp riposte</c> (the larger of the two wins, ties
/// riposte); two different attackers within <c>xp outnumbered ms</c> <c>xp outnumbered</c> on top. The gain is the game's core curve to 101.
/// </summary>
sealed partial class NitoryuSystem
{
    static readonly float[] DeedBase = [1, 0.4f, 0.1f, 0.1f, 2];

    GameConstants? _gameConstants;
    float _damageMultiplier = 1;

    GameConstants GameConstants => _gameConstants ??= GameConstants.FromDatabase(session.Data);

    XpService? _xp;

    void AttachXp(World world)
    {
        var options = world.Systems.OfType<BodySystem>().FirstOrDefault()?.Options ?? BodyOptions.Default;
        _damageMultiplier = options.GlobalDamageMultiplier;
        _xp = new XpService(GameConstants, options);
    }

    /// <summary>A sanitised multiplier: a value at or below 0, or out of range, is 0 (that factor's XP off).</summary>
    static float Sane(float v) => v > 0 && v < 1e6f ? v : 0;

    /// <summary>A race factor: outside 0 to 10 it counts 1.</summary>
    static float RaceFactor(float v) => v is >= 0 and <= 10 ? v : 1;

    /// <summary>The XP of <paramref name="deed"/> for <paramref name="owner"/> against <paramref name="other"/>, added to its pending gain.</summary>
    void Experience(World world, CharacterId owner, CharacterId other, XpDeed deed, int sequence, long tick, bool secondBladeParry = false)
    {
        if (owner == other || !_state.IsActive(owner.Slot, owner)) return;

        var table = world.Characters;
        if (table.Cold(owner.Slot) is not { Stats: not null, Race: not null, Fighter.Weapon: { } main } me) return;
        if (table.Cold(other.Slot) is not { Stats: not null } them) return;

        ref var s = ref _state[owner.Slot];
        float amount = DeedFactor(ref s, deed, sequence, tick, secondBladeParry) * _damageMultiplier * GameConstants.ExpGainMultiplier * 0.1f
            * DeedBase[(int)deed] * Ratio(me, them, deed) * Race(me, main, deed) * Sane(session.Config.XpShare) * 0.5f
            * WeaponFactor(ref s, main) * Pull(ref s, me, main);
        if (amount > 0 && float.IsFinite(amount)) s.PendingXp += amount;
    }

    float Ratio(CharacterCold me, CharacterCold them, XpDeed deed)
    {
        float level = session.Skill.Level(me.Stats!);
        float opponent = CombatAccess.Eff(them, deed <= XpDeed.Missed ? StatsEnumerated.MeleeDefence : StatsEnumerated.MeleeAttack);
        float diff = opponent - MathF.Max(level, 0);
        float k = diff >= 0 ? GameConstants.SkillDiffXp2XBonus : GameConstants.SkillDiffXp0XPenalty;
        float ratio = k > 0 ? 1 + diff * 0.01f * (100 / k) : 1;
        return ratio is > -1e6f and < 1e6f ? ratio : 0;
    }

    float Race(CharacterCold me, WeaponInstance main, XpDeed deed) => deed == XpDeed.HitTaken
        ? Sane(session.Config.XpHitTaken) * RaceFactor(me.Race!.StatMultiplier(StatsEnumerated.MeleeDefence))
        : RaceFactor(me.Race!.StatMultiplier(main.Skill));

    /// <summary>The product of the pair's <c>nitoryu dual wielding xp</c> (left-handed: the held weapon's); unset or negative counts 1.</summary>
    float WeaponFactor(ref DualFighter s, WeaponInstance main)
    {
        float f = session.Pairs.XpFactor(main.Data);
        if (s.Dual && s.Off is { } off) f *= session.Pairs.XpFactor(off.Data);
        return f;
    }

    float Pull(ref DualFighter s, CharacterCold me, WeaponInstance main)
    {
        if (!session.Config.XpPull) return 1;

        float lower = s.Dual && s.Off is { } off ? MathF.Min(me.Stats![main.Skill], me.Stats[off.Skill]) : me.Stats![main.Skill];
        return Math.Clamp(1 + (lower - session.Skill.Level(me.Stats)) / 50, 0.25f, 2);
    }

    float DeedFactor(ref DualFighter s, XpDeed deed, int sequence, long tick, bool secondBladeParry)
    {
        var config = session.Config;
        float d = 1;
        if (deed == XpDeed.BlockedIt && secondBladeParry) d = Sane(config.XpParry);
        if (deed is XpDeed.Hit or XpDeed.WasBlocked && s.Dual) d = AttackDeed(ref s, deed, sequence);
        if (Outnumbered(ref s, tick)) d *= Sane(config.XpOutnumbered);
        return d;
    }

    float AttackDeed(ref DualFighter s, XpDeed deed, int sequence)
    {
        var config = session.Config;
        var move = s.PickSeq == sequence ? Moves.Of(s.PickTech) : null;
        float twin = deed == XpDeed.Hit && move is { Kind: MoveKind.Twin or MoveKind.Finisher or MoveKind.Opener } ? Sane(config.XpTwin) : 1;
        float riposte = Sane(config.XpRiposte);
        bool isRiposte = s.RiposteSeq == sequence;
        return isRiposte && riposte != 1 && riposte >= twin ? riposte : twin;
    }

    /// <summary>Two different attackers both reached the fighter within <c>xp outnumbered ms</c>.</summary>
    bool Outnumbered(ref DualFighter s, long tick)
    {
        if (s.Attacker0 == CharacterId.None || s.Attacker1 == CharacterId.None || s.Attacker0 == s.Attacker1) return false;

        float window = session.Config.XpOutnumberedMs;
        float a = (tick - s.Attacker0Tick) * TickSeconds * 1000, b = (tick - s.Attacker1Tick) * TickSeconds * 1000;
        return a >= 0 && a <= window && b >= 0 && b <= window;
    }
}
