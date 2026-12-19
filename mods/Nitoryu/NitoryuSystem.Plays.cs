using Meitou.Simulation;

namespace Meitou.Nitoryu;

/// <summary>
/// The even pick's play counts, per rank and move and shared by every fighter (the original's): a fighter's picks are noted in its own step
/// and counted here in the serial update, so a parallel pick reads the counts as of the last update.
/// </summary>
sealed partial class NitoryuSystem
{
    readonly Dictionary<(int Tier, int Move), int> _plays = [];

    /// <summary>How often <paramref name="move"/> was picked at <paramref name="tier"/>.</summary>
    public int Plays(int tier, int move) => _plays.GetValueOrDefault((tier, move));

    /// <summary>Counts the fighter's picks since the last update (serial).</summary>
    void CountPlays(ref DualFighter s)
    {
        if (s.Plays is not { Count: > 0 } plays) return;

        foreach (var play in plays) _plays[play] = _plays.GetValueOrDefault(play) + 1;
        plays.Clear();
    }

    /// <summary>The pressure stacks the fighter in <paramref name="slot"/> holds on its current target (0 for another presser's).</summary>
    public int PressureOnTarget(World world, int slot)
    {
        if (_combat is null) return 0;

        int target = _combat.StateOf(_state[slot].Id).TargetSlot;
        if ((uint)target >= (uint)_state.Count) return 0;

        ref var t = ref _state[target];
        return t.PressureBy.Slot == slot && t.PressureBy == _state[slot].Id ? Stacks(world, ref t, world.Tick) : 0;
    }
}
