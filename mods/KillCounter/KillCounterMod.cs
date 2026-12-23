using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.KillCounter;

/// <summary>Counts every character's kills, knockouts and limbs removed and shows them in the character stats window.</summary>
public sealed class KillCounterMod : IMod
{
    public void Initialize(ModContext context)
    {
        context.AddSystem("kills", _ => new KillCounterSystem(), SystemAnchor.AfterPart(StandardParts.Combat));
        context.AddFrame(frame => KillCounterUi.UiScale = frame.UiScale);
        context.RegisterSnapshotExtra<KillCounterSystem.Scores>("scores-v1", new PortNetwork.ViewCodec<KillCounterSystem.Scores>());
        context.AddFrame(frame =>
        {
            KillCounterSystem.Replica = PortNetwork.Peer.Replica(frame);
            KillCounterSystem.Remote = KillCounterSystem.Replica ? frame.Snapshot.Extra<KillCounterSystem.Scores>() : null;
        });
        context.AddConsoleCommand("kill-count", "kill-count", "Show the selected fighter's confirmed totals.", c =>
            c.Snapshot.Characters.FirstOrDefault(x => x.Selected) is { } actor
                ? $"{actor.Id} {KillCounterSystem.ReadScore(actor)}" : "Select a fighter.");
        NativeStats.Install(context);
        context.AddUi(new KillCounterUi());
        context.Log("Kill Counter initialized");
    }
}
