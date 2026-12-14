using Meitou.Modding;

namespace Meitou.MultiXpMining;

/// <summary>
/// The original's <c>[General]</c> keys and its <c>[Defaults]</c> section (<c>MultiXPMining.defaults.ini</c>) with its defaults, the ranges its
/// reader clamps to and its MCM rows' labels and hints (which its catalogues translate). Changes apply at once.
/// </summary>
public sealed class MiningSettings
{
    /// <summary>
    /// The sub-group of the automatic sources' numbers.
    /// </summary>
    const string Defaults = "Defaults";

    /// <summary>
    /// The original's hint of a source's XP field.
    /// </summary>
    const string XpHint =
        "Extra raw skill ticks per Labouring tick. 0 disables this skill; 1 gives one extra tick. Racial and XP Overhaul modifiers still apply.";

    /// <summary>
    /// The original's hint of a source's limit field.
    /// </summary>
    const string LimitHint =
        "Maximum base skill level from this source. Applies only when skill caps are enabled; normal game XP is unchanged.";

    /// <summary>
    /// The original's hint of the unknown-sources switch.
    /// </summary>
    const string RecordHint =
        "Mining sources are detected automatically. "
        + "This writes other unconfigured work sources to UnknownSources.ini without granting them extra XP.";

    /// <summary>
    /// The detailed log's hint (the original's names its RE_Kenshi log).
    /// </summary>
    const string DebugHint =
        "Loaded rules, active work sources, extra XP ticks and limits in the mod log; one summary per worker every five seconds.";

    /// <summary>
    /// <c>Enabled</c> (1).
    /// </summary>
    [Setting("Enabled", Hint = "Extra skill experience for work sources listed in SourceData.")]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// <c>GlobalXpMultiplier</c> (1; 0 to 10).
    /// </summary>
    [Setting("Extra XP multiplier", Hint = "Multiplies the extra skill ticks of every configured source.", Min = 0,
        Max = TrainedSkills.MaxMultiplier, Step = 0.01)]
    public float GlobalXpMultiplier { get; set; } = 1;

    /// <summary>
    /// <c>EnableCaps</c> (1).
    /// </summary>
    [Setting("Enable skill caps", Hint = "Stop the extra experience at each source's configured skill limit.")]
    public bool EnableCaps { get; set; } = true;

    /// <summary>
    /// <c>GlobalCapMultiplier</c> (1; 0 to 10).
    /// </summary>
    [Setting("Cap multiplier", Hint = "Multiplies every source's skill limits.", Min = 0, Max = TrainedSkills.MaxMultiplier, Step = 0.01)]
    public float GlobalCapMultiplier { get; set; } = 1;

    /// <summary>
    /// <c>GenerateUnknownSourcesIni</c> (1).
    /// </summary>
    [Setting("Record other work sources", Hint = RecordHint)]
    public bool GenerateUnknownSourcesIni { get; set; } = true;

    /// <summary>
    /// The original's reload action: rereads the SourceData files.
    /// </summary>
    [Setting("Reload source tables", Hint = "Reload SourceData INI files in filename order, preserving per-key overrides.",
        Button = "Reload source tables")]
    public Action ReloadSourceTables => () => Reload?.Invoke();

    /// <summary>
    /// <c>Debug</c> (0): worker summaries (at most one per worker every 5 s) and rule notes in the mod log.
    /// </summary>
    [Setting("Detailed log", Hint = DebugHint)]
    public bool Debug { get; set; }

    /// <summary>
    /// <c>[Defaults] StrengthMultiplier</c> (0.25).
    /// </summary>
    [Setting("Strength XP", Hint = XpHint, Min = 0, Max = TrainedSkills.MaxMultiplier, Step = 0.01, SubGroup = Defaults)]
    public float StrengthMultiplier { get; set; } = 0.25f;

    /// <summary>
    /// <c>[Defaults] StrengthCap</c> (15).
    /// </summary>
    [Setting("Strength limit", Hint = LimitHint, Min = 0, Max = TrainedSkills.MaxCap, Step = 1, SubGroup = Defaults)]
    public float StrengthCap { get; set; } = 15;

    /// <summary>
    /// <c>[Defaults] ToughnessMultiplier</c> (0).
    /// </summary>
    [Setting("Toughness XP", Hint = XpHint, Min = 0, Max = TrainedSkills.MaxMultiplier, Step = 0.01, SubGroup = Defaults)]
    public float ToughnessMultiplier { get; set; }

    /// <summary>
    /// <c>[Defaults] ToughnessCap</c> (0).
    /// </summary>
    [Setting("Toughness limit", Hint = LimitHint, Min = 0, Max = TrainedSkills.MaxCap, Step = 1, SubGroup = Defaults)]
    public float ToughnessCap { get; set; }

    /// <summary>
    /// <c>[Defaults] DexterityMultiplier</c> (0).
    /// </summary>
    [Setting("Dexterity XP", Hint = XpHint, Min = 0, Max = TrainedSkills.MaxMultiplier, Step = 0.01, SubGroup = Defaults)]
    public float DexterityMultiplier { get; set; }

    /// <summary>
    /// <c>[Defaults] DexterityCap</c> (0).
    /// </summary>
    [Setting("Dexterity limit", Hint = LimitHint, Min = 0, Max = TrainedSkills.MaxCap, Step = 1, SubGroup = Defaults)]
    public float DexterityCap { get; set; }

    /// <summary>
    /// What the reload button runs (set by the mod).
    /// </summary>
    internal Action? Reload { get; set; }

    /// <summary>
    /// The <c>[Defaults]</c> rule: enabled, no name, the three skills' numbers held to the reader's ranges.
    /// </summary>
    internal SourceRule DefaultRule() => new(true, "",
    [
        Held(StrengthMultiplier, StrengthCap),
        Held(ToughnessMultiplier, ToughnessCap),
        Held(DexterityMultiplier, DexterityCap),
    ]);

    /// <summary>
    /// A skill's numbers held to the reader's ranges.
    /// </summary>
    static SkillRule Held(float multiplier, float cap) =>
        new(Math.Clamp(multiplier, 0, TrainedSkills.MaxMultiplier), Math.Clamp(cap, 0, TrainedSkills.MaxCap));
}
