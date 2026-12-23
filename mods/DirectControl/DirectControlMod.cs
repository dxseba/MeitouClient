using Meitou.Modding;

namespace Meitou.DirectControl;

/// <summary>
/// Port of Direct Control (Re_Kenshi) 1.5.1 (smokefoolius, workshop 3737240806; GPLv3): V drives the selected character with WASD, with a
/// first-person and a third-person view and manual combat (Attack, Block with a timed perfect block, Dodge). README "Facts" for what follows the
/// original's DLL and ini, "Port choices" for the differences.
/// </summary>
public sealed class DirectControlMod : IMod
{
    public void Initialize(ModContext context)
    {
        var settings = new ControlSettings();
        ControlCore.Start(context, settings);
        ControlSystem.ServerSettings = settings;
        context.RegisterCommand<FightInput>("fight-v1", new PortNetwork.ActorCodec<FightInput>(
            c => c.Actor, c => c.Action, (id, action, tick) => new FightInput(id, action) { Tick = tick }, 6),
            (world, input) => PortNetwork.Peer.Owns(world, input, input.Actor));
        context.AddConsoleCommand("direct-input", "direct-input w|a|s|d|stop|manual|attack|block|release|dodge",
            "Take one short step or use manual combat in multiplayer.", c => Pilot.Current?.Input(c.Arguments.LastOrDefault()) ?? "Unavailable");
        context.AddConsoleCommand("direct-control", "direct-control", "Toggle control of the selected character.", command =>
        {
            if (Pilot.Current is not { } pilot) return "Direct Control unavailable.";
            pilot.Toggle(new Game.Host.Input.ModKeyContext(command.Snapshot, command.Selected, command.Tick, command.Enqueue));
            return pilot.On ? $"Driving {pilot.Controlled}" : "Direct Control off";
        });
        context.Log("Direct Control initialized");
    }
}
