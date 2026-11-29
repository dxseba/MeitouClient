using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>The pool draw, the checks every move passes, the cooldowns and the final filter.</summary>
ref partial struct MovePicker
{
    /// <summary>
    /// A pool draw: up to <paramref name="tries"/> calls of the game's chooser on the private pool (within the pick's budget). A move counts when
    /// its clip is on (<c>needs clip</c>), the pair's weapons are in its <c>move weapons</c>, it fits <paramref name="hand"/>; for a
    /// <paramref name="target"/> only that move is taken. Else it is off its own cooldown, not both blades with <paramref name="noDouble"/>, of
    /// <paramref name="kind"/> (the fighter's last move only as a fallback when <c>no repeat</c>); with <c>even picks</c> the least-played of the
    /// distinct ones wins. With none of the kind, a move of another ordinary kind seen first.
    /// </summary>
    Move? Draw(in AttackQuery q, ref DualFighter s, MoveKind kind, int tries, bool noDouble, Move? target, Hand hand)
    {
        var pool = q with { Category = PoolCategory, Skill = PoolSkill(ref s), Animal = true };
        bool special = kind is MoveKind.Finisher or MoveKind.Opener;
        int repeat = Config.NoRepeat && !special ? s.LastMove : -1;
        bool even = Config.EvenPicks && target is null && !special;
        Move? taken = null, repeatFallback = null, otherKind = null;
        var distinct = even ? new List<Move>(16) : null;
        for (int n = 0; n < tries && _budget > 0 && taken is null; n++)
        {
            _budget--;
            if (system.Moves.Of(AttackChoice.Original(system, pool, Roll())) is not { } m || !Fits(m, ref s, hand)) continue;

            if (target is not null)
            {
                if (ReferenceEquals(m, target)) taken = m;
                continue;
            }

            if (!OrdinaryReady(m, ref s) || noDouble && m.BothBlades) continue;

            if (m.Index == repeat)
            {
                if (m.Kind == kind) repeatFallback ??= m;
            }
            else if (m.Kind == kind)
            {
                if (distinct is null) taken = m;
                else if (!distinct.Contains(m) && distinct.Count < 16) distinct.Add(m);
            }
            else if (!m.Special)
            {
                otherKind ??= m;
            }
        }

        if (distinct is { Count: > 0 }) taken = LeastUsed(distinct, s.Tier);
        return taken ?? repeatFallback ?? (special ? null : otherKind);
    }

    /// <summary>The skill the pool is drawn at: Path, just below the next rank's Path when the rank is capped below the Path's.</summary>
    readonly float PoolSkill(ref DualFighter s)
    {
        int byPath = Ranks.Tier(Config, s.Path, float.MaxValue);
        if (s.Tier >= byPath || s.Tier >= 5) return s.Path;

        float next = s.Tier < Config.TierPath.Length ? Config.TierPath[s.Tier] : 1000;
        return MathF.Min(s.Path, next - 0.01f);
    }

    /// <summary>Its clip switched on when it needs one, the pair's categories in its <c>move weapons</c>, the arm it uses.</summary>
    readonly bool Fits(Move m, ref DualFighter s, Hand hand)
    {
        if (m.NeedsClip && (!system.Session.Settings.Animations || !Config.ClipOn(m.Clip) || !PoseLayer.HasTrack(m.Track))) return false;
        if (m.WeaponMask != 0 && !Categories(ref s, m.WeaponMask)) return false;

        return hand switch { Hand.Off => !m.RightArmOnly, Hand.Main => m.RightArmOnly, _ => true };
    }

    readonly bool Categories(ref DualFighter s, int mask)
    {
        if (world.Characters.Cold(slot)?.Fighter?.Weapon is not { } main || s.Off is not { } off) return false;

        return (mask & 1 << main.Data.SkillCategory) != 0 && (mask & 1 << off.Data.SkillCategory) != 0;
    }

    /// <summary>The least played of <paramref name="moves"/> at the rank (plays / weight, shared by every fighter; ties keep the earlier).</summary>
    readonly Move? LeastUsed(List<Move> moves, int tier)
    {
        Move? best = null;
        float bestScore = float.MaxValue;
        foreach (var m in moves)
        {
            float w = m.WeightAt(tier, Config.BaseStrikeWeightHigh);
            if (w <= 0) continue;

            float score = system.Plays(tier, m.Index) / w;
            if (score < bestScore) (best, bestScore) = (m, score);
        }

        return best;
    }

    /// <summary>A special's switches, Path and clip: the Dash slash and Spin's <c>[Moves]</c> switches, the Spin at rank 4 and its min skill.</summary>
    readonly bool Eligible(Move m, ref DualFighter s)
    {
        if (m.BuiltIn == 10 && !Config.DashSlash || m.BuiltIn == 12 && !Config.Spin) return false;

        float minSkill = m.BuiltIn == 12 && Config.SpinMinSkill >= 0 ? Config.SpinMinSkill : MathF.Max(m.Tech.MinSkill, 0);
        if (minSkill > s.Path || m.BuiltIn == 12 && s.Tier < 4) return false;

        return !m.NeedsClip || system.Session.Settings.Animations && Config.ClipOn(m.Clip) && PoseLayer.HasTrack(m.Track);
    }

    /// <summary>A special's own cooldown (<c>[Moves] dash_cooldown_ms</c> / <c>spin_cooldown_ms</c> when set, else the record's).</summary>
    readonly bool SpecialReady(Move m, ref DualFighter s)
    {
        int cooldown = m.BuiltIn == 10 && Config.DashCooldownMs >= 0 ? Config.DashCooldownMs
            : m.BuiltIn == 12 && Config.SpinCooldownMs >= 0 ? Config.SpinCooldownMs
            : m.CooldownMs;
        return Ready(ref s, m.Index, cooldown);
    }

    /// <summary>An ordinary move's cooldown (<c>[Moves] big_chop_cooldown_ms</c> for the big chop when set, else the record's).</summary>
    readonly bool OrdinaryReady(Move m, ref DualFighter s) => m.Special || Ready(ref s, m.Index, OrdinaryCooldown(m));

    readonly int OrdinaryCooldown(Move m) => m.BuiltIn == 49 && Config.BigChopCooldownMs >= 0 ? Config.BigChopCooldownMs : m.CooldownMs;

    readonly bool Ready(ref DualFighter s, int move, int cooldownMs)
    {
        if (cooldownMs <= 0 || s.Cooldowns is not { } cd || !cd.TryGetValue(move, out long at)) return true;

        return at > now || Ms(now - at) >= cooldownMs;
    }

    /// <summary>The double-hit cooldown: <c>double hit cooldown ms</c>, shortened by Mugen's curve at its rank.</summary>
    readonly bool DoubleReady(ref DualFighter s)
    {
        float plain = MathF.Max(0, Config.DoubleHitCooldownMs);
        float cooldown = Config.Mugen && s.Tier >= Config.MugenMinTier ? MathF.Min(plain, MathF.Max(0, Config.MugenCooldown.At(s.Path))) : plain;
        return s.LastDouble > now || Ms(now - s.LastDouble) >= cooldown;
    }
}
