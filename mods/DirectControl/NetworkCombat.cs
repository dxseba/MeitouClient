using System.Numerics;
using Meitou.Simulation;

namespace Meitou.DirectControl;

internal sealed record FightInput(CharacterId Actor, byte Action) : SimCommand;

sealed partial class ControlSystem
{
    internal static ControlSettings ServerSettings { get; set; } = new();
    readonly SortedDictionary<int, ControlSystem> _fighters = [];
    readonly Dictionary<int, ControlSystem> _bySlot = [];
    long _expires, _nextAttack, _nextBlock;

    // Updated only in the serial input phase. Each combat worker reads its own slot.
    void ReadNetwork(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_fighters.Count != 0)
        {
            foreach (var (seat, state) in _fighters.ToArray())
            {
                var actor = state.Controlled;
                if (world.Tick < state._expires && world.Players.Seat(seat) is { Away: false }
                    && PortNetwork.Peer.Owns(world, new FightInput(actor, 1) { Seat = seat, Tick = world.Tick }, actor)
                    && world.Characters.Cold(actor.Slot)?.Medical is not { Dead: true } and not { Unconscious: true }) continue;
                _fighters.Remove(seat);
                _bySlot.Remove(actor.Slot);
            }
        }
        foreach (var command in commands)
        {
            if (command is not FightInput input || input.Seat <= 0 || !PortNetwork.Peer.Owns(world, input, input.Actor)) continue;
            var id = input.Actor;
            int seat = input.Seat;
            _fighters.TryGetValue(seat, out var state);
            if (input.Action == 0)
            {
                if (state?.Controlled != id) continue;
                _fighters.Remove(seat);
                _bySlot.Remove(id.Slot);
                continue;
            }
            if (input.Action == 1)
            {
                if (world.Characters.Cold(id.Slot)?.Medical is { Dead: true } or { Unconscious: true }) continue;
                if (_bySlot.TryGetValue(id.Slot, out var owner) && owner != state) continue;
                if (state?.Controlled != id)
                {
                    if (state != null) _bySlot.Remove(state.Controlled.Slot);
                    state = new ControlSystem(purpose, constants);
                    _fighters[seat] = _bySlot[id.Slot] = state;
                }
                state.TakeControl(world, new ControlCommand(id, true, ServerSettings.Tuning()) { Tick = world.Tick });
                state._expires = world.Tick + Ticks(world, 5000);
                continue;
            }
            if (state?.Controlled != id || input.Action > 6) continue;
            var kind = input.Action == 6 ? PressKind.Attack : (PressKind)(input.Action - 2);
            if (kind == PressKind.Attack)
            {
                if (world.Tick < state._nextAttack) continue;
                state._nextAttack = world.Tick + Ticks(world, ServerSettings.AttackRecoveryMs);
            }
            if (kind == PressKind.Block)
            {
                if (world.Tick < state._nextBlock || state._blockHeld) continue;
                state._nextBlock = world.Tick + Ticks(world, ServerSettings.BlockCooldownMs);
            }
            state.Press(world, new CombatPress(id, kind, Approach: input.Action == 6) { Tick = world.Tick });
        }
    }
}

sealed partial class Pilot
{
    Vector2 _step;
    long _stepUntil, _refreshAt;

    void RefreshControl()
    {
        if (!Manual || HostAccess.Client is not { } client || client.CommandTick < _refreshAt) return;
        _refreshAt = client.CommandTick + 30;
        SendControl();
    }

    internal string Input(string? key)
    {
        if (!RemotePilot || !On || HostAccess.Client is not { } client ||
            HostAccess.Find(client.CurrentSnapshot, Controlled) is not { } me) return "Enable Direct Control first.";
        switch (key)
        {
            case "manual": ToggleManual(); return Manual ? "Manual on" : "Manual off";
            case "w": case "s": case "a": case "d": case "stop":
                _step = key switch { "w" => Vector2.UnitY, "s" => -Vector2.UnitY,
                    "a" => -Vector2.UnitX, "d" => Vector2.UnitX, _ => Vector2.Zero };
                _stepUntil = client.CommandTick + 10;
                break;
            case "attack" when Manual: Attack(me, 0); break;
            case "block" when Manual: BlockDown(me, 0); _consoleBlock = _blockSince >= 0; break;
            case "release" when Manual: _consoleBlock = false; if (_blockSince >= 0) BlockUp(me); break;
            case "dodge" when Manual: Send(new CombatPress(me.Id, PressKind.Dodge) { Tick = Now }); break;
            default: return "Use w/a/s/d/stop or enable manual combat first.";
        }
        return $"Direct {key} for {Controlled}";
    }
}
