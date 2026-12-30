using System.Collections.Frozen;
using System.Text;
using Meitou.Data;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;

namespace Meitou.SquadAutonomy;

/// <summary>
/// A squad's plan as the system keeps it (the name finds the squad again after a load). Defaults are the original's: no packages, work
/// hours 0 to 24, the combat switches', the rest rules' and the labour priorities' defaults, and the gate rules (Stay Inside Gate, Close Gate)
/// off.
/// </summary>
sealed record Plan(string SquadName, IReadOnlyList<PlannedPackage> Packages, string? Rest, int StartHour, int EndHour,
    CombatSwitches Switches = CombatSwitches.Default, RestRules? Resting = null, LabourPriorities? Labouring = null,
    SquadConduct Gate = SquadConduct.None)
{
    /// <summary>The rest rules (the original's defaults when none were set).</summary>
    public RestRules Rules => Resting ?? RestRules.Default;

    /// <summary>The labour priorities (the original's defaults when none were set).</summary>
    public LabourPriorities Labour => Labouring ?? LabourPriorities.Default;

    /// <summary>
    /// The original's StartWorkTime and EndWorkTime defaults.
    /// </summary>
    public const int DefaultStart = 0, DefaultEnd = 24;

    /// <summary>
    /// A new squad's plan.
    /// </summary>
    public static Plan Default(string name) => new(name, [], null, DefaultStart, DefaultEnd);
}

/// <summary>
/// One player squad as the window shows it: its home and work buildings' names, and whether a package of its plan has the labour goal (the
/// original shows the Labour options only then).
/// </summary>
sealed record SquadRow(int Id, string Name, bool Autonomous, string? Package, string Home, string Work, bool Labours, Plan? Plan, Guid Revision = default, bool PrivatePlan = false);

/// <summary>
/// What the window shows: the squads, the hour, and the building the HUD inspects (its name; null: none).
/// </summary>
sealed record AutonomyView(IReadOnlyList<SquadRow> Squads, int Hour, string? Inspected);

