using System.Collections.Frozen;
using System.Numerics;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace Meitou.RecruitMarkers;

/// <summary>
/// Finds who gets which marker, in the tick's serial slow step every 0.75 s (the original's candidate rescan): the loaded, living characters near
/// the camera's centre, nearest first (<b>Verified</b>, DLL decompile, its scan). Published whole on the <see cref="MarkerBoard"/>.
/// <list type="bullet">
/// <item>Recruit: not a player character; an animal only with Animals on; a unique one (its CHARACTER's <c>unique</c>) with Unique characters on,
/// another with Ordinary recruits on; and its dialogue lets it join (<see cref="RecruitWalk"/>).</item>
/// <item>Coin: not a player character, Traders on, and its CHARACTER's <c>is trader</c>.</item>
/// <item>Star: Squad leaders on (and Include player leaders for a player squad); the character leads its squad, which lists 2 to 1024 members
/// and has another living member still in it.</item>
/// </list>
/// A dialogue's answer is kept: for good per dialogue set and record while the character has no dialogue locks, else 10 s (the original's
/// cache time). At most 30 new walks a scan (the original's 2 per 50 ms); the rest wait for the next scan.
/// </summary>
sealed class FactScan(MarkerBoard board, MarkerSettings settings, PopulationData data, Action<string> log) : ITickSystem
{
    /// <summary>
    /// The time between scans, how long a locked character's answer is kept, and between two summaries.
    /// </summary>
    const float ScanSeconds = 0.75f, LockedKeepSeconds = 10, SummarySeconds = 10;

    /// <summary>
    /// The new dialogue walks a scan may make; the most members a squad with a star may list.
    /// </summary>
    const int WalksPerScan = 30, MaxSquad = 1024;

    /// <summary>
    /// The scan's reach beyond the marker distance, so a character the camera moves towards has its facts ready (world units).
    /// </summary>
    const float Margin = 100;

    /// <summary>
    /// Answers by dialogue set and record, for characters without dialogue locks.
    /// </summary>
    readonly Dictionary<(DialogueSet Set, string Record, string Faction, string Race), bool> _bySet = [];

    /// <summary>
    /// Answers of characters with dialogue locks, with the tick they were found at.
    /// </summary>
    readonly Dictionary<CharacterId, (bool Joins, long Tick)> _byCharacter = [];

    /// <summary>
    /// The recruitable characters already logged.
    /// </summary>
    readonly HashSet<CharacterId> _logged = [];

    /// <summary>
    /// The ticks of the next scan and the next summary.
    /// </summary>
    long _nextScan, _nextSummary;

    /// <summary>
    /// The dialogue walks and the characters checked in the last scan.
    /// </summary>
    int _walks, _checked;

    /// <summary>
    /// Scans every 0.75 s; with the mod off or no camera yet, the board is emptied.
    /// </summary>
    public void SlowWorld(World world)
    {
        if (world.Tick < _nextScan) return;

        _nextScan = world.Tick + Ticks(world, ScanSeconds);
        if (!settings.Enabled || board.Centre is not { } centre)
        {
            board.Clear();
            return;
        }

        _walks = 0;
        board.Facts = Scan(world, centre).ToFrozenDictionary();
        Summary(world);
    }

    /// <summary>
    /// <paramref name="seconds"/> in ticks, at least one.
    /// </summary>
    static long Ticks(World world, float seconds) => Math.Max(1, (long)MathF.Round(seconds / world.TickSeconds));

    /// <summary>
    /// The markers of the characters near the camera's centre, nearest first.
    /// </summary>
    Dictionary<CharacterId, MarkerFact> Scan(World world, Vector3 centre)
    {
        var found = new Dictionary<CharacterId, MarkerFact>();
        var near = Near(world, centre, settings.MaxDistance + Margin);
        _checked = near.Count;
        foreach (int slot in near)
        {
            var fact = FactOf(world, slot);
            if (fact.Recruit || fact.Trader || fact.Leader) found[world.Characters.IdOf(slot)] = fact;
        }

        return found;
    }

    /// <summary>
    /// The slots of the loaded, living characters within <paramref name="reach"/> of <paramref name="centre"/>, nearest first.
    /// </summary>
    static List<int> Near(World world, Vector3 centre, float reach)
    {
        var table = world.Characters;
        var near = new List<(int Slot, float Distance)>();
        var next = table.Next;
        var previous = table.Previous;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!next[slot].Alive || previous[slot].Dormant || table.Cold(slot) is not { } cold || cold.Medical?.Dead == true) continue;

