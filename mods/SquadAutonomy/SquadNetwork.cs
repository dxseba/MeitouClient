using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using Meitou.PortNetwork;

namespace Meitou.SquadAutonomy;

static class SquadNetwork
{
    // Snapshot extras are broadcast. Echo only the revision and keep clan plans on their authoring client.
    static readonly Dictionary<int, (Guid Revision, Plan Plan)> Drafts = [];
    internal static Guid Remember(int id, Plan plan)
    {
        if (!Replica) return default;
        var revision = Guid.NewGuid();
        Drafts[id] = (revision, plan);
        return revision;
    }

    internal static AutonomyView? Remote;
    internal static bool Replica;
    internal static AutonomyView? Current => Replica ? Remote : SquadAutonomyMod.Running?.View;
    static HashSet<string> s_allowed = [];

    public static bool Allowed(World world, SimCommand request)
    {
        if (world.Players.SeatOf(request) is not { Away: false } seat) return false;
        int id = request switch
        {
            SquadPlanOrder p => p.SquadId, SquadHomeOrder h => h.SquadId, AutonomySwitchOrder s => s.SquadId, _ => -1
        };
        if (id < 0 || world.Squads.Find(id) is not { } squad || squad.Faction != seat.Faction.Index
            || !seat.Faction.Roles.MayControl(id, seat.MemberKey)) return false;
        if (request is not SquadPlanOrder plan) return true;
        return plan.Packages is { Count: <= 32 } && plan.Packages.All(p => p.Priority is >= 0 and <= 5 && s_allowed.Contains(p.Id))
            && (plan.Rest is null || s_allowed.Contains(plan.Rest))
            && (plan.Labouring == null || plan.Labouring.Values is { Count: <= 64 });
    }

    internal static void Install(ModContext context, PackageList packages)
    {
        s_allowed = packages.All.Concat(packages.Featured).Select(x => x.Id).ToHashSet();
        context.RegisterSnapshotExtra<AutonomyView>("plans-v1", new ViewCodec<AutonomyView>());
        context.RegisterCommand<SquadPlanOrder>("plan-v1", new RequestCodec<SquadPlanOrder>((p,t) =>
            new SquadPlanOrder(p.SquadId,p.Packages,p.Rest,p.StartHour,p.EndHour,p.Switches,p.Resting,p.Labouring,p.Gate,p.Revision) { Tick = t }), Allowed);
        context.RegisterCommand<SquadHomeOrder>("home-v1", new RequestCodec<SquadHomeOrder>((p,t) =>
            new SquadHomeOrder(p.SquadId,p.Clear,p.Work) { Tick = t }), Allowed);
        context.RegisterCommand<AutonomySwitchOrder>("switch-v1", new RequestCodec<AutonomySwitchOrder>((p,t) =>
            new AutonomySwitchOrder(p.SquadId,p.On) { Tick = t }), Allowed);
        context.AddFrame(frame =>
        {
            Replica = Peer.Replica(frame);
            if (!Replica) Drafts.Clear();
            Remote = Replica && frame.Snapshot.Extra<AutonomyView>() is { } view
                ? view with
                {
                    Inspected = frame.Snapshot.InspectedBuilding?.Instance,
                    Squads = (from row in view.Squads
                              join local in frame.Snapshot.PlayerSquads on row.Id equals local.Id
                              select row with
                              {
                                  Name = local.Name,
                                  Plan = row.PrivatePlan && Drafts.TryGetValue(row.Id, out var draft)
                                      && draft.Revision == row.Revision ? draft.Plan : row.Plan
                              }).ToArray()
                } : null;
        });
        context.AddConsoleCommand("squad-autonomy", "squad-autonomy [on|off]", "Show or change autonomy for the selected squad in co-op.", c =>
        {
            int id = c.Snapshot.Characters.FirstOrDefault(x => x.Selected)?.SquadId ?? -1;
            var row = Current?.Squads.FirstOrDefault(x => x.Id == id);
            if (row == null) return "No shared squad selected.";
            if (c.Arguments.LastOrDefault() is "on" or "off")
                c.Enqueue(new AutonomySwitchOrder(id, c.Arguments.Last() == "on") { Tick = c.Tick });
            return $"{row.Name} ({id}) autonomous={row.Autonomous}, packages={row.Plan?.Packages.Count ?? 0}";
        });
    }
}
