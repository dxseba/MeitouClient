using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Meitou.MultiXpMining;

/// <summary>
/// The original's hook on the time-based XP call, as a system after the standard ones in the serial slow step: a living player character that
/// trained Labouring at a building this tick (machine work sets <see cref="CharacterCold.SkillInUse"/> with the tick) earns extra raw ticks of
/// Strength, Toughness and Dexterity by its source's rule, delivered at once as the game's time-based gain. One instance per world, so a load or
/// a new game starts with nothing carried.
/// </summary>
sealed class MiningXpSystem(MiningBoard board, XpService xp, UnknownSources unknown, Action<string> log) : ITickSystem
{
    /// <summary>
    /// The gap after which a worker's carried fractions are dropped (the original's 1500 ms).
    /// </summary>
    const float IdleSeconds = 1.5f;

    /// <summary>
    /// The time-based gain's amount for the three trained stats (<c>OperateXp</c> of the engine: 0.5).
    /// </summary>
    const float WorkAmount = 0.5f;

    /// <summary>
    /// The least gap between two summaries of one worker (5 s of wall clock).
    /// </summary>
    const long SummaryMilliseconds = 5000;

    /// <summary>
    /// The most sources each once-only note remembers (the original's 4096).
    /// </summary>
    const int MaxNoted = 0x1000;

    /// <summary>
    /// The workers' carried fractions by character.
    /// </summary>
    readonly Dictionary<CharacterId, Worker> _workers = [];

    /// <summary>
    /// Sources already logged as having no rule.
    /// </summary>
    readonly HashSet<string> _loggedUnknown = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Sources already logged as disabled.
    /// </summary>
    readonly HashSet<string> _loggedDisabled = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Sources already handed to the unknown-sources writer.
    /// </summary>
    readonly HashSet<string> _recorded = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The rules' version the carried fractions belong to.
    /// </summary>
    int _version;

