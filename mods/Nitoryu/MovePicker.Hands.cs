using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>Which arm a pool draw takes: any, the second blade's (no right-arm-only move) or the main blade's (only those).</summary>
enum Hand { Any, Off, Main }

/// <summary>The second blade's turn and the main blade's strike (the original's off-hand and main-hand picks).</summary>
ref partial struct MovePicker
{
    /// <summary>
    /// The second blade's turn. A pending riposte (a main-blade block, rank 3+) is used up now, taken within <c>counter window ms</c> at the
    /// counter chance; else a waiting Mugen chain (a twin, no double-hit wait); else a carried turn within <c>off hand carry ms</c>; else the
    /// off-hand share by Path (0 below the first rank's Path). A twin is rolled at the twin share (x <c>pair equal twin share</c> for equal blades,
    /// at most 1) and waits for the double hit, else it is a single strike. A turn that finds no move is carried to the next attack.
    /// </summary>
    Move? OffHand(in AttackQuery q, ref DualFighter s, out bool chain)
    {
        chain = false;
        bool counter = Counter(ref s);
        bool mugen = Chain(ref s) && !counter;
        var carriedKind = MoveKind.None;
        bool carried = !counter && !mugen && Carried(ref s, out carriedKind);
        MoveKind kind;
        if (counter) kind = TwinRoll(ref s);
        else if (mugen) kind = MoveKind.Twin;
        else if (carried) kind = carriedKind;
        else if (Roll() < OffShare(ref s)) kind = TwinRoll(ref s);
        else return null;

        bool noDouble = false;
        if (!mugen && kind == MoveKind.Twin && !DoubleReady(ref s))
        {
            kind = MoveKind.Strike;
            noDouble = true;
        }

        var m = Draw(q, ref s, kind, 12, noDouble, target: null, Hand.Off);
        if (m is null)
        {
            if (!carried && Config.OffHandCarry) (s.CarryKind, s.CarryAt) = (kind, now);
            return null;
        }

        Taken(ref s, m);
        s.RiposteSeq = counter ? seq + 1 : -1;
        if (m.BothBlades) s.LastDouble = now;
        chain = mugen;
        return m;
    }

    /// <summary>The pending riposte, used up whatever happens: within the window and rolled at the counter chance.</summary>
    bool Counter(ref DualFighter s)
    {
        if (!Config.Counter || s.CounterAt <= long.MinValue / 4) return false;

        long at = s.CounterAt;
        s.CounterAt = long.MinValue / 2;
        if (at > now || Ms(now - at) > Config.CounterWindowMs) return false;

        return Roll() < Math.Min(Config.CounterChanceAt(s.Path), 1);
    }

    /// <summary>A waiting Mugen chain, used up whatever happens.</summary>
    readonly bool Chain(ref DualFighter s)
    {
        bool waiting = Config.Mugen && s.Tier >= Config.MugenMinTier && now < s.ChainUntil;
        s.ChainUntil = long.MinValue / 2;
        return waiting;
    }

    readonly bool Carried(ref DualFighter s, out MoveKind kind)
    {
        kind = s.CarryKind;
        long at = s.CarryAt;
        (s.CarryKind, s.CarryAt) = (MoveKind.None, long.MinValue / 2);
        return kind != MoveKind.None && at <= now && Ms(now - at) <= Config.OffHandCarryMs;
    }

    readonly float OffShare(ref DualFighter s) =>
        s.Path >= (Config.TierPath.Length > 0 ? Config.TierPath[0] : 1000) ? Config.OffHandShare.At(s.Path) : 0;

    MoveKind TwinRoll(ref DualFighter s)
    {
        float equal = Config.PairBonuses && s.Traits.Equal ? Config.PairEqualTwinShare : 1;
        return Roll() < MathF.Min(1, Config.TwinShare.At(s.Path) * equal) ? MoveKind.Twin : MoveKind.Strike;
    }

    /// <summary>A main-blade strike at <c>main move share</c>: a single strike that uses the right arm only.</summary>
    Move? MainHand(in AttackQuery q, ref DualFighter s)
    {
        if (Roll() >= Config.MainMoveShare) return null;
        if (Draw(q, ref s, MoveKind.Strike, 12, noDouble: true, target: null, Hand.Main) is not { } m) return null;

        Taken(ref s, m);
        return m;
    }

    /// <summary>A Nitoryu move taken: the fighter's last move, and one play for the even pick.</summary>
    readonly void Taken(ref DualFighter s, Move m)
    {
        s.LastMove = m.Index;
        (s.Plays ??= []).Add((s.Tier, m.Index));
    }
}
