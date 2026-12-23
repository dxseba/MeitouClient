using Meitou.Modding;
using Meitou.PortNetwork;
using Meitou.Simulation;

namespace Meitou.SlaverMod;

sealed partial class SlaverSystem : ISnapshotSource
{
    internal static bool Replica;
    sealed record LedgerRow(CharacterId Id, int Faction, float Submission);
    sealed record Window(int Seat, TradeView View);
    sealed record Ledger(LedgerRow[] LedgerRows, Window[] Windows);
    readonly Dictionary<int, TradeView> _windows = [];

    internal static bool IsTradeBoss(string? record) => record is "54572-rebirth.mod" or "95766-rebirth.mod";

    static bool CanTrade(World world, SimCommand command)
    {
        if (world.Players.SeatOf(command) is not { Away: false }) return false;
        if (command is CloseTradeWindow) return true;
        if (command is TradeConfirm confirm && confirm.Characters is not { Count: > 0 and <= 32 }) return false;
        var system = world.Systems.OfType<SlaverSystem>().FirstOrDefault();
        if (system == null || !system.TradingEnabled) return false;
        var open = command as SlaveTradeOrder;
        var view = system._windows.GetValueOrDefault(command.Seat);
        if (open == null && view == null) return false;
        var actor = open?.Player ?? view!.Player;
        var trader = open?.Slaver ?? view!.Slaver;
        var table = world.Characters;
        if (!Peer.Owns(world, command, actor) || !table.TryResolveNext(actor, out int a)
            || table.Cold(a) is not { Medical.Incapacitated: false } buyer || PlayerSlave(buyer)
            || !table.TryResolveNext(trader, out int t) || table.Cold(t) is not { IsPlayer: false, Medical.Incapacitated: false, IsImprisoned: false } npc
            || Distance(world, a, t) > system.TradeRange) return false;
        if (IsTradeBoss(npc.RecordId)) return true;
        var rel = system.Relations;
        return rel.Contains(npc.Faction) && (npc.Faction == rel.IndexOf(SlaveTraders)
            || rel.Factions[npc.Faction].Name.Contains("Slave", StringComparison.OrdinalIgnoreCase))
            && world.Systems.OfType<Simulation.Dialogue.DialogueSystem>().FirstOrDefault()?.Trades(world,t) == true;
    }

    bool TradingEnabled => settings.Enabled && settings.TradeWindow;
    float TradeRange => settings.TradeRadius;

    void RemoteTrade(World world, SimCommand command)
    {
        if (!CanTrade(world, command)) return;
        var seat = command.Seat;
        if (command is CloseTradeWindow) { _windows.Remove(seat); return; }
        var previous = Trade;
        try
        {
            Trade = _windows.GetValueOrDefault(seat);
            if (command is SlaveTradeOrder open) OpenTrade(world, open);
            else if (command is TradeConfirm confirm && Trade is { } view)
            {
                if (view.Selling && confirm.Characters.Any(id => !Peer.Owns(world, command, id))) return;
                OpenTrade(world, new SlaveTradeOrder(view.Player, view.Slaver, view.Selling) { Seat = seat, Tick = world.Tick });
                if (Trade is { } current && confirm.Characters.All(id =>
                    view.Rows.Any(old => old.Character == id && current.Rows.Any(row => row.Character == id && row.Price == old.Price))))
                    Confirm(world, confirm);
                else world.Post("Trade offer changed. Please select again.");
            }
            else if (command is BuyKitOrder kit) BuyKit(world, kit);
            if (Trade != null) _windows[seat] = Trade;
        }
        finally { Trade = previous; }
    }
    object? ISnapshotSource.Publish(World world)
    {
        if (world.Players.Seats.Count < 2) return null;
        var rows = new List<LedgerRow>();
        foreach (var (id, value) in Shown)
            if (world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { } actor && PlayerSlave(actor))
            {
                rows.Add(new(id, actor.Faction, value));
                if (rows.Count >= 512) break;
            }
        var windows = _windows.Where(k => world.Players.Seats.Any(s => s.Id == k.Key && !s.Away))
            .Take(16).Select(k => new Window(k.Key, k.Value with { Money = 0, Rows = k.Value.Rows.Take(32).ToArray() })).ToArray();
        return new Ledger(rows.ToArray(), windows);
    }

