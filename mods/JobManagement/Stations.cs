using Meitou.Data;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;

namespace Meitou.JobManagement;

/// <summary>
/// A work station of the Stations tab: its site, name, area, group, the job a worker gets there (null: none), the skill that sorts its workers,
/// who has a job on it, how many may work it and what stops the work.
/// </summary>
public sealed record Station(string Site, string Name, string Area, StationCategory Category, TaskType? Job, StatsEnumerated Skill,
    IReadOnlyList<CharacterId> Assigned, int MaxWorkers, string Blockers)
{
    /// <summary>Training benches sort their workers lowest skill first (the original's rule).</summary>
    public bool LowestFirst => Category == StationCategory.Training;
}

/// <summary>
/// Builds the stations as the original's board does: the machines of the player's own complete buildings, and the sites its characters' jobs
/// name that are rocks (natural resource nodes) or the player's own (a town machine or dummy of a house it owns). The snapshot's other machines
/// (every registered town's farms and producers, every rock ever mined) are no stations.
/// </summary>
public sealed class StationScanner(GameDatabase db)
{
    const string Wilderness = "Wilderness";

    readonly Dictionary<string, MachineData?> _data = new(StringComparer.Ordinal);

    /// <summary>The stations by group, name and area; none while the player has no faction.</summary>
    public List<Station> Scan(WorldSnapshot snapshot)
    {
        int player = PlayerFaction(snapshot);
        if (player < 0) return [];

        var buildings = new Dictionary<string, BuildingSnapshot>(StringComparer.Ordinal);
        foreach (var b in snapshot.Buildings.Where(b => b.Owner == player)) buildings[b.Id] = b;

        var workers = WorkersBySite(snapshot);
        var stations = new List<Station>();
        foreach (var machine in snapshot.Machines)
        {
            // A machine with no building of the player's is a town's or a rock's: the engine keeps those in the same list.
            if (machine.IsContainer || !buildings.TryGetValue(machine.Site, out var building)) continue;
            if (Categorise(machine, Data(machine.Record)) is not { } category) continue;

            stations.Add(Make(machine, building, category, workers.GetValueOrDefault(machine.Site) ?? []));
        }

        stations.AddRange(WorkSites(snapshot, player, workers));
        return [.. stations.OrderBy(s => s.Category).ThenBy(s => s.Name, StringComparer.CurrentCulture).ThenBy(s => s.Area)];
    }

    /// <summary>The player's faction, as its characters carry it (-1: none).</summary>
    static int PlayerFaction(WorldSnapshot snapshot) => snapshot.Characters.FirstOrDefault(c => c.IsPlayer && c.Faction >= 0)?.Faction ?? -1;

    Station Make(MachineSnapshot machine, BuildingSnapshot building, StationCategory category, List<CharacterId> assigned)
    {
        var data = Data(machine.Record);
        string name = building.Name is { Length: > 0 } n ? n : data?.Name ?? machine.Record;
        string area = building.TownName ?? Wilderness;
        return new(machine.Site, name, area, category, JobOf(machine), SkillOf(category, data), assigned, machine.MaxOperators,
            Blockers(machine, building));
    }

    /// <summary>
    /// The rocks and the player's own town machines and dummies its characters' jobs name (<c>WorldSnapshot.WorkSites</c>): each a station whose
    /// job is the one its first worker holds there, so Assign gives the same.
    /// </summary>
    IEnumerable<Station> WorkSites(WorldSnapshot snapshot, int player, Dictionary<string, List<CharacterId>> workers)
    {
        var jobs = FirstJobs(snapshot);
        foreach (var site in snapshot.WorkSites)
        {
            if (!IsStation(site, player)) continue;

            var data = Data(site.Record);
            var category = CategoriseSite(site, data);
            string name = site.Name is { Length: > 0 } n ? n : data?.Name ?? site.Record;
            yield return new(site.Id, name, AreaOf(snapshot, site), category, jobs.TryGetValue(site.Id, out var type) ? type : null,
                SkillOf(category, data), workers.GetValueOrDefault(site.Id) ?? [], data?.MaxOperators ?? 1, "");
        }
    }

    /// <summary>
    /// Whether a job's site is a station: any rock (the original's one exception to player-owned), a town machine or dummy only when the
    /// player's faction owns it (a town's own, public ones included, are not).
    /// </summary>
    static bool IsStation(WorkSiteSnapshot site, int player) => site.Kind switch
    {
        WorkSiteKind.ResourceNode => true,
        WorkSiteKind.TownMachine or WorkSiteKind.TrainingDummy => site.Owner == player,
        _ => false,
    };

    /// <summary>The job type each site's first job row of a player character holds.</summary>
    static Dictionary<string, TaskType> FirstJobs(WorldSnapshot snapshot)
    {
        var jobs = new Dictionary<string, TaskType>(StringComparer.Ordinal);
        foreach (var c in snapshot.Characters.Where(c => c.IsPlayer))
        {
            foreach (var job in c.Jobs) if (job.Site is { } site) jobs.TryAdd(site, job.Type);
        }

        return jobs;
    }

