using System.Numerics;
using Meitou.Modding;
using Meitou.PortNetwork;
using Meitou.Simulation;

namespace Meitou.Mercenarie;

sealed partial class GuildSystem : ISnapshotSource
{
    static volatile GuildView? s_remote;
    static Simulation.Population.PopulationData? s_population;

    internal static Vector2? RemoteSite(int index) =>
        s_replica && s_population is { } data && (uint)index < (uint)data.Sites.Count
            ? new Vector2(data.Sites[index].Position.X, data.Sites[index].Position.Z) : null;
    static volatile bool s_replica;
    internal static GuildView? Current => s_replica ? s_remote : Running?.View;

    // Guild funds and contracts belong to the shared player faction only.
    object? ISnapshotSource.Publish(World world) =>
        world.Players.Seats.Count > 1 && world.Players.Seats.All(s => s.Faction.Index == world.Player.Faction)
            ? View : null;

    internal static string Key(Contract c) =>
        FormattableString.Invariant($"{(int)c.Kind}/{c.From}/{c.To}/{c.Deadline}/{c.Reward}/{c.Group}/{c.Tag}");

    static bool Allowed(World world, SimCommand command)
    {
        if (world.Players.SeatOf(command) is not { Away: false } seat || seat.Faction.Index != world.Player.Faction ||
            world.Players.Seats.Any(s => s.Faction.Index != world.Player.Faction)) return false;
        var guild = world.Systems.OfType<GuildSystem>().FirstOrDefault();
        if (guild is null) return false;
        if (command is CancelContract cancel)
            return (uint)cancel.Index < (uint)guild._state.Active.Count &&
                cancel.ContractKey == Key(guild._state.Active[cancel.Index]);
        var (player, giver) = command switch
        {
            NegotiateOffer n when n.Percent is >= -20 and <= 25 => (n.Player, n.Bartender),
            AskBoard a => (a.Player, a.Bartender),
            AcceptOffer a => (a.Player, a.Bartender),
            ReportToBartender r => (r.Player, r.Bartender),
            _ => (CharacterId.None, CharacterId.None)
        };
        if (!Peer.Owns(world, command, player) || world.Characters.Cold(player.Slot) is not { Medical.Incapacitated: false }
            || guild.Giver(world, giver, command is ReportToBartender) is not { } npc || npc.Cold.Medical is not { Incapacitated: false }
            || Vector3.DistanceSquared(world.Characters.Next[player.Slot].Position, npc.At) > 250 * 250) return false;
        if (command is AskBoard or ReportToBartender) return true;
        int index = command is AcceptOffer offer ? offer.Index : ((NegotiateOffer)command).Index;
        return guild._board is { } board && (uint)index < (uint)board.Count && board[index].From == npc.Site &&
            Key(board[index]) == (command is AcceptOffer a1 ? a1.OfferKey : ((NegotiateOffer)command).OfferKey);
    }

    internal static void Network(ModContext context)
    {
        context.AddFrame(frame =>
        {
            s_replica = Peer.Replica(frame);
            s_remote = s_replica ? frame.Snapshot.Extra<GuildView>() : null;
            s_population = s_replica ? context.Population : null;
        });
        context.RegisterSnapshotExtra<GuildView>("guild-v1", new ViewCodec<GuildView>());
        context.RegisterCommand<CancelContract>("cancel-v1", new RequestCodec<CancelContract>((a,t) =>
            new CancelContract(a.Index) { ContractKey = a.ContractKey, Tick = t }), Allowed);
        context.RegisterCommand<AskBoard>("board-v1", new RequestCodec<AskBoard>((a,t) =>
            new AskBoard(a.Bartender, a.Player) { Tick = t }), Allowed);
        context.RegisterCommand<AcceptOffer>("accept-v1", new RequestCodec<AcceptOffer>((a,t) =>
            new AcceptOffer(a.Index, a.Bartender, a.Player) { OfferKey = a.OfferKey, Tick = t }), Allowed);
        context.RegisterCommand<ReportToBartender>("report-v1", new RequestCodec<ReportToBartender>((a,t) =>
            new ReportToBartender(a.Bartender, a.Player) { Tick = t }), Allowed);
        context.RegisterCommand<NegotiateOffer>("negotiate-v1", new RequestCodec<NegotiateOffer>((a,t) =>
            new NegotiateOffer(a.Index, a.Percent) { OfferKey = a.OfferKey, Player = a.Player, Bartender = a.Bartender, Tick = t }), Allowed);
    }
}
