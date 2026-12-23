using Meitou.Modding;
using Meitou.Simulation;
using Meitou.PortNetwork;

namespace Meitou.Nitoryu;

sealed record BladeRow(CharacterId Id, bool Off, bool Any, ButtonState? Buttons, PoseRequest? Pose, SecondBlade? Weapon, PaneInfo? Info);
sealed record BladeView(BladeRow[] Rows);

sealed partial class NitoryuSystem
{
    BladeView? _packet;
    long _nextPacket;
    public object? Publish(World world)
    {
        if (world.Players.Seats.Count < 2) return null;
        if (_packet != null && world.Tick < _nextPacket) return _packet;
        _nextPacket = world.Tick + 3;
        var rows = new List<BladeRow>();
        var table = world.Characters;
        bool coop = world.Players.Mode == Simulation.Player.PlayerMode.SharedCoop;
        for (int i = 0; i < table.HighWater && rows.Count < 256; i++)
        {
            if (!table.Next[i].Alive || table.Previous[i].Dormant) continue;
            var id = table.IdOf(i);
            bool pose = PoseRequests.Table.TryGetValue(id, out var motion);
            bool weapon = Drawn.TryGetValue(id, out var blade);
            if (table.Cold(i)?.IsPlayer != true && !pose && !weapon) continue;
            rows.Add(new(id, _off.Contains(id), _any.Contains(id),
                InventoryButtons.States.TryGetValue(id, out var buttons) ? buttons : null,
                pose ? motion : null, weapon ? blade : null, coop ? StatsPane.Info.GetValueOrDefault(id) : null));
        }
        return _packet = new(rows.ToArray());
    }

    static void Apply(CharacterId id, BladeRow? row)
    {
        if (row?.Buttons is { } buttons) InventoryButtons.States[id] = buttons;
        else InventoryButtons.States.TryRemove(id, out _);
        if (row?.Pose is { } motion) PoseRequests.Table[id] = motion;
        else PoseRequests.Table.TryRemove(id, out _);
        if (row?.Weapon is { } weapon) Drawn[id] = weapon;
        else Drawn.TryRemove(id, out _);
        if (row?.Info is { } info) StatsPane.Info[id] = info;
        else StatsPane.Info.TryRemove(id, out _);
    }

    internal static void Network(ModContext context)
    {
        context.RegisterCommand<ToggleDualOrder>("dual-v1", new ActorCodec<ToggleDualOrder>(
            c => c.Characters.Single(), _ => 0, (id, _, tick) => new ToggleDualOrder([id]) { Tick = tick }, 0),
            (w, c) => c.Characters.Count == 1 && Peer.Owns(w, c, c.Characters[0]));
        context.RegisterCommand<ToggleAnyWeaponOrder>("any-v1", new ActorCodec<ToggleAnyWeaponOrder>(
            c => c.Character, _ => 0, (id, _, tick) => new ToggleAnyWeaponOrder(id) { Tick = tick }, 0),
            (w, c) => Peer.Owns(w, c, c.Character));
        context.RegisterSnapshotExtra<BladeView>("blades-v1", new ViewCodec<BladeView>());
        context.AddConsoleCommand("nitoryu", "nitoryu [dual|any]", "Show or toggle the selected fighter's blade settings.", c =>
        {
            if (c.Selected.Count == 0) return "Select a fighter.";
            var id = c.Selected[0];
            if (c.Arguments.LastOrDefault() == "dual") c.Enqueue(new ToggleDualOrder([id]) { Tick = c.Tick });
            if (c.Arguments.LastOrDefault() == "any") c.Enqueue(new ToggleAnyWeaponOrder(id) { Tick = c.Tick });
            var row = c.Snapshot.Extra<BladeView>()?.Rows.FirstOrDefault(r => r.Id == id);
            return row == null ? "No remote state" : $"{id} dual={!row.Off} any={row.Any} pose={row.Pose != null}";
        });
        var previous = new HashSet<CharacterId>();
        long tick = -1;
        context.AddFrame(frame =>
        {
            if (!Peer.Replica(frame)) { previous.Clear(); tick = -1; return; }
            var snapshot = frame.Snapshot;
            if (snapshot.Tick == tick) return;
            tick = snapshot.Tick;
            var visible = snapshot.Characters.Select(c => c.Id).ToHashSet();
            var next = new HashSet<CharacterId>();
            foreach (var row in snapshot.Extra<BladeView>()?.Rows ?? [])
                if (visible.Contains(row.Id)) { next.Add(row.Id); Apply(row.Id, row); }
            foreach (var id in previous)
                if (!next.Contains(id)) Apply(id, null);
            previous = next;
        });
    }
}
