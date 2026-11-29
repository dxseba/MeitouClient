using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>The final filter every pick but a finisher passes (the original's, in its order), and the swing's bookkeeping.</summary>
ref partial struct MovePicker
{
    MovePick Final(in AttackQuery q, int pick, bool special, ref float maxReach, bool chain = false)
    {
        ref var s = ref State;
        pick = OnlyOurs(q, ref s, pick, maxReach);
        pick = LongDash(q, ref s, pick);
        if (system.Moves.Of(pick) is { Special: false } ordinary && OrdinaryCooldown(ordinary) > 0) (s.Cooldowns ??= [])[ordinary.Index] = now;

        pick = TwoHanded(q, ref s, pick, special);
        if (special) maxReach = DashReach(ref s, maxReach);
        return new MovePick(pick, system.Moves.Of(pick), chain);
    }

    /// <summary>
    /// <c>only my strikes</c>: a pick that is not one of the pool's ordinary moves with its clip on and off its cooldown is drawn again (16
    /// calls of the pool, the least played of the distinct ones, the last move only as a fallback); with none the fighter walks in (no pick)
    /// unless the game's pick is none or nothing is cooling and the enemy is in reach.
    /// </summary>
    int OnlyOurs(in AttackQuery q, ref DualFighter s, int pick, float maxReach)
    {
        if (!Config.OnlyMyStrikes || !system.Session.Settings.OnlyMyStrikes) return pick;
        if (system.Moves.Of(pick) is { } own && Ours(own) && OrdinaryReady(own, ref s)) return pick;

        var pool = q with { Category = PoolCategory, Skill = PoolSkill(ref s), Animal = true };
        var distinct = new List<Move>(16);
        Move? repeat = null;
        bool cooling = false;
        for (int n = 0; n < 16; n++)
        {
            if (system.Moves.Of(AttackChoice.Original(system, pool, Roll())) is not { } m || !Ours(m) || m.Special || !Fits(m, ref s, Hand.Any))
                continue;

            if (!OrdinaryReady(m, ref s)) cooling = true;
            else if (m.Index == s.LastMove) repeat ??= m;
            else if (!distinct.Contains(m)) distinct.Add(m);
        }

        var found = (distinct.Count > 0 ? LeastUsed(distinct, s.Tier) : null) ?? repeat;
        if (found is not null)
        {
            Taken(ref s, found);
            return found.Index;
        }

        if (pick < 0 || !cooling && q.Gap <= maxReach) return pick;

        s.WalkIn = true;
        return -1;
    }

    /// <summary>One of the pool's moves with a clip switched on.</summary>
    readonly bool Ours(Move m) => m.Clip.Length > 0 && Config.ClipOn(m.Clip);

    /// <summary>
    /// <c>long dash shared cooldown</c>: another mod's move reaching <c>long move min distance</c> (20) or more takes the Dash slash's cooldown;
    /// while that cools, up to 6 picks of the game's are tried for one of the pool's or a shorter one, else the fighter walks in.
    /// </summary>
    int LongDash(in AttackQuery q, ref DualFighter s, int pick)
    {
        if (!Config.LongDashSharedCooldown || !Foreign(pick, out var tech) || tech.AttackDistance < Config.LongMoveMinDistance) return pick;
        if (Dash() is not { } dash) return pick;

        if (SpecialReady(dash, ref s))
        {
            (s.Cooldowns ??= [])[dash.Index] = now;
            return pick;
        }

        return Repick(q, 6, Rule.Short);
    }

    readonly Move? Dash()
    {
        foreach (var m in system.Moves.Specials)
        {
            if (m.Kind == MoveKind.Opener && m.BuiltIn == 10) return m;
        }

        return null;
    }

    /// <summary>
    /// A special fighter's long move of another mod (<c>mirror long dash</c>) starts the double-hit cooldown when it is ready. Else another mod's
    /// move longer than <c>two handed repick over</c> (25) without <c>1 handed</c> is picked again, up to 6 times, for one that is not.
    /// </summary>
    int TwoHanded(in AttackQuery q, ref DualFighter s, int pick, bool special)
    {
        if (!Foreign(pick, out var tech)) return pick;

        if (special && Config.MirrorLongDash && tech.AttackDistance >= Config.LongMoveMinDistance && DoubleReady(ref s))
        {
            s.LastDouble = now;
            return pick;
        }

        if (tech.AttackDistance <= Config.TwoHandedRepickOver || (tech.Kinds & WeaponKinds.OneHanded) != 0) return pick;

        int again = Repick(q, 6, Rule.NotTwoHandedLong);
        return again >= 0 ? again : pick;
    }

    /// <summary>A pick of the game's that is not one of the pool's moves, and its technique.</summary>
    readonly bool Foreign(int pick, out CombatTechnique tech)
    {
        var all = system.Combat?.Techniques;
        tech = null!;
        if (pick < 0 || all is null || pick >= all.Count || system.Moves.Of(pick) is not null) return false;

        tech = all[pick];
        return true;
    }

    /// <summary>What a repick of the game's must be: the pool's or shorter than a long move; or not another mod's long two-handed move.</summary>
    enum Rule { Short, NotTwoHandedLong }

    /// <summary>Up to <paramref name="tries"/> picks of the game's (within the budget), the first that keeps <paramref name="rule"/>; -1 for none.</summary>
    int Repick(in AttackQuery q, int tries, Rule rule)
    {
        for (int n = 0; n < tries && _budget > 0; n++)
        {
            _budget--;
            int again = AttackChoice.Original(system, q, Roll());
            if (again >= 0 && Keeps(again, rule)) return again;
        }

        return -1;
    }

    readonly bool Keeps(int pick, Rule rule)
    {
        if (!Foreign(pick, out var t)) return true;

        return rule == Rule.Short
            ? t.AttackDistance < Config.LongMoveMinDistance
            : t.AttackDistance <= Config.TwoHandedRepickOver || (t.Kinds & WeaponKinds.OneHanded) != 0;
    }

    /// <summary>
    /// The reach a special fighter engages from: the game's plus the first ready opener's <c>max gap</c> when no other usable opener has as high a
    /// <c>chance</c>, else the largest <c>max gap</c> of the usable openers.
    /// </summary>
    readonly float DashReach(ref DualFighter s, float reach)
    {
        float largest = -1;
        Move? first = null;
        foreach (var m in system.Moves.Specials)
        {
            if (m.Kind != MoveKind.Opener || !Eligible(m, ref s)) continue;

            largest = MathF.Max(largest, m.MaxGap);
            if (first is null && BladeShown(ref s) && SpecialReady(m, ref s)) first = m;
        }

        if (first is not null && !Rival(first, ref s)) largest = first.MaxGap;

        return largest > 0 ? MathF.Max(reach, reach + largest) : reach;
    }

    /// <summary>Another usable opener with a <c>chance</c> at least <paramref name="first"/>'s.</summary>
    readonly bool Rival(Move first, ref DualFighter s)
    {
        foreach (var o in system.Moves.Specials)
        {
            if (o != first && o.Kind == MoveKind.Opener && o.Tech.Chance >= first.Tech.Chance && Eligible(o, ref s)) return true;
        }

        return false;
    }

    /// <summary>The pick became a swing: the attack number its blows carry.</summary>
    public static void Commit(NitoryuSystem system, int slot, MovePick pick, int attackSeq, int technique)
    {
        ref var s = ref system.State[slot];
        s.PickSeq = attackSeq;
        s.PickTech = pick.Move is { } m && m.Index == technique ? m.Index : -1;
        if (s.RiposteSeq >= 0 && s.RiposteSeq != attackSeq) s.RiposteSeq = -1;
    }
}