    public void SlowWorld(World world)
    {
        if (board.Rules is not { Enabled: true } rules) return;

        if (rules.Version != _version)
        {
            _workers.Clear();
            _version = rules.Version;
        }

        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true } cold || MachineOf(world, cold) is not { } data) continue;

            Work(world, table.IdOf(slot), cold, data, rules);
        }
    }

    /// <summary>
    /// The building the character trained Labouring at this tick (a training dummy excepted, which the original's hook never sees); null when it
    /// did not.
    /// </summary>
    static MachineData? MachineOf(World world, CharacterCold cold)
    {
        if (cold.SkillInUse != StatsEnumerated.Labouring || cold.SkillInUseTick != world.Tick) return null;
        // Worker AI uses a town machine without setting the player order's OperateSite.
        var site = cold.Ai?.WorkOperate is { } building
            ? Meitou.Simulation.Production.ProductionSystem.TownWorkId(building)
            : cold.OperateSite;
        if (site is null) return null;

        return world.Machines.Find(site) is { Data: { IsTraining: false } data } ? data : null;
    }

    /// <summary>
    /// One Labouring tick at <paramref name="data"/>: the source's rule, the raw ticks of each trained stat, their delivery and the summary.
    /// </summary>
    void Work(World world, CharacterId id, CharacterCold cold, MachineData data, MiningRules rules)
    {
        if (rules.RuleOf(data) is not { } rule)
        {
            Unknown(data, rules);
            return;
        }

        if (!rule.Enabled)
        {
            if (rules.Debug && Once(_loggedDisabled, data.Id)) log($"configured source is disabled: {data.Id}");
            return;
        }

        if (cold.Stats is not { } stats || cold.Race is not { } race) return;

        var worker = WorkerOf(world, id, data.Id);
        for (int i = 0; i < TrainedSkills.Stats.Length; i++) worker.Ticks[i] = RawTicks(worker, i, rule.Skills[i], stats, rules);
        for (int i = 0; i < TrainedSkills.Stats.Length; i++)
        {
            float cap = rules.CapMultiplier * rule.Skills[i].Cap;
            Deliver(stats, race, i, worker.Ticks[i], cap, rules, world);
        }

        if (rules.Debug) Summary(cold, data, worker, rule, rules);
    }

    /// <summary>
    /// A building with no rule: noted once in the log (detailed log) and handed once to the unknown-sources writer (when recording).
    /// </summary>
    void Unknown(MachineData data, MiningRules rules)
    {
        if (rules.Debug && Once(_loggedUnknown, data.Id)) log($"no rule, extra XP skipped: {data.Name} [{data.Id}]");
        if (rules.RecordUnknown && Once(_recorded, data.Id)) unknown.Note(data.Id, data.Name, rules.Defaults);
    }

    /// <summary>
    /// The worker's state, its carried fractions dropped when it works another source or after a gap longer than <see cref="IdleSeconds"/>.
    /// </summary>
    Worker WorkerOf(World world, CharacterId id, string source)
    {
        if (!_workers.TryGetValue(id, out var worker)) _workers[id] = worker = new();

        bool idle = (world.Tick - worker.LastTick) * world.TickSeconds > IdleSeconds;
        if (idle || worker.Source != source)
        {
            Array.Clear(worker.Carry);
            worker.Source = source;
        }

        worker.LastTick = world.Tick;
        return worker;
    }

    /// <summary>
    /// The whole raw ticks of one stat this Labouring tick: the carried fraction plus the multiplier, the whole part taken. Nothing (and the
    /// fraction dropped) when the multiplier is 0, or with caps on when the cap is 0 or the stat's base level has reached it.
    /// </summary>
    static int RawTicks(Worker worker, int i, SkillRule skill, CharacterStats stats, MiningRules rules)
    {
        float multiplier = rules.XpMultiplier * skill.Multiplier;
        float cap = rules.CapMultiplier * skill.Cap;
        if (multiplier <= 0 || (rules.Caps && (cap <= 0 || cap <= stats.Stored(TrainedSkills.Stats[i]))))
        {
            worker.Carry[i] = 0;
            return 0;
        }

        float carry = worker.Carry[i] + multiplier;
        int ticks = (int)MathF.Floor(carry);
        worker.Carry[i] = carry - ticks;
        return ticks;
    }

    /// <summary>
    /// The raw ticks of one stat, each the game's time-based gain for this tick's time (as machine work, through the experience filters); with
    /// caps on it stops at the cap and holds the base level to it.
    /// </summary>
    void Deliver(CharacterStats stats, RaceData race, int i, int ticks, float cap, MiningRules rules, World world)
    {
        var stat = TrainedSkills.Stats[i];
        for (int n = 0; n < ticks; n++)
        {
            if (rules.Caps && stats.Stored(stat) >= cap) return;

            xp.Continuous(stats, race, stat, world.TickSeconds, WorkAmount, ExperienceSource.Work);
            if (rules.Caps && stats.Stored(stat) > cap) stats[stat] = cap;
        }
    }

    /// <summary>
    /// The worker's summary in the mod log, at most once every <see cref="SummaryMilliseconds"/>.
    /// </summary>
    void Summary(CharacterCold cold, MachineData data, Worker worker, SourceRule rule, MiningRules rules)
    {
        long now = Environment.TickCount64;
        if (worker.LoggedAt != 0 && now - worker.LoggedAt < SummaryMilliseconds) return;

        worker.LoggedAt = now;
        var caps = rule.Skills.Select(s => Ini.Format(rules.CapMultiplier * s.Cap));
        var levels = TrainedSkills.Stats.Select(s => Ini.Format(cold.Stats?.Stored(s) ?? 0));
        string ticks = string.Join(',', worker.Ticks);
        log($"{cold.Name} source={data.Id} rawTicks={ticks} caps={string.Join(',', caps)} current={string.Join(',', levels)}");
    }

    /// <summary>
    /// Adds <paramref name="id"/> to a once-only set; false when it was there or the set is full.
    /// </summary>
    static bool Once(HashSet<string> set, string id) => set.Count < MaxNoted && set.Add(id);

    /// <summary>
    /// A worker's state.
    /// </summary>
    sealed class Worker
    {
        /// <summary>
        /// The source it last worked.
        /// </summary>
        public string Source { get; set; } = "";

        /// <summary>
        /// The tick it last worked.
        /// </summary>
        public long LastTick { get; set; } = long.MinValue / 2;

        /// <summary>
        /// When its last summary was logged (wall clock, ms); 0 for never.
        /// </summary>
        public long LoggedAt { get; set; }

        /// <summary>
        /// The carried fractions of the trained stats.
        /// </summary>
        public float[] Carry { get; } = new float[TrainedSkills.Stats.Length];

        /// <summary>
        /// The raw ticks of the last Labouring tick.
        /// </summary>
        public int[] Ticks { get; } = new int[TrainedSkills.Stats.Length];
    }
}
