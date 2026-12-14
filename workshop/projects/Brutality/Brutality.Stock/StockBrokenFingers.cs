using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace Meitou.Brutality;

/// <summary>
/// Finger and toe injuries, as masks of ten bits: 0-4 the left hand's thumb to little finger (or the left foot's big to little toe), 5-9 the right's.
/// A hard crush on an arm can break a finger (shown as a bruise over the fingers, healing with the arm);
/// a hard cut can take a finger off (removed from the mesh by <see cref="StockFingerMesh"/>, permanently).
/// </summary>
internal static class StockBrokenFingers
{
    internal const int FingersPerHand = 5, LeftMask = 0x1F, RightMask = LeftMask << FingersPerHand, AllMask = LeftMask | RightMask;
    static readonly RngPurpose breakPurpose = (RngPurpose)(uint)(Rng.StableHash("meitou.brutality.broken-finger") | 0x80000000UL);
    static readonly RngPurpose cutPurpose = (RngPurpose)(uint)(Rng.StableHash("meitou.brutality.cut-finger") | 0x80000000UL);
    static readonly RngPurpose breakToePurpose = (RngPurpose)(uint)(Rng.StableHash("meitou.brutality.broken-toe") | 0x80000000UL);
    static readonly RngPurpose cutToePurpose = (RngPurpose)(uint)(Rng.StableHash("meitou.brutality.cut-toe") | 0x80000000UL);

    /// <summary>
    /// The broken-finger (arms) or broken-toe (legs, <paramref name="toes"/>) mask after a crushing hit on <paramref name="part"/>;
    /// digits already gone (<paramref name="missing"/>) cannot break.
    /// </summary>
    internal static int Break(World world, in CombatHit hit, BodyPartTemplate part, float damage, float maximum, int mask, int missing = 0, bool toes = false) =>
        Roll(world, hit, part, damage, maximum, mask, missing, toes ? breakToePurpose : breakPurpose, toes, threshold: .12f, minimum: 6, scale: .6f, cap: .6f);

    /// <summary>The cut-finger or cut-toe mask after a cutting hit on <paramref name="part"/>, rarer than a break.</summary>
    internal static int Sever(World world, in CombatHit hit, BodyPartTemplate part, float cut, float maximum, int mask, bool toes = false) =>
        Roll(world, hit, part, cut, maximum, mask, 0, toes ? cutToePurpose : cutPurpose, toes, threshold: .2f, minimum: 10, scale: .4f, cap: .35f);

    static int Roll(World world, in CombatHit hit, BodyPartTemplate part, float damage, float maximum, int mask, int missing,
        RngPurpose purpose, bool toes, float threshold, float minimum, float scale, float cap)
    {
        int first = toes ? 2 : 0;
        if (part.LimbSlot != first && part.LimbSlot != first + 1 || !(maximum > 0) || !float.IsFinite(damage)
            || damage < Math.Max(minimum, maximum * threshold)) return mask;
        int shift = part.LimbSlot == first ? 0 : FingersPerHand;
        int taken = (mask | missing) >> shift & LeftMask;
        if (taken == LeftMask) return mask;
        ulong roll = Rng.Hash(world.Seed, Rng.Key(hit.Victim), purpose, CombatRolls.BlowCounter(hit.Attacker.Slot, hit.Sequence, hit.Blow, 0));
        float chance = Math.Clamp(.1f + damage / maximum * scale, .1f, cap);
        if ((roll & 0xFFFF) / 65535f >= chance) return mask;
        int start = (int)((roll >> 16) % FingersPerHand);
        for (int i = 0; i < FingersPerHand; i++)
        {
            int finger = (start + i) % FingersPerHand;
            if ((taken >> finger & 1) == 0) return mask | 1 << (shift + finger);
        }
        return mask;
    }

    /// <summary>A sandbox preview mask: "all" or a hex mask from <paramref name="variable"/>, only with --sandbox.</summary>
    internal static int PreviewMask(string variable) =>
        !Environment.GetCommandLineArgs().Contains("--sandbox", StringComparer.Ordinal) ? 0
        : Environment.GetEnvironmentVariable(variable) is not { Length: > 0 } value ? 0
        : value == "all" ? AllMask
        : int.TryParse(value, System.Globalization.NumberStyles.HexNumber, null, out int mask) ? mask & AllMask : 0;
}
