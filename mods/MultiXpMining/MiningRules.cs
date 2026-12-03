using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;

namespace Meitou.MultiXpMining;

/// <summary>
/// The settings and tables in force, fixed when made (the mining system reads them on the simulation's thread). <see cref="Version"/> changes with
/// every publish, so the system drops its carried fractions when a setting changes, as the original clears its queues.
/// </summary>
sealed record MiningRules(bool Enabled, float XpMultiplier, bool Caps, float CapMultiplier, bool RecordUnknown, bool Debug, SourceRule Defaults,
    IReadOnlyDictionary<string, SourceRule> Table, int Version)
{
    /// <summary>
    /// The rules of <paramref name="s"/> and <paramref name="tables"/>.
    /// </summary>
    public static MiningRules From(MiningSettings s, SourceTables tables, int version)
    {
        var defaults = s.DefaultRule();
        float xp = Math.Clamp(s.GlobalXpMultiplier, 0, TrainedSkills.MaxMultiplier);
        float cap = Math.Clamp(s.GlobalCapMultiplier, 0, TrainedSkills.MaxMultiplier);
        return new(s.Enabled, xp, s.EnableCaps, cap, s.GenerateUnknownSourcesIni, s.Debug, defaults, tables.Rules(defaults), version);
    }

    /// <summary>
    /// The rule of a worked building: the tables' for its id, else <c>[Defaults]</c> for a mine (<see cref="IsMine"/>), else none (an unknown
    /// source, which gets no extra experience).
    /// </summary>
    public SourceRule? RuleOf(MachineData data) => Table.TryGetValue(data.Id, out var rule) ? rule : IsMine(data) ? Defaults : null;

    /// <summary>
    /// The original's automatic test: the building's functionality has <c>function</c> BF_MINE (1) or BF_MINE_NATURAL (27) and <c>stat used</c>
    /// Labouring.
    /// </summary>
    public static bool IsMine(MachineData data) =>
        data.Function is MachineData.MineFunction or MachineData.NaturalMineFunction && data.Stat == (int)StatsEnumerated.Labouring;
}

/// <summary>
/// Hands the rules from the interface's thread (settings, reload) to the simulation's.
/// </summary>
sealed class MiningBoard
{
    /// <summary>
    /// The rules in force.
    /// </summary>
    MiningRules? _rules;

    /// <summary>
    /// The last version published.
    /// </summary>
    int _version;

    /// <summary>
    /// The rules in force (none before the first publish).
    /// </summary>
    public MiningRules? Rules => Volatile.Read(ref _rules);

    /// <summary>
    /// Publishes the rules of the current settings and tables.
    /// </summary>
    public void Publish(MiningSettings settings, SourceTables tables) =>
        Volatile.Write(ref _rules, MiningRules.From(settings, tables, Interlocked.Increment(ref _version)));
}
