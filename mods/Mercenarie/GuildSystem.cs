using System.Numerics;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace Meitou.Mercenarie;

/// <summary>The player asks a bartender (or a Guild House client) for a contract: the board of that town is drawn and shown.</summary>
public sealed record AskBoard(CharacterId Bartender, CharacterId Player) : SimCommand;

/// <summary>The player accepts the board's offer <paramref name="Index"/>.</summary>
public sealed record AcceptOffer(int Index, CharacterId Bartender, CharacterId Player) : SimCommand
{
    public string? OfferKey { get; init; }
}

/// <summary>The player proposes <paramref name="Percent"/> on the board's offer <paramref name="Index"/> (from guild level 2).</summary>
public sealed record NegotiateOffer(int Index, int Percent) : SimCommand
{
    public CharacterId Player { get; init; }
    public CharacterId Bartender { get; init; }
    public string? OfferKey { get; init; }
}

/// <summary>The player tells a bartender a letter is delivered or a bounty is done.</summary>
public sealed record ReportToBartender(CharacterId Bartender, CharacterId Player) : SimCommand;

/// <summary>The player cancels the accepted contract <paramref name="Index"/> (a reputation loss).</summary>
public sealed record CancelContract(int Index) : SimCommand
{
    public string? ContractKey { get; init; }
}

/// <summary>The player defines (or, with <paramref name="Abandon"/>, abandons) the building <paramref name="Building"/> as a Guild House.</summary>
public sealed record DefineGuildHouse(string Building, bool Abandon) : SimCommand;

/// <summary>The player trades whole blocks of 10000 Cats for Guild XP.</summary>
public sealed record ExchangeCats(int Blocks) : SimCommand;

/// <summary>A negotiation's state for the window: the offer, the demand, the client's answer and the attempts used (of two).</summary>
sealed record NegotiationView(int Index, int Percent, int Offered, string Answer, int Attempts);

/// <summary>
/// What the window shows: the guild, the open board (null none), the accepted contracts, the houses, a negotiation, the game hours (the
/// board's next draw is the next day's), the lease the selected building offers (null none) and the squads whose template is a bar's.
/// </summary>
sealed record GuildView(int RewardPercent, int Day, int Level, int Xp, int Prestige, IReadOnlyList<Contract>? Board, string BoardTown, IReadOnlyList<Contract> Active,
    IReadOnlyList<ClosedContract> History, IReadOnlyList<(string Town, int Rep)> Reputation, IReadOnlyList<GuildHouse> Houses,
    NegotiationView? Negotiation, HashSet<CharacterId> Clients, IReadOnlyList<Lease> Leases, double Hours, RentOffer? Rent,
    HashSet<int> BarSquads, long Funds, int Salaried, long Weekly, int Payday, long Paid);

