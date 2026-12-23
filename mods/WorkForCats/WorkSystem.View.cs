using Meitou.Simulation.Player;
using Meitou.Modding;
using Meitou.PortNetwork;
using System.Globalization;
using Meitou.Simulation;
using static Meitou.WorkForCats.WorkForCatsMod;

namespace Meitou.WorkForCats;

/// <summary>
/// What the employment window shows for the inspected workplace and the first selected player character: the building, its employer, why it
/// offers no job (null: it does), the worker, the skill and level, the hourly rate, and whether the worker is employed here.
/// </summary>
internal sealed record EmploymentView(string Site, string Building, string Employer, string? Refusal, CharacterId Worker, string? WorkerName,
    string Skill, int Level, float Rate, bool EmployedHere, string Status);

internal sealed partial class WorkSystem
{
    volatile EmploymentView? _view;

    /// <summary>
    /// The window's view, rebuilt every <see cref="Cadence"/> ticks; safe to read from the interface thread. Null: no workplace is inspected.
    /// </summary>
    public EmploymentView? View => _view;

    sealed record Offer(int Seat, EmploymentView Job);
    sealed record Offers(Offer[] Rows);
    Offers? _offers;
    static EmploymentView? s_remote;
    static bool s_replica;
    internal static EmploymentView? Current => s_replica ? s_remote : Running?.View;

    static bool Allowed(World world, SimCommand command) => command switch
    {
        HireOrder h => h.Site is { Length: > 0 and <= 512 } && Peer.Owns(world, h, h.Actor)
            && world.Players.SeatOf(h)?.InspectedBuilding == h.Site,
        QuitOrder q => Peer.Owns(world, q, q.Actor),
        _ => false
    };

    internal static void Network(ModContext context)
    {
        context.RegisterSnapshotExtra<Offers>("jobs-v1", new ViewCodec<Offers>());
        context.RegisterCommand<HireOrder>("hire-v1", new RequestCodec<HireOrder>((h,t) =>
            new HireOrder(h.Actor, h.Site) { Tick = t }), Allowed);
        context.RegisterCommand<QuitOrder>("quit-v1", new RequestCodec<QuitOrder>((q,t) =>
            new QuitOrder(q.Actor) { Tick = t }), Allowed);
        context.AddFrame(frame =>
        {
            s_replica = Peer.Replica(frame);
            s_remote = s_replica ? frame.Snapshot.Extra<Offers>()?.Rows.FirstOrDefault(x =>
                x.Seat == frame.Snapshot.Viewer.SeatId)?.Job : null;
        });
        context.AddConsoleCommand("work-cats", "work-cats [hire|quit]", "Inspect a workplace or change the selected worker's job.", c =>
        {
            if (c.Selected.Count == 0) return "Select a worker.";
            var id = c.Selected[0];
            var job = Current;
            if (c.Arguments.LastOrDefault() == "quit") c.Enqueue(new QuitOrder(id) { Tick = c.Tick });
            if (c.Arguments.LastOrDefault() == "hire" && job is { Refusal: null } && id == job.Worker)
                c.Enqueue(new HireOrder(id, job.Site) { Tick = c.Tick });
            return job?.ToString() ?? "Inspect a workplace.";
        });
    }

    object? ISnapshotSource.Publish(World world) => _offers;

    void Publish(World world)
    {
        _view = Inspect(world, world.Player.Seat);
        _offers = world.Players.Seats.Count > 1 ? new Offers(world.Players.Seats
            .Where(s => s.Id != 0 && !s.Away && s.InspectedBuilding != null).Take(64)
            .Select(s => Inspect(world, s) is { } job ? new Offer(s.Id, job) : null).OfType<Offer>().ToArray()) : null;
    }

    EmploymentView? Inspect(World world, PlayerSeat seat)
    {
        var lookup = Find(world, seat.InspectedBuilding, Worker(world, seat)?.Item1 ?? CharacterId.None);
        return lookup.Place is { } place ? ViewOf(world, place, lookup.Refusal, seat) : null;
    }

    EmploymentView ViewOf(World world, Workplace place, string? refusal, PlayerSeat seat)
    {
        string employer = place.Own ? "You" : _data.Relations.Contains(place.Owner) ? _data.Relations.Factions[place.Owner].Name : "Nobody";
        string skill = SkillName(place.Stat.ToString());
        if (Worker(world, seat) is not { } worker)
            return new EmploymentView(place.Key, place.Name, employer, refusal, CharacterId.None, null, skill, 0, 0, false, "");

        var (id, slot, cold) = worker;
        bool here = JobSite(cold) == place.Key;
        int level = (int)(cold.Stats?[place.Stat] ?? 0);
        string status = here ? StatusOf(world, slot, cold) : "";
        return new EmploymentView(place.Key, place.Name, employer, refusal, id, cold.Name, skill, level, RateOf(cold, place), here, status);
    }

    /// <summary>
    /// The first selected living player character.
    /// </summary>
    static (CharacterId, int, CharacterCold)? Worker(World world, PlayerSeat seat)
    {
        var table = world.Characters;
        foreach (var id in seat.Selection)
        {
            if (table.TryResolveNext(id, out int slot) && table.Cold(slot) is { IsPlayer: true, Medical.Dead: false } cold) return (id, slot, cold);
        }

        return null;
    }

    /// <summary>
    /// The original's rate line suffix for the employed worker: <c> | m/60 min</c> worked of the hour, and <c> (waiting)</c> while not working.
    /// </summary>
    string StatusOf(World world, int slot, CharacterCold cold)
    {
        var e = _employees.GetValueOrDefault(world.Characters.IdOf(slot));
        int minutes = e is null ? 0 : (int)(e.Hours * 60);
        bool working = e is not null && Working(world, slot, cold, e) is not null;
        string text = string.Create(CultureInfo.InvariantCulture, $" | {minutes}") + Captions.Of(Captions.OfHour);
        return working ? text : text + Captions.Of(Captions.Waiting);
    }

    /// <summary>
    /// "SmithingWeapon" as "Smithing weapon".
    /// </summary>
    static string SkillName(string name)
    {
        var text = new System.Text.StringBuilder();
        foreach (char c in name)
        {
            if (char.IsUpper(c) && text.Length > 0) text.Append(' ').Append(char.ToLowerInvariant(c));
            else text.Append(c);
        }

        return text.ToString();
    }
}