/// <summary>
/// Keeps the squads' plans (saved with the world), puts an autonomous squad's packages on its board by priority (<c>SetSquadPackages</c>; outside
/// the work hours the rest package instead, when one is set), sets its gate rules (<c>SetSquadConduct</c>), turns the inspected building into a
/// home or work key (<c>SetSquadHome</c>, <c>SetSquadWork</c>), and publishes the window's view and the filters' member table every 30th tick:
/// the desire filter (<see cref="AutonomyDesire"/>, registered with the chooser), the bed filter and the job score filter
/// (<see cref="AutonomyChoices"/>). Messages go through the mod's catalogues (<paramref name="tr"/>).
/// </summary>
sealed class AutonomySystem(string modId, PopulationData population, GameDatabase data, Action<SimCommand> enqueue, Func<string, string> tr)
    : ISnapshotSource, IChooserOwner, IWorldReady, IModSaveData, IBedFilter, IJobScoreFilter
{
    /// <summary>
    /// The save format: 5 adds paid beds, the labour priorities and the gate rules, 4 the rest rules, 3 the combat switches, 2 holds the package
    /// list with priorities (1: one work package).
    /// </summary>
    const int Version = 5;

    /// <summary>
    /// Ticks before a package change that did not show is sent again.
    /// </summary>
    const int ResendTicks = 300;

    /// <summary>
    /// The plans by squad id.
    /// </summary>
    readonly Dictionary<int, Plan> _plans = [];

    /// <summary>
    /// The tick a package change was last sent, by squad id.
    /// </summary>
    readonly Dictionary<int, long> _sentAt = [];

    /// <summary>
    /// The window's orders since the last slow step.
    /// </summary>
    readonly List<SimCommand> _orders = [];

    /// <summary>
    /// What the score hooks read of each member.
    /// </summary>
    readonly MemberStates _states = new();

    /// <summary>
    /// Set by a load: the plans follow their squads by name at the next step.
    /// </summary>
    bool _rebind;

    public string ModId => modId;

    /// <summary>
    /// The window's view; null before the first publish.
    /// </summary>
    readonly Dictionary<int, Guid> _revisions = [];
    public volatile AutonomyView? View;
    object? ISnapshotSource.Publish(World world) =>
        world.Players.Seats.Count < 2 ? null :
        world.Players.Mode == Simulation.Player.PlayerMode.SharedCoop ? View :
        new AutonomyView(world.Players.Factions.SelectMany(f => SquadManagement.PlayerSquads(world, f))
            .Select(s => new SquadRow(s.Id, "", s.Autonomous, null, "", "", false, null, _revisions.GetValueOrDefault(s.Id), _plans.ContainsKey(s.Id))).ToArray(), Hour(world), null);

    // Native orders are evaluated against the issuing seat's faction.
    void Send(World world, Squad squad, SimCommand order)
    {
        if (world.Players.Seats.Count < 2) { enqueue(order); return; }
        foreach (var seat in world.Players.Seats)
            if (!seat.Away && seat.Faction.Index == squad.Faction && seat.Faction.Roles.MayControl(squad.Id, seat.MemberKey))
            {
                world.Commands.Enqueue(order with { Seat = seat.Id });
                return;
            }
    }

    /// <summary>
    /// The members of autonomous squads with a plan, for the desire filter; null before the first schedule.
    /// </summary>
    volatile FrozenDictionary<CharacterId, MemberRule>? _members;

    /// <summary>
    /// The bed and labour answers, on the member table.
    /// </summary>
    AutonomyChoices? _choices;

    AutonomyChoices Choices => _choices ??= new(() => _members, new WorkplaceStats(population.Db));

    internal bool Working(CharacterId id) => _members?.TryGetValue(id, out var rule) == true && !rule.OffWork;

    public void Register(ChooserRegistry chooser) => chooser.DesireFilter(new AutonomyDesire(() => _members));

    public bool Allows(World world, in BedAsk ask) => Choices.Allows(world, ask);

    public float Score(World world, in JobScoreAsk ask) => Choices.Score(ask);

    public void Ready(World world, bool fromSave)
    {
        if (_rebind) Rebind(world);
        Choices.Beds = world.Systems.OfType<BedSystem>().FirstOrDefault();
        _members = Members(world);
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is SquadPlanOrder or SquadHomeOrder or AutonomySwitchOrder) _orders.Add(command);
        }
    }

    public void SlowWorld(World world)
    {
        if (_rebind) Rebind(world);
        bool changed = _orders.Count > 0;
        foreach (var order in _orders) Apply(world, order);
        _orders.Clear();

        if (!changed && world.Tick % 30 != 0) return;

        Schedule(world);
        if (world.Tick % 30 == 0) Shop(world);
        _members = Members(world);
        View = Publish(world);
    }

    void Shop(World world)
    {
        var settings = SquadAutonomyMod.Settings;
        if ((!settings.AutoShop || string.IsNullOrWhiteSpace(settings.ShoppingList)) &&
            (!settings.AutoSell || string.IsNullOrWhiteSpace(settings.SellList))) return;
        var trading = world.Systems.OfType<Meitou.Simulation.Trading.TradeSystem>().FirstOrDefault();
        if (trading is null) return;

        // Shared wallets must not spend the same reserve twice in one tick.
        var seats = world.Players.Seats;
        HashSet<int>? used = null;
        for (int i = 0; i < seats.Count; i++)
        {
            var seat = seats[(int)((world.Tick / 30 + i) % seats.Count)];
            if (seat.Away || used?.Contains(seat.Faction.Index) == true ||
                trading.PublishTrade(world, seat) is not { } trade ||
                !world.Characters.TryResolveNext(trade.Trader, out int trader) ||
                world.Characters.Cold(trader) is not { IsPlayer: false } seller || seller.Faction == seat.Faction.Index) continue;
            var party = world.Squads.All.FirstOrDefault(squad => squad.Faction == seat.Faction.Index &&
                squad.Autonomous && squad.AutonomyOwner == modId && squad.Members.Contains(trade.Customer));
            if (party is null || (seat.Id != 0 && !seat.Faction.Roles.MayControl(party.Id, seat.MemberKey))) continue;
            if (ShopOrder(world, trade, party) is not { } order) continue;
            if (seats.Count == 1) { enqueue(order); return; }
            world.Commands.Enqueue(order with { Seat = seat.Id });
            (used ??= []).Add(seat.Faction.Index);
        }
    }

    SimCommand? ShopOrder(World world, Meitou.Simulation.Trading.TradeView trade, Squad party)
    {
        var settings = SquadAutonomyMod.Settings;
        const StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
        var buy = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in settings.ShoppingList.Split(';', options))
            buy[key] = buy.GetValueOrDefault(key) + 1;
        if (settings.AutoSell && trade.ShopMoney > 0)
        {
            var sell = settings.SellList.Split(';', options);
            foreach (var item in trade.Goods)
            {
                if (item.Section is not ("main" or "backpack_content") || item.Container || item.Stolen || item.UnitPrice <= 0
                    || item.UnitPrice > trade.ShopMoney || !sell.Any(Matches) || buy.Keys.Any(Matches)) continue;
                return new Meitou.Simulation.Trading.SellItem(item.Token, 1) { Tick = world.Tick + 1, From = trade.Customer };

                bool Matches(string key) => item.Record == key || item.Name.Equals(key, StringComparison.OrdinalIgnoreCase);
            }
        }
        if (!settings.AutoShop) return null;
        int members = settings.PerMember ? Math.Max(1, party.Members.Count(id =>
            world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { IsPlayer: true } member
            && member.Medical?.Dead != true)) : 1;
        foreach (var (wanted, copies) in buy)
        {
            var item = trade.Stock.FirstOrDefault(i => i.Record == wanted || i.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase));
            if (item is null || item.UnitPrice < 0 || item.UnitPrice > trade.PlayerMoney - settings.Reserve) continue;
            if (trade.Goods.Where(i => i.Record == item.Record).Sum(i => i.Quantity) >= (long)Math.Clamp(settings.StockTarget, 1, 100) * members * copies) continue;
            return new Meitou.Simulation.Trading.BuyItem(item.Token, 1) { Tick = world.Tick + 1, Into = trade.Customer };
        }
        return null;
    }

    #region Orders


    // Keep the native leader at the door. Give each follower a claimable flank
    // position before the engine runs its normal guard, rest and combat checks.
    internal static void ExpandGate(World world, Blackboard board, Squad squad)
    {
        if (!squad.Autonomous || squad.Members.Count <= 5 || board.Gate is not { Posts.Count: 4 } gate ||
            board.Home != gate.Building || squad.AssignedHome is null ||
            SquadAutonomyMod.Running is not { } system || !system._plans.TryGetValue(squad.Id, out var plan) ||
            !system.HasGateDuty(plan)) return;

        var posts = new Meitou.Data.World.HomeSpot[squad.Members.Count - 1];
        var direction = gate.Inside ? -gate.Out : gate.Out;
        for (int i = 0; i < posts.Length; i++)
        {
            var post = gate.Posts[i % 4];
            if (i >= 4)
            {
                var shift = direction * (15f * (i / 4));
                float x = post.Position.X + shift.X, z = post.Position.Z + shift.Y;
                post = post with { Position = new(x, world.Walkability.GroundHeight(x, z, post.Position.Y), z) };
            }
            posts[i] = post;
        }
        board.Gate = gate with { Posts = posts };
    }

    bool HasGateDuty(Plan plan) => plan.Packages.Any(p => population.Ai.Package(p.Id)?.Roles.Any(r => r.Any(g => g.Task.Type == TaskType.ManTheGate)) == true);

    // Real labour searches the squad's home town. Anchor an unassigned plan only inside its own outpost.
    void EnsureWorkTown(World world, Squad squad, Plan plan)
    {
        if (squad.AssignedHome is not null || (!Labours(plan) && !GuardsTown(plan)) || !world.Characters.TryResolveNext(squad.Leader, out int slot)) return;

        var pos = world.Characters.Next[slot].Position;
        var town = world.Buildings.Towns.Where(t => t.Owner == squad.Faction)
            .Select(t => (Town: t, Distance: System.Numerics.Vector3.DistanceSquared(t.Position, pos)))
            .Where(x => x.Distance <= x.Town.Radius * x.Town.Radius).OrderBy(x => x.Distance).FirstOrDefault().Town;
        if (town is null) { world.Post($"{squad.Name}: set a home building in your outpost for this assignment."); return; }

        bool gateDuty = HasGateDuty(plan);
        var home = world.Buildings.All.Where(b => b.Complete && b.Owner == squad.Faction && b.Parent is null
            && TownLookup.PlayerTownOf(world, b)?.Number == town.Number
            && (!gateDuty || (data.Find(b.Record) is { } record && Meitou.Data.World.TownBuildings.IsGate(data, record, new()))))
            .OrderBy(b => System.Numerics.Vector3.DistanceSquared(b.Position, pos)).ThenBy(b => b.Id, StringComparer.Ordinal).FirstOrDefault();
        if (home is null) return;
        Send(world, squad, new SetSquadHome(squad.Id, home.Id) { Tick = world.Tick + 1 });
        world.Post($"{squad.Name}: assigned a home in the current outpost for this assignment.");
    }


    /// <summary>
    /// One window order.
    /// </summary>
    void Apply(World world, SimCommand order)
    {
        if (order.Seat != 0 && !SquadNetwork.Allowed(world, order)) return;
        switch (order)
        {
            case SquadPlanOrder plan when world.Squads.Find(plan.SquadId) is { } squad:
                SetPlan(world, squad, plan);
                break;
            case SquadHomeOrder home when world.Squads.Find(home.SquadId) is { } squad:
                Home(world, squad, home.Clear, home.Work, world.Players.SeatOf(home) is { } seat ? seat.InspectedBuilding ?? seat.OpenContainer : null);
                break;
            case AutonomySwitchOrder change when world.Squads.Find(change.SquadId) is { } squad:
                if (change.On && _plans.TryGetValue(squad.Id, out var saved)) EnsureWorkTown(world, squad, saved);
                Send(world, squad, new SetSquadAutonomy(squad.Id, change.On, Owner: modId) { Tick = world.Tick + 1 });
                world.Post(squad.Name + (change.On ? ": Autonomy enable" : ": Autonomy disable"));
                AutonomyLog.Write(LogSeverity.Info, squad.Name + (change.On ? ": Autonomy enable" : ": Autonomy disable"));
                _sentAt.Remove(squad.Id);
                break;
        }
    }

    /// <summary>
    /// Keeps the window's plan for the squad and sends its gate rules when they changed.
    /// </summary>
    void SetPlan(World world, Squad squad, SquadPlanOrder plan)
    {
        var gate = plan.Gate & SquadConduct.All;
        _revisions[squad.Id] = plan.Revision;
        _plans[squad.Id] = new(squad.Name, [.. plan.Packages], plan.Rest, Hour(plan.StartHour), Hour(plan.EndHour), plan.Switches,
            Clamp(plan.Resting), Clamp(plan.Labouring), gate);
        _sentAt.Remove(squad.Id);
        if (squad.Autonomous) EnsureWorkTown(world, squad, _plans[squad.Id]);
        if (squad.Conduct != gate) Send(world, squad, new SetSquadConduct(squad.Id, gate) { Tick = world.Tick + 1 });

        AutonomyLog.Write(LogSeverity.Info, $"{squad.Name}: plan set, {plan.Packages.Count} packages, work {plan.StartHour}-{plan.EndHour}");
    }

    /// <summary>
    /// Labour priorities with every category kept to 0-10.
    /// </summary>
    static LabourPriorities? Clamp(LabourPriorities? labour)
    {
        if (labour is null) return null;

        var values = Enumerable.Range(0, LabourPriorities.Count).Select(i => Math.Clamp(labour.Of((LabourKind)i), 0, LabourPriorities.Max));
        return new([.. values]);
    }

    /// <summary>
    /// An hour of the work-hours sliders (0-24).
    /// </summary>
    static int Hour(int hour) => Math.Clamp(hour, 0, 24);

    /// <summary>
    /// Rest rules with the thresholds kept to 0-100.
    /// </summary>
    static RestRules? Clamp(RestRules? rules) =>
        rules is null ? null : rules with
        {
            RestHealth = Math.Clamp(rules.RestHealth, 0, 100),
            HealedHealth = Math.Clamp(rules.HealedHealth, 0, 100),
        };

    /// <summary>
    /// Sets the squad's home or work building to the inspected building, or clears both, with the original's messages ("Set &lt;squad&gt; home
    /// building: &lt;building&gt;, &lt;town&gt;").
    /// </summary>
    void Home(World world, Squad squad, bool clear, bool work, string? inspected)
    {
        if (clear)
        {
            Send(world, squad, new SetSquadHome(squad.Id, null) { Tick = world.Tick + 1 });
            Send(world, squad, new SetSquadWork(squad.Id, null) { Tick = world.Tick + 1 });
            world.Post(tr("Buildings cleared"));
            return;
        }

        if (string.IsNullOrEmpty(inspected))
        {
            world.Post(tr("No object selected!"));
            return;
        }

        if (HomeKey(world, inspected) is not { } key)
        {
            world.Post(tr("Select a building!"));
            return;
        }

        long tick = world.Tick + 1;
        // The engine resolves a gate post from the home, even when selected as a workplace.
        if (work && world.Fixtures.All.Any(f => f.IsGate && f.Building == inspected))
            Send(world, squad, new SetSquadHome(squad.Id, key) { Tick = tick });
        Send(world, squad, work ? new SetSquadWork(squad.Id, key) { Tick = tick } : new SetSquadHome(squad.Id, key) { Tick = tick });
        world.Post($"{tr("Set")} {squad.Name} {tr(work ? "work building:" : "home building:")} {ReportName(world, key)}");
    }

    #endregion

    #region Schedule

    /// <summary>
    /// The original's off-work test: start equal to end, or the hour outside [start, end) (wrapping past midnight when start is later).
    /// </summary>
    static bool OffWork(Plan plan, int hour)
    {
        if (plan.StartHour == plan.EndHour) return true;
        if (plan.StartHour < plan.EndHour) return hour >= plan.EndHour || hour < plan.StartHour;

        return hour >= plan.EndHour && hour < plan.StartHour;
    }

    /// <summary>
    /// Brings each autonomous squad's board to the packages its plan wants now.
    /// </summary>
    void Schedule(World world)
    {
        int hour = Hour(world);
        foreach (var (id, plan) in _plans.OrderBy(p => p.Key))
        {
            if (world.Squads.Find(id) is not { Autonomous: true } squad) continue;

            var wanted = Wanted(plan, hour);
            if (wanted.Count > 0) Bring(world, squad, wanted);
        }
    }

    /// <summary>
    /// The packages the plan wants at <paramref name="hour"/>, by priority: the rest package off work when one is set, else the plan's.
    /// </summary>
    List<(int Slot, AiPackage Package)> Wanted(Plan plan, int hour)
    {
        IReadOnlyList<PlannedPackage> entries = OffWork(plan, hour) && plan.Rest is not null ? [new PlannedPackage(plan.Rest, 0)] : plan.Packages;
        var wanted = new List<(int Slot, AiPackage Package)>();
        foreach (var entry in entries)
        {
            if (population.Ai.Package(entry.Id) is { } package) wanted.Add((entry.Priority, package));
        }

        return wanted;
    }

    /// <summary>
    /// The board takes the packages by slot (<c>SetSquadPackages</c>, saved with the squad), as the original adds each with
    /// <c>Blackboard::_addPackage(package, priority)</c>; a change that does not show is sent again after <see cref="ResendTicks"/>.
    /// </summary>
    void Bring(World world, Squad squad, List<(int Slot, AiPackage Package)> wanted)
    {
        var packages = wanted
            .Select(p => new SquadPackage(Math.Clamp(p.Slot, 0, SquadPackage.MaxSlot), p.Package.Id))
            .Distinct()
            .ToList();
        if (squad.Ai is { } board && Holds(board, packages)) return;
        if (_sentAt.TryGetValue(squad.Id, out long at) && world.Tick - at < ResendTicks) return;

        Send(world, squad, new SetSquadPackages(squad.Id, packages) { Tick = world.Tick + 1 });
        _sentAt[squad.Id] = world.Tick;
        string sent = string.Join(", ", packages.Select(p => $"{p.PackageId} ({p.Slot})"));
        AutonomyLog.Write(LogSeverity.Info, $"{squad.Name}: packages {sent}");
    }

    /// <summary>
    /// Whether the board runs exactly <paramref name="wanted"/>, by slot and in order.
    /// </summary>
    static bool Holds(Blackboard board, List<SquadPackage> wanted) =>
        board.Replacements is { } held && held.Count == wanted.Count
            && held.Zip(wanted).All(x => x.First.Slot == x.Second.Slot && x.First.Package.Id == x.Second.PackageId);

    /// <summary>
    /// The hour of the day.
    /// </summary>
    static int Hour(World world) => (int)(world.GameHours % 24 + 24) % 24;

    #endregion

    #region Members

    /// <summary>
    /// Each member of an autonomous squad with a plan: its squad's switches and rest rules, whether the hour is off work, whether the leader lies
    /// in a bed or relaxes in town, and its own state (<see cref="MemberStates"/>).
    /// </summary>
    FrozenDictionary<CharacterId, MemberRule> Members(World world)
    {
        int hour = Hour(world);
        var table = world.Characters;
        var rules = new Dictionary<CharacterId, MemberRule>();
        foreach (var (id, plan) in _plans.OrderBy(p => p.Key))
        {
            if (world.Squads.Find(id) is not { Autonomous: true } squad) continue;

            bool leaderInBed = table.TryResolveNext(squad.Leader, out int slot) && table.Cold(slot) is { InSomething: HeldState.Bed };
            bool relaxing = MemberStates.GoalOf(world, squad.Leader) == TaskType.RelaxInTownPackage;
            bool off = OffWork(plan, hour);
            bool guardGate = squad.AssignedHome is { } home && HasGateDuty(plan)
                && world.Fixtures.All.Any(f => f.IsGate && f.Building == home);
            // Native fallback patrols must not displace a work package that never requests a patrol.
            var duties = Wanted(plan, hour);
            bool suppressPatrol = guardGate || duties.Count > 0 && !duties.Any(d =>
                d.Package.Roles.Any(role => role.Any(goal => goal.Task.Type == TaskType.PatrolTown)));
            foreach (var member in squad.Members)
            {
                if (_states.Of(world, member) is not { } self) continue;

                rules[member] = new(plan.Switches, plan.Rules, plan.Labour, off, leaderInBed, relaxing, member == squad.Leader, self,
                    suppressPatrol);
            }
        }

        _states.Forget(world);
        return rules.ToFrozenDictionary();
    }

    #endregion

    #region Homes

    /// <summary>
    /// The home key of an inspected building: a player-built one's id, a town building's <c>TownBuilding.Key</c>; null for none.
    /// </summary>
    string? HomeKey(World world, string? instance)
    {
        if (string.IsNullOrEmpty(instance)) return null;
        if (world.Buildings.Find(instance) is { } selected)
            return selected.Container is { } parent && world.Buildings.Find(parent) is not null ? parent : instance;
        if (world.Fixtures.Find(instance) is { } fixture) instance = fixture.Building;
        if (world.Buildings.Find(instance) is not null) return instance;

        foreach (var site in population.Sites)
        {
            foreach (var b in site.Buildings)
            {
                if (b.InstanceId == instance || b.Key == instance) return b.Key;
            }
        }

        return null;
    }

    /// <summary>
    /// A home key's shown name, "building (town)"; None for none.
    /// </summary>
    string HomeName(World world, string? key)
    {
        if (NameAndTown(world, key) is not var (name, town)) return tr("None");

        return town is null ? name : $"{name} ({town})";
    }

    /// <summary>
    /// A home key's name as the original's report gives it, "building, town".
    /// </summary>
    string ReportName(World world, string key) =>
        NameAndTown(world, key) is var (name, town) && town is not null ? $"{name}, {town}" : HomeName(world, key);

    /// <summary>
    /// A home key's building and town names (no town for a player-built one); null for none.
    /// </summary>
    (string Name, string? Town)? NameAndTown(World world, string? key)
    {
        if (key is null) return null;
        if (world.Buildings.Find(key) is { } built) return (data.Find(built.Record)?.Name ?? key, null);

        foreach (var site in population.Sites)
        {
            foreach (var b in site.Buildings)
            {
                if (b.Key == key) return (b.Name, site.Record.Name);
            }
        }

        return (key, null);
    }

    #endregion

    #region View

    /// <summary>
    /// The window's view of the player's squads.
    /// </summary>
    AutonomyView Publish(World world)
    {
        var rows = SquadManagement.PlayerSquads(world).Select(s => RowOf(world, s)).ToList();
        string? inspected = HomeKey(world, world.Player.InspectedBuilding ?? world.Player.OpenContainer) is { } key ? HomeName(world, key) : null;
        return new(rows, Hour(world), inspected);
    }

    SquadRow RowOf(World world, Squad s)
    {
        var plan = _plans.GetValueOrDefault(s.Id);
        return new SquadRow(s.Id, s.Name, s.Autonomous, s.Ai?.Current?.Id, HomeName(world, s.AssignedHome), HomeName(world, s.AssignedWork),
            plan is not null && Labours(plan), plan);
    }

    /// <summary>
    /// Whether a package of the plan has the labour goal (<c>AUTO_LABOURING_MINES</c>; the original's <c>hasTask</c>).
    /// </summary>
    bool GuardsTown(Plan plan) =>
        plan.Packages.Any(p => population.Ai.Package(p.Id)?.Roles.Any(r => r.Any(g => g.Task.Type is
            TaskType.ManTheGate or TaskType.PatrolTown or TaskType.StandAtGuardNodeHometownOutside or TaskType.StandAtGuardNodeHomebuilding
            or TaskType.StandAtGuardNodeHomebuildingIndoorsOnly)) == true);

    bool Labours(Plan plan) =>
        plan.Packages.Any(p => population.Ai.Package(p.Id)?.Roles.Any(r => r.Any(g => g.Task.Type == TaskType.AutoLabouringMines)) == true);

    #endregion

    #region Save

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(_plans.Count);
        foreach (var (id, plan) in _plans.OrderBy(p => p.Key)) WritePlan(writer, id, plan);
        _states.Write(writer);
    }

    /// <summary>
    /// One plan: squad id and name, the packages with priorities, the rest package, the hours.
    /// </summary>
    static void WritePlan(BinaryWriter writer, int id, Plan plan)
    {
        writer.Write(id);
        writer.Write(plan.SquadName);
        writer.Write(plan.Packages.Count);
        foreach (var p in plan.Packages)
        {
            writer.Write(p.Id);
            writer.Write(p.Priority);
        }

        writer.Write(plan.Rest ?? "");
        writer.Write(plan.StartHour);
        writer.Write(plan.EndHour);
        writer.Write((int)plan.Switches);
        var rules = plan.Rules;
        writer.Write(rules.UntilHealed);
        writer.Write(rules.RestHealth);
        writer.Write(rules.HealedHealth);
        writer.Write(rules.SleepOffWork);
        writer.Write(rules.PaidBeds);
        foreach (int value in plan.Labour.Values) writer.Write(value);
        writer.Write((int)plan.Gate);
    }

    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        int version = reader.ReadInt32();
        if (version is < 1 or > Version) return;

        _plans.Clear();
        for (int i = reader.ReadInt32(); i > 0; i--)
        {
            int id = reader.ReadInt32();
            _plans[id] = version == 1 ? ReadPlanV1(reader) : ReadPlan(reader, version);
        }

        if (version >= 4) _states.Read(reader);

        _rebind = true;
    }

    /// <summary>
    /// A version 2 to 5 plan (2: the default switches; before 4 the default rest rules; before 5 no paid beds, the default labour priorities and
    /// no gate rules).
    /// </summary>
    static Plan ReadPlan(BinaryReader reader, int version)
    {
        string name = reader.ReadString();
        var packages = new List<PlannedPackage>();
        for (int n = reader.ReadInt32(); n > 0; n--) packages.Add(new(reader.ReadString(), reader.ReadInt32()));

        string rest = reader.ReadString();
        int start = reader.ReadInt32(), end = reader.ReadInt32();
        var switches = version >= 3 ? (CombatSwitches)reader.ReadInt32() : CombatSwitches.Default;
        RestRules? rules = version >= 4 ? new(reader.ReadBoolean(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBoolean()) : null;
        if (version < 5) return new(name, packages, rest == "" ? null : rest, start, end, switches, rules);

        rules = rules! with { PaidBeds = reader.ReadBoolean() };
        var labour = new LabourPriorities([.. Enumerable.Range(0, LabourPriorities.Count).Select(_ => reader.ReadInt32())]);
        var gate = (SquadConduct)reader.ReadInt32() & SquadConduct.All;
        return new(name, packages, rest == "" ? null : rest, start, end, switches, rules, labour, gate);
    }

    /// <summary>
    /// A version 1 plan: its work package becomes the one package (priority 0); its equal hours (then: always work) become 0 to 24.
    /// </summary>
    static Plan ReadPlanV1(BinaryReader reader)
    {
        string name = reader.ReadString(), work = reader.ReadString(), rest = reader.ReadString();
        int start = reader.ReadInt32(), end = reader.ReadInt32();
        if (start == end) (start, end) = (Plan.DefaultStart, Plan.DefaultEnd);

        List<PlannedPackage> packages = work == "" ? [] : [new(work, 0)];
        return new(name, packages, rest == "" ? null : rest, start, end);
    }

    /// <summary>
    /// After a load: a plan whose squad id now names another squad follows its squad by name (squad ids may be given anew).
    /// </summary>
    void Rebind(World world)
    {
        _rebind = false;
        var squads = world.Players.Factions.SelectMany(f => SquadManagement.PlayerSquads(world, f)).ToArray();
        var moved = new Dictionary<int, Plan>();
        foreach (var (id, plan) in _plans.OrderBy(p => p.Key))
        {
            var squad = squads.FirstOrDefault(s => s.Id == id && s.Name == plan.SquadName) ?? (world.Players.Factions.Count == 1 ? squads.FirstOrDefault(s => s.Name == plan.SquadName) : null);
            if (squad is not null) moved[squad.Id] = plan;
        }

        _plans.Clear();
        foreach (var (id, plan) in moved.OrderBy(p => p.Key)) _plans[id] = plan;
    }

    #endregion
}