    static bool Allowed(World world, SimCommand command)
    {
        var table = world.Characters;
        var owner = command is EnslaveOrder e ? e.Owner : ((SlaveOrder)command).Owner;
        var target = command is EnslaveOrder h ? h.Target : ((SlaveOrder)command).Slave;
        if (!Peer.Owns(world, command, owner) || !table.TryResolveNext(owner, out int o)
            || table.Cold(o) is not { Medical.Incapacitated: false } actor || PlayerSlave(actor)
            || !table.TryResolveNext(target, out int t) || table.Cold(t) is not { Medical.Dead: false } other
            || Distance(world, o, t) > ActReach) return false;
        if (command is EnslaveOrder or SlaveOrder { Act: SlaveAct.Reprogram })
            return (command is EnslaveOrder || other.Medical.Incapacitated) && !other.IsPlayer && world.Players.Of(other.Faction) == null && (other.CarriedBy.IsNone || other.CarriedBy == owner);
        return command is SlaveOrder action && Enum.IsDefined(action.Act) && action.Act != SlaveAct.Reprogram
            && other.Faction == actor.Faction && PlayerSlave(other) && Peer.Owns(world, command, target);
    }

    internal static void Network(ModContext context)
    {
        context.RegisterSnapshotExtra<Ledger>("ledger-v1", new ViewCodec<Ledger>());
        context.RegisterCommand<EnslaveOrder>("take-v1", new RequestCodec<EnslaveOrder>((e,t) =>
            new EnslaveOrder(e.Owner,e.Target) { Tick = t }), Allowed);
        context.RegisterCommand<SlaveOrder>("manage-v1", new RequestCodec<SlaveOrder>((e,t) =>
            new SlaveOrder(e.Owner,e.Slave,e.Act) { Tick = t }), Allowed);
        context.RegisterCommand<SlaveTradeOrder>("open-v1", new RequestCodec<SlaveTradeOrder>((o,t) =>
            new SlaveTradeOrder(o.Player,o.Slaver,o.Selling) { Tick = t }), CanTrade);
        context.RegisterCommand<TradeConfirm>("confirm-v1", new RequestCodec<TradeConfirm>((o,t) =>
            new TradeConfirm(o.Characters) { Tick = t }), CanTrade);
        context.RegisterCommand<BuyKitOrder>("kit-v1", new RequestCodec<BuyKitOrder>((_,t) =>
            new BuyKitOrder { Tick = t }), CanTrade);
        context.RegisterCommand<CloseTradeWindow>("close-v1", new RequestCodec<CloseTradeWindow>((_,t) =>
            new CloseTradeWindow { Tick = t }), CanTrade);
        context.AddFrame(frame =>
        {
            Replica = Peer.Replica(frame);
            if (!Replica) return;
            var seat = frame.Snapshot.Viewer;
            Trade = frame.Snapshot.Extra<Ledger>()?.Windows.FirstOrDefault(x => x.Seat == seat.SeatId)?.View is { } window
                ? window with { Money = seat.Money } : null;
            Shown = (frame.Snapshot.Extra<Ledger>()?.LedgerRows ?? []).Where(x => x.Faction == frame.Snapshot.Viewer.Faction)
                .ToDictionary(x => x.Id, x => x.Submission);
        });
        context.AddConsoleCommand("slaver-status", "slaver-status", "Show your faction's managed characters.", c =>
            $"Managed={Shown.Count} " + string.Join(", ", Shown.Take(10).Select(p => $"{p.Key}={p.Value:0.0}")));
    }
}