            float distance = Vector3.Distance(next[slot].Position, centre);
            if (distance <= reach) near.Add((slot, distance));
        }

        near.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        return near.ConvertAll(n => n.Slot);
    }

    /// <summary>
    /// The markers the character at <paramref name="slot"/> gets, settings applied.
    /// </summary>
    MarkerFact FactOf(World world, int slot)
    {
        var cold = world.Characters.Cold(slot)!;
        var record = data.Db.Find(cold.RecordId);
        bool unique = record?.GetBool("unique") == true;
        bool trader = !cold.IsPlayer && settings.ShowTraders && record?.GetBool("is trader") == true;
        bool leader = Leads(world, slot, cold);
        bool recruit = Candidate(cold, unique) && Joins(world, slot, cold)
            && (!settings.CheckConditions || Meitou.Simulation.Dialogue.DialogueSystem.RecruitRefusal(world, data, world.Characters.IdOf(slot)) is null);
        return new MarkerFact(recruit, unique, trader, settings.ShowLeaders && (!cold.IsPlayer || settings.ShowPlayerLeaders) && leader);
    }

    /// <summary>
    /// Whether the character may get a recruit marker: not the player's, and its kind shown.
    /// </summary>
    bool Candidate(CharacterCold cold, bool unique)
    {
        if (cold.IsPlayer || SquadRegistry.IsAnimal(cold) && !settings.ShowAnimals) return false;

        return unique ? settings.ShowUnique : settings.ShowGeneric;
    }

    /// <summary>
    /// The character leads its squad, which lists 2 to 1024 members and has another living character still in it.
    /// </summary>
    static bool Leads(World world, int slot, CharacterCold cold)
    {
        var id = world.Characters.IdOf(slot);
        if (cold.SquadId < 0 || world.Squads.Find(cold.SquadId) is not { } squad || squad.Leader != id) return false;
        if (squad.Members.Count is < 2 or > MaxSquad) return false;

        foreach (var member in squad.Members)
        {
            if (member != id && Follows(world, member, squad.Id)) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="member"/> is a living character still in squad <paramref name="squad"/>.
    /// </summary>
    static bool Follows(World world, CharacterId member, int squad)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(member, out int slot) || table.Cold(slot) is not { } cold) return false;

        return table.Next[slot].Alive && cold.SquadId == squad && cold.Medical?.Dead != true;
    }

    #region Dialogue

    /// <summary>
    /// Whether the character's dialogue lets it join, from the caches while they hold the answer; past the scan's walk limit a character not
    /// walked yet counts as not recruitable until a later scan.
    /// </summary>
    bool Joins(World world, int slot, CharacterCold cold)
    {
        var set = SetOf(world, slot, cold);
        string faction = data.Relations.Knows(cold.Faction) ? data.FactionRecord(cold.Faction).Id : "";
        string race = cold.Race?.StringId ?? "";
        bool locked = cold.DialogueLocks is { Count: > 0 };
        if (!locked && _bySet.TryGetValue((set, cold.RecordId, faction, race), out bool known)) return known;

        var id = world.Characters.IdOf(slot);
        bool kept = _byCharacter.TryGetValue(id, out var last);
        if (locked && kept && world.Tick - last.Tick < Ticks(world, LockedKeepSeconds)) return last.Joins;
        if (_walks >= WalksPerScan) return last.Joins;

        _walks++;
        bool joins = RecruitWalk.Joins(set, cold.RecordId, cold.DialogueLocks, new(data.Dialogue, faction, race));
        if (locked) _byCharacter[id] = (joins, world.Tick);
        else _bySet[(set, cold.RecordId, faction, race)] = joins;

        if (joins && settings.Debug && _logged.Add(id)) log($"recruitable: {cold.Name} ({cold.RecordId})");
        return joins;
    }

    /// <summary>
    /// The character's dialogue as the game picks it for a character that is not the player's (its record, its squad's template, whether it leads).
    /// </summary>
    DialogueSet SetOf(World world, int slot, CharacterCold cold)
    {
        var squad = cold.SquadId >= 0 ? world.Squads.Find(cold.SquadId) : null;
        bool leader = squad is not null && squad.Leader == world.Characters.IdOf(slot);
        return data.Dialogue.SetFor(cold.RecordId, squad?.TemplateId, leader, player: false, animal: SquadRegistry.IsAnimal(cold));
    }

    #endregion

    /// <summary>
    /// Every 10 s: drops the per-character answers older than 60 s (the original's cache pruning) and, with Detailed log on, logs the counts.
    /// </summary>
    void Summary(World world)
    {
        if (world.Tick < _nextSummary) return;

        _nextSummary = world.Tick + Ticks(world, SummarySeconds);
        long stale = world.Tick - Ticks(world, 60);
        foreach (var (id, entry) in _byCharacter.ToList())
        {
            if (entry.Tick < stale) _byCharacter.Remove(id);
        }

        if (settings.Debug) log($"{board.Facts.Count} marked, {_checked} checked, {_walks} dialogues walked in the last scan");
    }
}
