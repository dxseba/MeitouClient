using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>
/// The combat hooks of the registration surface: the blow's weapon (hit filter), the second blade's parry (defence filter), the dual speed factor
/// (speed filter), the Dual Wielding experience (experience filter), and the block, flow and riposte bookkeeping (defence and hit observers).
/// Each writes only the state of the character whose step it runs in.
/// </summary>
sealed partial class NitoryuSystem : ICombatDefenceFilter, ICombatSpeedFilter, IExperienceFilter, ICombatDefenceObserver,
    ICombatHitObserver
{
    CombatConstants? _constants;

    CombatConstants Constants => _constants ??= CombatConstants.FromDatabase(session.Data);

    float Ms(World world, long ticks) => ticks * world.TickSeconds * 1000;

    #region Blows

    /// <summary>
    /// A dual fighter's blow: the impacts of the pair's moves with <c>limb</c> 0 (the left arm) take the second weapon's own packet (its damage,
    /// bleeding, armour penetration, race multipliers) times the off-hand damage curve by Path and the WEAPON's <c>nitoryu off hand damage</c>;
    /// every blow's cut counts Dexterity +12 % (+12 % more in flow). Asked through <see cref="NitoryuBlows"/>, ahead of the other mods' filters.
    /// </summary>
    public void HitLanding(World world, ref PendingHit hit)
    {
        if (hit.Source != CombatHitSource.Melee) return;
        if (_state.IsLeftHanded(hit.Attacker.Slot, hit.Attacker))
        {
            float k = _state[hit.Attacker.Slot].LeftDamage;
            hit.Packet = hit.Packet with { Cut = hit.Packet.Cut * k, Blunt = hit.Packet.Blunt * k, Pierce = hit.Packet.Pierce * k };
            return;
        }

        if (!_state.IsDual(hit.Attacker.Slot, hit.Attacker)) return;

        var table = world.Characters;
        if (table.Cold(hit.Attacker.Slot) is not { Fighter.Weapon: { } main } ac || table.Cold(hit.Victim.Slot) is not { Race: not null } dc) return;

        ref var s = ref _state[hit.Attacker.Slot];
        var move = s.PickSeq == hit.Sequence ? Moves.Of(s.PickTech) : null;
        bool off = move is not null && s.Off is not null && move.Tech.LimbOf(hit.Blow) == 0;
        float dex = DexterityBonus(world, ref s);
        if (off)
        {
            var packet = Packet(ac, dc, s.Off!, s.Off!.Skill, 1 + dex);
            float k = move!.Tech.PowerOf(hit.Blow) * 0.01f * session.Config.OffHandDamage.At(s.Path) * session.Pairs.OffHandFactor(s.Off.Data);
            hit.Packet = packet with { Cut = packet.Cut * k, Blunt = packet.Blunt * k, Pierce = packet.Pierce * k, Stun = packet.Stun * k };
            s.OffBlowXp = s.Off.Skill != main.Skill;
            (s.OffBlowSeq, s.OffBlowBlow) = (hit.Sequence, hit.Blow);
            return;
        }

        float plain = Packet(ac, dc, main, main.Skill, 1).Cut;
        if (plain > 0) hit.Packet = hit.Packet with { Cut = hit.Packet.Cut * Packet(ac, dc, main, main.Skill, 1 + dex).Cut / plain };
    }

    float DexterityBonus(World world, ref DualFighter s) =>
        session.Config.DexterityBonus + (InFlow(world, ref s) ? session.Config.FlowDexterityBonus : 0);

    bool InFlow(World world, ref DualFighter s) => session.Settings.Flow && session.Config.Flow && world.Tick < s.FlowUntil;

    /// <summary>The game's melee packet of <paramref name="weapon"/> against the victim, Dexterity times <paramref name="dexterity"/>.</summary>
    DamagePacket Packet(CharacterCold ac, CharacterCold dc, WeaponInstance weapon, StatsEnumerated skill, float dexterity)
    {
        var fighter = ac.Fighter!;
        var race = dc.Race!;
        var kind = race.IsRobot ? TargetKind.Robot : dc.Fighter is { IsAnimal: true } ? TargetKind.Animal : TargetKind.Human;
        float dex = CombatAccess.Eff(ac, StatsEnumerated.Dexterity) * fighter.DexterityMult * dexterity;
        return DamageFormulas.Packet(CombatAccess.Eff(ac, skill), dex, CombatAccess.Eff(ac, StatsEnumerated.Strength), weapon, kind,
            race.StringId, fighter.DamageOutput, Constants);
    }

    public void HitResolved(World world, in CombatHit hit)
    {
        Released(hit);
        if (hit.Source == CombatHitSource.Melee)
        {
            ForeignBlow(world, hit.Attacker, hit.Sequence, hit.Tick);
            Experience(world, hit.Attacker, hit.Victim, XpDeed.Hit, hit.Sequence, hit.Tick);
            if (_state.IsActive(hit.Victim.Slot, hit.Victim)) Attacked(ref _state[hit.Victim.Slot], hit.Attacker, hit.Tick);
            if (_state.IsDual(hit.Victim.Slot, hit.Victim)) _pose.HitTaken(world, hit.Victim);
            Experience(world, hit.Victim, hit.Attacker, XpDeed.HitTaken, hit.Sequence, hit.Tick);
        }

        if (_state.IsDual(hit.Attacker.Slot, hit.Attacker))
        {
            ref var attacker = ref _state[hit.Attacker.Slot];
            attacker.OffBlowXp = false;
            if (hit.Source == CombatHitSource.Melee) TwinLanded(world, hit);
            if (hit.Source == CombatHitSource.Melee && attacker.OffBlowSeq == hit.Sequence && attacker.OffBlowBlow == hit.Blow)
            {
                var (who, whom) = (hit.Attacker, hit.Victim);
                Addons.Raise(l => l.SecondBladeHit(world, who, whom));
            }
        }

        if (hit.Source != CombatHitSource.Melee || !_state.IsDual(hit.Victim.Slot, hit.Victim)) return;

        Incoming(world, ref _state[hit.Victim.Slot]);
    }

    #endregion

    #region Defence

    /// <summary>
    /// The second blade's parry (rank 2+): a blow the game's pick does not meet may be parried by the second blade, at the off-hand guard chance by
    /// Path (x1.3 for a long + short pair), from the front and flanks (110 degrees each side; from rank 3 also from behind at half), at most once a
    /// game second; a blow of the enemy the fighter faces counts at half from rank 3 and not before, a later blow of a combo at half.
    /// </summary>
    public int Defence(World world, in DefenceChoiceAsk ask)
    {
        if (!_state.IsDual(ask.Defender.Slot, ask.Defender)) return ask.Technique;

        _pose.Asked(world, ask);
        if (ask.Technique >= 0 || ask.Stumbling || !session.Settings.Guard || !session.Config.Guard || _combat is null) return ask.Technique;

        ref var s = ref _state[ask.Defender.Slot];
        var config = session.Config;
        if (s.Tier < config.GuardMinTier || Ms(world, ask.Tick - s.LastParry) < config.GuardCooldownMs) return ask.Technique;

        float chance = GuardChance(world, ask, ref s);
        ulong hash = Rng.Hash(world.Seed, Rng.Key(ask.Defender), session.Purpose, (ulong)ask.Sequence << 16 | (uint)ask.Blow);
        if (chance <= 0 || Rng.Float(hash) >= chance) return ask.Technique;

        int pick = Block(world, ask, Rng.Float(Rng.Mix(hash)));
        if (pick >= 0) s.LastParry = ask.Tick;
        return pick >= 0 ? pick : ask.Technique;
    }

    float GuardChance(World world, in DefenceChoiceAsk ask, ref DualFighter s)
    {
        var config = session.Config;
        float chance = config.OffHandGuard.At(s.Path);
        if (config.PairBonuses && s.Traits.LongShort) chance *= config.PairLongShortParry;

        var prev = world.Characters.Previous;
        var me = prev[ask.Defender.Slot];
        var them = prev[ask.Attacker.Slot];
        var to = new Vector2(them.Position.X - me.Position.X, them.Position.Z - me.Position.Z);
        var facing = new Vector2(MathF.Sin(me.Yaw), MathF.Cos(me.Yaw));
        float angle = to.LengthSquared() > 1e-6f ? MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(to), facing), -1, 1)) * 180 / MathF.PI : 0;
        if (angle > config.GuardArcDegrees)
        {
            if (s.Tier < config.BackGuardMinTier) return 0;
            chance *= config.BackGuardShare;
        }

        if (_combat!.StateOf(ask.Defender).TargetSlot == ask.Attacker.Slot)
        {
            if (s.Tier < config.GuardMainMinTier) return 0;
            chance *= config.GuardShareMain;
        }
        else if (ask.Blow > 1)
        {
            chance *= config.GuardShareCombo;
        }

        return chance;
    }

    /// <summary>A block of the defender's weapon class meeting the blow's direction (any of the class's blocks when none does), drawn by chance.</summary>
    int Block(World world, in DefenceChoiceAsk ask, float roll)
    {
        if (world.Characters.Cold(ask.Defender.Slot) is not { Fighter: { CanBlock: true } fighter, Stats: { } stats }) return -1;

        var techniques = _combat!.Techniques;
        var kind = WeaponCategories.TechniqueKind(fighter.TechniqueCategory);
        float skill = stats[fighter.WeaponSkill];
        int direction = ask.Direction;
        int pick = Draw(techniques, t => Blocks(t, kind, skill) && t.DirectionOf(1) == direction, roll);
        return pick >= 0 ? pick : Draw(techniques, t => Blocks(t, kind, skill), roll);
    }

    static bool Blocks(CombatTechnique t, WeaponKinds kind, float skill) =>
        t is { IsBlock: true, IsDodge: false, IsProne: false, Disabled: false } && (t.Kinds & kind) != 0 && skill >= t.MinSkill && skill <= t.MaxSkill;

    static int Draw(IReadOnlyList<CombatTechnique> all, Func<CombatTechnique, bool> fits, float roll)
    {
        float total = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (fits(all[i])) total += MathF.Max(all[i].Chance, 0);
        }

        if (total <= 0) return -1;

        float target = roll * total;
        int last = -1;
        for (int i = 0; i < all.Count; i++)
        {
            if (!fits(all[i]) || all[i].Chance <= 0) continue;

            last = i;
            target -= all[i].Chance;
            if (target < 0) return i;
        }

        return last;
    }

    public void Defended(World world, in CombatDefence defence)
    {
        Pressed(world, defence);
        ForeignBlow(world, defence.Attacker, defence.Sequence, defence.Tick);
        DefenceExperience(world, defence);
        if (!_state.IsDual(defence.Defender.Slot, defence.Defender)) return;

        ref var s = ref _state[defence.Defender.Slot];
        if (defence.Kind == CombatDefenceKind.Blocked && SecondBladeParry(world, ref s, defence.Tick) && s.LastParry != s.ParryReported)
        {
            s.ParryReported = s.LastParry;
            var (who, whom) = (defence.Defender, defence.Attacker);
            Addons.Raise(l => l.Parried(world, who, whom));
        }
        if (defence.Kind == CombatDefenceKind.Blocked && !SecondBladeParry(world, ref s, defence.Tick))
        {
            // A main-blade block arms the riposte (rank 3+), taken by the next off-hand turn within the counter window.
            s.LastBlock = defence.Tick;
            if (session.Config.Counter && s.Tier >= session.Config.CounterMinTier) s.CounterAt = defence.Tick;
        }
        Incoming(world, ref s);
    }

    /// <summary>
    /// The XP of a blow the defender met: blocked, the attacker's <see cref="XpDeed.WasBlocked"/> and the defender's <see cref="XpDeed.BlockedIt"/>
    /// (a second-blade parry's deed); dodged, the attacker's <see cref="XpDeed.Missed"/> and nothing for the defender (the original's outcomes).
    /// </summary>
    void DefenceExperience(World world, in CombatDefence defence)
    {
        bool active = _state.IsActive(defence.Defender.Slot, defence.Defender);
        if (active) Attacked(ref _state[defence.Defender.Slot], defence.Attacker, defence.Tick);
        if (defence.Kind == CombatDefenceKind.Dodged)
        {
            Experience(world, defence.Attacker, defence.Defender, XpDeed.Missed, defence.Sequence, defence.Tick);
            return;
        }

        Experience(world, defence.Attacker, defence.Defender, XpDeed.WasBlocked, defence.Sequence, defence.Tick);

        bool parry = active && SecondBladeParry(world, ref _state[defence.Defender.Slot], defence.Tick);
        if (parry) _state[defence.Defender.Slot].ParryXpTick = world.Tick;
        Experience(world, defence.Defender, defence.Attacker, XpDeed.BlockedIt, defence.Sequence, defence.Tick, parry);
    }

    /// <summary>Whether the block at <paramref name="tick"/> is the second blade's parry (picked by <see cref="Defence"/> for this blow).</summary>
    bool SecondBladeParry(World world, ref DualFighter s, long tick) => s.Dual && Ms(world, tick - s.LastParry) <= 1500;

    /// <summary>
    /// Flow (rank 4+): the <c>flow attacks</c>th attack (3 as shipped, 1 to 8) aimed at the fighter within 5 s (blocked, dodged or landed) starts 4 s of flow, then 5 s before attacks
    /// count again.
    /// </summary>
    void Incoming(World world, ref DualFighter s)
    {
        long now = world.Tick;
        s.Incoming[s.IncomingNext] = now;
        s.IncomingNext = (s.IncomingNext + 1) % IncomingTicks.Length;
        var config = session.Config;
        if (s.Tier < config.FlowMinTier || !config.Flow || now < s.FlowReadyAt) return;

        int attacks = Math.Clamp(config.FlowAttacks, 1, IncomingTicks.Length);
        long oldest = s.Incoming[(s.IncomingNext - attacks + IncomingTicks.Length) % IncomingTicks.Length];
        if (Ms(world, now - oldest) > config.FlowWindowMs) return;

        s.FlowUntil = now + (long)(config.FlowDurationMs / 1000f / world.TickSeconds);
        s.FlowReadyAt = s.FlowUntil + (long)(config.FlowCooldownMs / 1000f / world.TickSeconds);
        _speech.Queue(s.Id, "flow");
    }

    #endregion

    #region Speed and experience

    /// <summary>
    /// A dual fighter's attack and block rates (the original's <c>calculateAttackOrBlockSpeed</c> hook): the game's rate redone with Dexterity
    /// x (1 + <c>dexterity bonus</c>) in the game's formula, then x the dual factor (<see cref="SpeedFactor"/>) and, for an attack in flow,
    /// x (1 + <c>flow speed</c>); a rate raised past the step before stops at <c>attack speed cap</c> (+ <c>flow attack cap bonus</c> in flow)
    /// or <c>block speed cap</c>. Left-handed: x the left-hand speed.
    /// </summary>
    public float Rate(World world, in CombatSpeedAsk ask)
    {
        if (ask.Kind is not (CombatSpeedKind.Attack or CombatSpeedKind.Block)) return ask.Rate;
        if (_state.IsLeftHanded(ask.Character.Slot, ask.Character)) return ask.Rate * _state[ask.Character.Slot].LeftSpeed;
        if (!_state.IsDual(ask.Character.Slot, ask.Character)) return ask.Rate;
        if (world.Characters.Cold(ask.Character.Slot) is not { Stats: not null, Medical: not null, Fighter.Weapon: { } main } cold) return ask.Rate;

        ref var s = ref _state[ask.Character.Slot];
        var config = session.Config;
        bool attack = ask.Kind == CombatSpeedKind.Attack;
        float dex = CombatAccess.Eff(cold, StatsEnumerated.Dexterity);
        float rate = DexterityRate(PairWeightRate(ask.Rate, cold, main, s.Off, attack), CombatAccess.Eff(cold, main.Skill), dex, attack);
        bool flow = attack && InFlow(world, ref s);
        float m = SpeedFactor(ref s, dex) * (flow ? 1 + config.FlowSpeed : 1);
        if (m <= 1) return rate * m;

        float cap = attack ? MathF.Max(config.AttackSpeedCap, 0.1f) + (flow ? config.FlowCapBonus : 0) : MathF.Max(config.BlockSpeedCap, 0.1f);
        return MathF.Min(rate * m, MathF.Max(rate, cap));
    }

    /// <summary>
    /// The game's rate with the pair's weight in its weapon-weight rule instead of the main weapon's (the original's
    /// <c>_calculateWeaponWeightSpeedMultiplier</c> hook): (both weapons' weight) x <c>pair weight mult</c> (1.25); the game's term is
    /// 0.5 + 0.5 x min(1, encumbrance + 0.5) x (1 - the weight factor), so the rate is rescaled by the two terms' ratio, never past its clamp.
    /// </summary>
    float PairWeightRate(float rate, CharacterCold cold, WeaponInstance main, WeaponInstance? off, bool attack)
    {
        if (_xp is null || off is null) return rate;

        var fighter = cold.Fighter!;
        float strength = cold.Stats![StatsEnumerated.Strength], injury = cold.Medical!.StatMultiplier(StatsEnumerated.Strength);
        float load = MathF.Min(1, fighter.EncumbranceFactor + 0.5f);
        float Term(float weight) => 0.5f + 0.5f * load * (1 - Math.Clamp(_xp.WeaponWeightStrengthFactor(weight, strength, injury), 0, 1));

        float single = Term(main.Stats.Weight);
        float pair = Term(PairWeight(main, off));
        return single > 0 ? MathF.Min(rate * pair / single, attack ? 1.2f : 4f) : rate;
    }

    /// <summary>The pair's weight in the weight and speed rules: both weapons' x <c>pair weight mult</c>.</summary>
    float PairWeight(WeaponInstance main, WeaponInstance off) => (main.Stats.Weight + off.Stats.Weight) * session.Config.PairWeightMult;

    /// <summary>
    /// The game's rate <paramref name="rate"/> with Dexterity counted x (1 + <c>dexterity bonus</c>, 0 to 1): the game's formula
    /// clamp((skill x 0.4 + Dexterity x 0.6) / 100) to 0.8 .. 1.2 for an attack, 0.6 .. 4 for a block, rescaled, never past the clamp's top.
    /// </summary>
    float DexterityRate(float rate, float skill, float dex, bool attack)
    {
        float d = Math.Clamp(session.Config.DexterityBonus, 0, 1);
        if (d <= 0) return rate;

        float lo = attack ? 0.8f : 0.6f, hi = attack ? 1.2f : 4f;
        float plain = Math.Clamp((skill * 0.4f + dex * 0.6f) * 0.01f, lo, hi);
        float strong = Math.Clamp((skill * 0.4f + dex * (1 + d) * 0.6f) * 0.01f, lo, hi);
        return strong > plain ? MathF.Min(rate * strong / plain, MathF.Max(rate, hi)) : rate;
    }

    /// <summary>
    /// The dual speed factor: below <c>speed full dp</c> (30) a beginner's <c>speed at dp 0</c> (0.85) rising to 1; from there 1 + <c>speed
    /// bonus</c> (0.3) x the shares of Dexterity and Path above <c>speed bonus from</c> (30), both clamped 0 to 100.
    /// </summary>
    float SpeedFactor(ref DualFighter s, float dexterity) => SpeedFactor(s.Path, dexterity);

    float SpeedFactor(float pathNow, float dexterity)
    {
        var config = session.Config;
        float path = Math.Clamp(pathNow, 0, 100), dex = Math.Clamp(dexterity, 0, 100);
        if (path < config.SpeedFullPath) return config.SpeedAtZero + (1 - config.SpeedAtZero) * path / config.SpeedFullPath;

        float b = MathF.Max(config.SpeedBonus, 0);
        float span = 100 - config.SpeedBonusFrom;
        if (span <= 0) return 1 + b;

        return 1 + b * Math.Clamp((dex - config.SpeedBonusFrom) / span, 0, 1) * Math.Clamp((path - config.SpeedBonusFrom) / span, 0, 1);
    }

    /// <summary>
    /// The game's weapon experience of a dual fighter whose two weapons are of different kinds: an off-hand blow's, and a second-blade parry's,
    /// goes to the second weapon's skill (the original's <c>xpMelee</c> hook). Dual Wielding's own experience is <see cref="Experience"/>'s.
    /// </summary>
    public float Gain(World world, in ExperienceGain gain)
    {
        if (gain.Source != ExperienceSource.Combat || !_state.IsDual(gain.Character.Slot, gain.Character)) return gain.Amount;
        if (world.Characters.Cold(gain.Character.Slot) is not { Fighter.Weapon: { } main }) return gain.Amount;

        ref var s = ref _state[gain.Character.Slot];
        if (s.Off is null || gain.Skill != main.Skill || s.Off.Skill == main.Skill) return gain.Amount;
        if (!s.OffBlowXp && s.ParryXpTick != world.Tick) return gain.Amount;

        s.PendingOffXp += gain.Amount;
        return 0;
    }

    #endregion
}