    /// <summary>
    /// A work site's area: the player outpost whose area holds it (the town panel's test: within its radius on the ground), else Wilderness for a
    /// rock; a town machine's town is not in the snapshot, so it shows none.
    /// </summary>
    static string AreaOf(WorldSnapshot snapshot, WorkSiteSnapshot site)
    {
        foreach (var outpost in snapshot.Outposts)
        {
            float dx = outpost.Position.X - site.Position.X, dz = outpost.Position.Z - site.Position.Z;
            if (dx * dx + dz * dz <= outpost.Radius * outpost.Radius) return outpost.Name;
        }

        return site.Kind == WorkSiteKind.ResourceNode ? Wilderness : "";
    }

    /// <summary>A work site's group: a rock is Mining (a water node Storage / Hauling), a dummy Training, a town machine by its function.</summary>
    static StationCategory CategoriseSite(WorkSiteSnapshot site, MachineData? data) => (site.Kind, data?.Function) switch
    {
        (WorkSiteKind.TrainingDummy, _) or (_, MachineData.TrainingFunction) => StationCategory.Training,
        (WorkSiteKind.ResourceNode, _) or (_, MachineData.MineFunction or MachineData.NaturalMineFunction) =>
            data?.Resource == MachineData.WaterResource ? StationCategory.Storage : StationCategory.Mining,
        (_, MachineData.ResearchFunction) => StationCategory.Research,
        (_, MachineData.RefineryFunction or MachineData.ItemFurnaceFunction) => StationCategory.Refining,
        _ when data?.IsCrafting == true => StationCategory.Crafting,
        _ when data?.IsStorage == true => StationCategory.Storage,
        _ => StationCategory.Other,
    };

    MachineData? Data(string record)
    {
        if (_data.TryGetValue(record, out var known)) return known;
        return _data[record] = db.Find(record) is { } building ? MachineData.From(db, building) : null;
    }

    /// <summary>Who has a job row on each site (player characters, once each).</summary>
    static Dictionary<string, List<CharacterId>> WorkersBySite(WorldSnapshot snapshot)
    {
        var map = new Dictionary<string, List<CharacterId>>(StringComparer.Ordinal);
        foreach (var c in snapshot.Characters)
        {
            if (!c.IsPlayer) continue;

            foreach (var site in c.Jobs.Select(j => j.Site).OfType<string>().Distinct())
            {
                if (!map.TryGetValue(site, out var list)) map[site] = list = [];
                list.Add(c.Id);
            }
        }

        return map;
    }

    /// <summary>
    /// The group, from the machine's function the way the original reads the building class and function: turret, farm, bench, research,
    /// refinery or furnace, mine (a well is hauling), training, storage; any other workable machine is Other; the rest are no station.
    /// </summary>
    static StationCategory? Categorise(MachineSnapshot m, MachineData? data) => m.Function switch
    {
        12 => StationCategory.Defense,
        _ when m.Farm is not null => StationCategory.Farming,
        _ when m.Craft is not null => StationCategory.Crafting,
        MachineData.ResearchFunction => StationCategory.Research,
        MachineData.RefineryFunction or MachineData.ItemFurnaceFunction => StationCategory.Refining,
        MachineData.MineFunction or MachineData.NaturalMineFunction =>
            data?.Resource == MachineData.WaterResource ? StationCategory.Storage : StationCategory.Mining,
        MachineData.TrainingFunction => StationCategory.Training,
        _ when m.IsStorage => StationCategory.Storage,
        _ when m.Operable || m.IsAutomatic => StationCategory.Other,
        _ => null,
    };

    /// <summary>The job a worker gets, as the building's own Shift verbs give it (Man Turret, Training, Auto-Haul, Use, Hauling to).</summary>
    static TaskType? JobOf(MachineSnapshot m) => m switch
    {
        { Function: 12 } => TaskType.UseTurret,
        { Function: MachineData.TrainingFunction } => TaskType.UseTrainingDummy,
        { Operable: true, IsAutomatic: true } => TaskType.OperateAutomaticMachinery,
        { Operable: true } => TaskType.OperateMachinery,
        { IsStorage: true } => TaskType.OperateStorage,
        _ => null,
    };

    /// <summary>The machine's <c>stat used</c>, else the group's skill (the original's: farming, science, labouring, turrets).</summary>
    static StatsEnumerated SkillOf(StationCategory category, MachineData? data) =>
        data?.Stat is > 0 and < StatsInfo.Count ? (StatsEnumerated)data.Stat : category switch
        {
            StationCategory.Farming => StatsEnumerated.Farming,
            StationCategory.Research => StatsEnumerated.Science,
            StationCategory.Mining or StationCategory.Refining => StatsEnumerated.Labouring,
            StationCategory.Defense => StatsEnumerated.Turrets,
            _ => StatsEnumerated.None,
        };

    /// <summary>What stops the work, joined by " / ": dismantling, broken, power off, no (or low) power, no water.</summary>
    static string Blockers(MachineSnapshot m, BuildingSnapshot building)
    {
        var parts = new List<string>();
        if (building.Dismantling) parts.Add("DISMANTLING");
        if (m.Broken) parts.Add("BROKEN");
        if (m.Power is { Kind: PowerKind.Consumer, PowerOn: false }) parts.Add("POWER OFF");
        else if (m.Efficiency is { Consumer: true, Power: < 0.99f } e) parts.Add(e.Power <= 0.01f ? "NO POWER" : "LOW POWER");
        if (m.Efficiency is { Starved: true }) parts.Add("NO WATER");
        return string.Join(" / ", parts);
    }
}
