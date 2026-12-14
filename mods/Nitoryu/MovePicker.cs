using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>A dual fighter's choice: the technique to start (-1: none, the fighter walks in), the pool's move it is (null: the game's).</summary>
readonly record struct MovePick(int Technique, Move? Move, bool Chain = false);

/// <summary>
/// A dual fighter's attack choice, in the original's order (its <c>chooseAttack</c> hook; README "Facts"):
/// <list type="number">
/// <item>below rank 1 the game's pick;</item>
/// <item>specials (rank 3+, Dual Wielding as it counts in the fight at least <c>special min ambidexterity</c>): the triggers staggered target,
/// full pressure, a riposte window rolled at <c>cross riposte chance</c> (each arms the Cross), or a fresh arm;</item>
/// <item>the enemy more than <c>far pick gap</c> beyond reach: the game's pick (the fighter walks in);</item>
/// <item>a finisher on a trigger (returned as it is), else an opener whose gap window holds the enemy, higher <c>chance</c> first;</item>
/// <item>the second blade's turn (<see cref="OffHand"/>), else a main-blade strike at <c>main move share</c>, else the game's pick;</item>
/// <item>every result but a finisher then passes the final filter (<see cref="Final"/>).</item>
/// </list>
/// A pool draw asks the game's own chooser (<see cref="TechniqueChooser.ChooseAttack"/>) with the category of the private pool (21) and the
/// skill at Path, capped just below the next rank when the rank is capped, at most 32 calls a pick. Rolls are drawn from the fighter, its
/// attack number and the mod's purpose, in the original's order.
/// </summary>
ref partial struct MovePicker(NitoryuSystem system, World world, int slot, ulong key, int seq, int now)
{
    /// <summary>The private pool's category: the moves' <c>animal</c> ATTACK_NULL (21).</summary>
    const int PoolCategory = 21;

    int _budget = 32;
    int _roll;

    readonly NitoryuConfig Config => system.Session.Config;

    readonly ref DualFighter State => ref system.State[slot];

    float Roll() => Rng.Float(Rng.Hash(world.Seed, key, system.Session.Purpose, (ulong)(uint)seq << 16 | (uint)_roll++));

    readonly float Ms(long ticks) => ticks * world.TickSeconds * 1000;

    public MovePick Choose(in AttackQuery q, int vanilla, ref float maxReach)
    {
        ref var s = ref State;
        if (s.Tier < 1 || system.Moves.All.Count == 0) return Final(q, vanilla, special: false, ref maxReach);

        bool special = s.Tier >= 3 && s.Effective >= Config.SpecialMinAmbidexterity;
        string? trigger = special ? Trigger(q, ref s) : null;
        float reach = maxReach;
        if (q.Gap - reach > Config.FarPickGap) return Final(q, vanilla, special, ref maxReach);

        if (trigger is not null && Finisher(q, ref s, trigger) is { } finisher) return new MovePick(finisher.Index, finisher);
        if (special && Opener(q, ref s, reach) is { } opener) return Final(q, opener.Index, special, ref maxReach);

        var off = OffHand(q, ref s, out bool chain);
        if (off is not null) return Final(q, off.Index, special, ref maxReach, chain);
        if (MainHand(q, ref s) is { } main) return Final(q, main.Index, special, ref maxReach);

        return Final(q, vanilla, special, ref maxReach);
    }

    /// <summary>The special trigger, in the original's priority (the first three arm the Cross); null for none.</summary>
    string? Trigger(in AttackQuery q, ref DualFighter s)
    {
        string? trigger = null;
        if (q.TargetStaggered) trigger = "stagger";
        else if (FullPressure()) trigger = "pressure";
        else if (RiposteWindow(ref s) && Roll() < Config.CrossRiposteChance) trigger = "riposte";

        if (trigger is not null)
        {
            s.CrossArm = now;
            return trigger;
        }

        long armed = now - s.CrossArm;
        return armed >= 0 && Ms(armed) <= Config.CrossArmMs ? "armed" : null;
    }

    readonly bool FullPressure() => system.PressureOnTarget(world, slot) >= Config.PressureMaxStacks;

    /// <summary>The Cross riposte window: within <c>cross riposte window ms</c> of the later of the last block and the last parry.</summary>
    readonly bool RiposteWindow(ref DualFighter s)
    {
        if (!Config.CrossRiposte) return false;

        long t = Math.Max(s.LastBlock, s.LastParry);
        return t <= now && Ms(now - t) <= Config.CrossRiposteWindowMs;
    }

    /// <summary>The first finisher of the registry that fits (its cooldowns, its roll, a pool draw of it, else itself in reach).</summary>
    Move? Finisher(in AttackQuery q, ref DualFighter s, string trigger)
    {
        foreach (var m in system.Moves.Specials)
        {
            if (m.Kind != MoveKind.Finisher || !Eligible(m, ref s) || !SpecialReady(m, ref s)) continue;
            if (!DoubleReady(ref s) || Roll() >= m.Roll) continue;

            var pick = Draw(q, ref s, MoveKind.Finisher, 10, noDouble: false, target: m, Hand.Any);
            if (pick is null && q.Gap <= TechniqueChooser.ReachOf(m.Tech, q.WeaponLength)) pick = m;
            if (pick is null) continue;

            s.CrossArm = long.MinValue / 2;
            StartSpecial(ref s, m);
            int who = slot;
            Diag.Log("pick", 40, () => $"slot {who}: special {m.Tech.Name} ({trigger})");
            return pick;
        }

        return null;
    }

    /// <summary>The first opener of the registry that fits; one that waits for a better-ranked ready opener is skipped.</summary>
    Move? Opener(in AttackQuery q, ref DualFighter s, float reach)
    {
        float beyond = q.Gap - reach;
        var specials = system.Moves.Specials;
        for (int i = 0; i < specials.Count; i++)
        {
            var m = specials[i];
            if (m.Kind != MoveKind.Opener || WaitsFor(m, i, ref s)) continue;
            if (!Eligible(m, ref s) || !BladeShown(ref s) || beyond < m.MinGap || beyond > m.MaxGap || !SpecialReady(m, ref s)) continue;
            if (m.Echo && !DoubleReady(ref s) || Roll() >= m.Roll) continue;

            if (Draw(q, ref s, MoveKind.Opener, 10, noDouble: false, target: m, Hand.Any) is not { } pick) continue;

            StartSpecial(ref s, m);
            return pick;
        }

        return null;
    }

    /// <summary>An earlier opener with a strictly higher <c>chance</c> is usable now: this one waits for it.</summary>
    readonly bool WaitsFor(Move m, int index, ref DualFighter s)
    {
        var specials = system.Moves.Specials;
        for (int j = 0; j < index; j++)
        {
            var o = specials[j];
            if (o.Kind == MoveKind.Opener && o.Tech.Chance > m.Tech.Chance && Eligible(o, ref s) && BladeShown(ref s) && SpecialReady(o, ref s))
                return true;
        }

        return false;
    }

    readonly bool BladeShown(ref DualFighter s) => NitoryuSystem.Drawn.ContainsKey(s.Id);

    void StartSpecial(ref DualFighter s, Move m)
    {
        (s.Cooldowns ??= [])[m.Index] = now;
        s.LastDouble = now;
    }
}