/// <summary>
/// The guild (the original's contract board and guild progress): boards drawn per town and day, accepted contracts watched in the serial step,
/// pay, XP and town reputation, negotiation, Guild Houses with walk-in clients. Serial phases only; its inputs also run in the paused interface
/// step (the lease commands, and a building selected while paused publishes its lease offer).
/// </summary>
sealed partial class GuildSystem(ModContext context, GuildSettings settings, PopulationData population, PopulationSystem? spawner)
    : IPausedCommandHandler, IModSaveData, IStateHashed
{
    const float UnitsPerKm = 1000;

    GuildState _state = new();
    List<Contract>? _board;
    string _boardTown = "";
    int _day;
    NegotiationView? _negotiation;
    bool _tagsSynced;
    readonly Dictionary<string, bool> _barTemplates = new(StringComparer.Ordinal);

    internal readonly StorageDisplays Displays = new();
    internal static volatile GuildSystem? Running;
    internal volatile GuildView? View;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        Running = this;
        _day = (int)Math.Floor(world.GameHours / 24);
        if (!_tagsSynced) SyncSpawns(world);

        foreach (var command in commands)
        {
            if (command.Seat != 0 && command is AskBoard or AcceptOffer or ReportToBartender or NegotiateOffer or CancelContract && !Allowed(world, command)) continue;
            Handle(world, command);
        }

        if (commands.Count > 0 || View is null) Publish(world);
    }

    void Handle(World world, SimCommand command)
    {
        switch (command)
        {
            case AskBoard ask: Ask(world, ask); break;
            case AcceptOffer accept: Accept(world, accept); break;
            case NegotiateOffer n: Negotiate(world, n); break;
            case ReportToBartender report: Report(world, report); break;
            case CancelContract cancel: Cancel(world, cancel.Index); break;
            case DefineGuildHouse house: DefineHouse(world, house); break;
            case ExchangeCats exchange: Exchange(world, exchange.Blocks); break;
            case LeaseBuilding lease when EstateAvailable: Lease(world, lease); break;
            case BuyOutLease buy: BuyOut(world, buy); break;
        }
    }

    public void SlowWorld(World world)
    {
        if (!world.Beat(20, 7)) return;
        Displays.Capture(world);

        foreach (var c in _state.Active.ToList()) Watch(world, c);
        HouseClients(world);
        Payroll(world);
        if (_state.RentDay != _day && EstateAvailable)
        {
            _state.RentDay = _day;
            Rents(world);
        }

        Publish(world);
    }

    int _salaried;
    long _weekly;

    void Payroll(World world)
    {
        string name = settings.PayrollSquad.Trim();
        var squads = Meitou.Simulation.Factions.SquadManagement.PlayerSquads(world)
            .Where(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
        _salaried = name.Length == 0 || squads.Count != 1 || settings.DailyWage <= 0 ? 0 :
            squads[0].Members.Count(id => world.Characters.TryResolveNext(id, out int slot)
                && world.Characters.Cold(slot) is { Medical.Dead: false, Fighter.IsAnimal: false });
        _weekly = 7L * settings.DailyWage * _salaried;
        if (_weekly <= 0 || _state.PayrollSquad != name || _state.NextPayDay < 0)
        {
            _state.NextPayDay = _weekly > 0 ? _day + 7 : -1;
            _state.PayrollSquad = name;
            return;
        }
        if (_day < _state.NextPayDay || world.Player.Money < _weekly) return;
        world.Player.Money -= _weekly;
        _state.Paid += _weekly;
        _state.NextPayDay = _day + 7;
        world.Post($"Guild payroll paid {_weekly} Cats to {name}.");
    }

    void Publish(World world) => View = new GuildView(settings.RewardPercent, _day, _state.Level, _state.Xp, _state.Prestige, _board is null ? null : [.. _board], _boardTown,
        [.. _state.Active.Select(c => MapSnapshot(world, c))], [.. _state.History], [.. _state.Reputation.Select(kv => (kv.Key, kv.Value))], [.. _state.Houses], _negotiation,
        [.. ClientIds(world)], [.. _state.Leases], world.GameHours, Offer(world), [.. BarSquads(world)], world.Player.Money,
        _salaried, _weekly, _state.NextPayDay, _state.Paid);

    /// <summary>Site <paramref name="site"/>'s ground position (X, Z); the sites never change after the load, so any thread may ask.</summary>
    internal Vector2 SiteXz(int site) => new(population.Sites[site].Position.X, population.Sites[site].Position.Z);

    Contract MapSnapshot(World world, Contract c)
    {
        if (c.Kind != ContractKind.Bounty || c.Stage == 3) return c;
        if (world.Squads.Find(c.Squad) is { } squad)
            foreach (var member in squad.Members)
                if (!Down(world, member) && world.Characters.TryResolveNext(member, out int slot))
                    return c with { WantedPosition = Flat(world.Characters.Next[slot].Position) };

        return world.Platoons.FindByTag(context.Id, c.Tag) is { } p ? c with { WantedPosition = p.Position } : c;
    }

    #region Towns and bartenders

    /// <summary>
    /// A bartender's name (the original's test, <c>FUN_180074380</c>): it holds "bartender", "bar tender", "barman", "barkeeper" or "bar keeper".
    /// </summary>
    static bool IsBartenderName(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("barmaid") || n.Contains("barwoman") || n.Contains("bartender") || n.Contains("bar tender") || n.Contains("barman") || n.Contains("barkeeper") || n.Contains("bar keeper");
    }

    /// <summary>
    /// A bartender's name as shown, or its record's English name: a translation renames the record (es_ES "Barman" is "Camarero").
    /// </summary>
    internal static bool IsBartenderName(string shown, GameRecord? record) =>
        IsBartenderName(shown) || record is not null && IsBartenderName(record.BaseName);

    /// <summary>A bartender (the original's test): the name says so, or the squad's template is a bar's.</summary>
    bool IsBartender(World world, CharacterCold c) =>
        IsBartenderName(c.Name, population.Db.Find(c.RecordId)) || world.Squads.Find(c.SquadId) is { } s && IsBarTemplate(s.TemplateId);

    /// <summary>
    /// A squad template the original takes for a bar's: its name, as shown or in English, holds "big bar" or "small bar". Remembered per template
    /// (serial phases only).
    /// </summary>
    bool IsBarTemplate(string templateId)
    {
        if (_barTemplates.TryGetValue(templateId, out bool bar)) return bar;

        bar = population.Db.Find(templateId) is { } r && (IsBarName(r.Name) || IsBarName(r.BaseName));
        _barTemplates[templateId] = bar;
        return bar;
    }

    static bool IsBarName(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("big bar") || n.Contains("small bar");
    }

    /// <summary>The squads whose template is a bar's, for the window's replies (the snapshot holds no squad templates).</summary>
    IReadOnlySet<int> BarSquads(World world) => world.Squads.All.Where(s => IsBarTemplate(s.TemplateId)).Select(s => s.Id).ToHashSet();

    /// <summary>A bartender, or the client waiting in a Guild House, with its town site.</summary>
    (int Site, CharacterCold Cold, Vector3 At)? Giver(World world, CharacterId id, bool mail = false)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(id, out int s) || table.Cold(s) is not { IsPlayer: false } c) return null;
        var at = table.Next[s].Position;
        int site = population.TownAt(at);
        // Occupied towns can lose the bar. Only a destination trader may receive mail.
        if (!IsBartender(world, c) && !IsHouseClient(world, c) &&
            !(mail && _state.Active.Any(a => a.Kind == ContractKind.Mail && a.To == site) &&
              world.Systems.OfType<Simulation.Dialogue.DialogueSystem>().Any(t => t.Trades(world, s)))) return null;
        return site < 0 ? null : (site, c, at);
    }

    static bool IsTown(TownSite s) => s.Town.Type == TownType.Town;

    float Km(int a, int b)
    {
        var (p, q) = (population.Sites[a].Position, population.Sites[b].Position);
        return Vector2.Distance(new(p.X, p.Z), new(q.X, q.Z)) / UnitsPerKm;
    }

    #endregion

    #region Saving

    public void Write(Stream stream) => stream.Write(_state.Serialize());

    public void Read(Stream stream)
    {
        try
        {
            _state = GuildState.Deserialize(stream);
        }
        catch (System.Text.Json.JsonException e)
        {
            context.Log($"the saved guild could not be read, starting a new one: {e.Message}");
            _state = new GuildState();
        }
    }

    /// <summary>
    /// Once per world, before its first command: the spawn counter goes past the number of every group this mod tagged. A save of a build that
    /// could not write the guild (README "Missing") holds an older guild or none while the world kept the groups tagged since, so a new tag could
    /// repeat an old one and <c>FindByTag</c> would bind the new contract to the old group. A no-op for a save the guild was written with.
    /// </summary>
    void SyncSpawns(World world)
    {
        _tagsSynced = true;
        ulong before = _state.Spawns;
        foreach (var platoon in world.Platoons.All)
        {
            if (platoon.ModTags.TryGetValue(context.Id, out string? tag) && ulong.TryParse(tag[(tag.LastIndexOf('-') + 1)..], out ulong n))
                _state.Spawns = Math.Max(_state.Spawns, n);
        }

        if (_state.Spawns == before) return;

        string why = "the saved guild is older than the world's tagged groups (a save that could not write it)";
        context.Log($"{why}: spawns {before} -> {_state.Spawns}");
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_state.Xp);
        hasher.Add(_state.NextPayDay);
        hasher.Add(_state.Paid);
        hasher.Add(_state.Active.Count);
        hasher.Add(_state.Spawns);
        hasher.Add(_state.Houses.Count);
        hasher.Add(_state.Leases.Count);
    }

    #endregion
}
