using Meitou.Simulation;

namespace Meitou.Nitoryu;

/// <summary>
/// Foreign control (the original's <c>[Compat] foreign_control</c>): a mod that swings, blocks and switches weapons itself (direct control)
/// makes the port's own animations give way. <c>off</c>; <c>on</c>; <c>auto</c> (shipped) only while an assembly named like one of
/// <c>foreign control plugins</c> is loaded (<c>ShoulderCombat.dll</c> as shipped; the original asks whether that DLL is loaded, the port whether
/// a code mod assembly of that name is). While on, a player character's melee blow that the attack choice did not start marks it as driven
/// by that mod for <c>foreign control hold ms</c> (6000): its draw, sheathe and clips are skipped and its run hold waits <c>run ms</c> (300)
/// of steady running.
/// </summary>
sealed partial class NitoryuSystem
{
    bool? _foreignOn;

    bool ForeignOn => _foreignOn ??= ForeignMode();

    bool ForeignMode()
    {
        var config = session.Config;
        if (config.ForeignControl == "on") return true;
        if (config.ForeignControl != "auto") return false;

        var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
        string? hit = config.ForeignPlugins.Select(p => Path.GetFileNameWithoutExtension(p)).FirstOrDefault(loaded.Contains);
        if (hit is not null) session.Log($"foreign control on: {hit} is loaded");
        return hit is not null;
    }

    /// <summary>A player character's swing or block another mod started at <paramref name="tick"/> (its attack number not the pick's).</summary>
    void ForeignBlow(World world, CharacterId attacker, int sequence, long tick)
    {
        if (!ForeignOn || !_state.IsDual(attacker.Slot, attacker) || world.Characters.Cold(attacker.Slot) is not { IsPlayer: true }) return;

        ref var s = ref _state[attacker.Slot];
        if (s.PickSeq != sequence) s.ForeignAt = tick;
    }

    /// <summary>Whether another mod drives <paramref name="id"/>'s swings now: within <c>hold ms</c> of its last foreign swing.</summary>
    public bool ForeignControlled(World world, CharacterId id, CharacterCold cold)
    {
        if (!ForeignOn || !cold.IsPlayer || !_state.IsActive(id.Slot, id)) return false;

        long since = world.Tick - _state[id.Slot].ForeignAt;
        return since >= 0 && Ms(world, since) <= session.Config.ForeignHoldMs;
    }
}
