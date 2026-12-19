using Meitou.Modding;

namespace Meitou.Kenshi200Lvl;

/// <summary>
/// The original's <c>Kenshi200Lvl_config.ini</c> keys (section <c>[Parameters]</c>) as labels, with the shipped ini's values as defaults and the
/// ranges its reader clamps to (decompile of the config reader: Max Level and each skill's cap at least 101, Fade Level 0 to 101). The sliders'
/// upper ends (1000) are the port's: the original has none.
/// </summary>
public sealed class LevelSettings
{
    /// <summary>
    /// The highest a skill's slider goes.
    /// </summary>
    const double Top = 1000;

    /// <summary>
    /// The sub-group of the per-skill caps.
    /// </summary>
    const string Skills = "Per-skill caps";

    /// <summary>
    /// The fade level's hint.
    /// </summary>
    const string FadeHint = "From this level training slows on a curve stretched up to Max Level, starting at the game's rate there. Lower: easier.";

    /// <summary>
    /// The per-skill caps' hint.
    /// </summary>
    const string SkillHint = "This skill's own cap (Max Level when higher). Above 101 is not advised: much of the game was not made for it.";

    /// <summary>
    /// <c>Enabled</c> (1). Off: the game's own curve, under which a stat above 101 grows again, faster the further it is past 101.
    /// </summary>
    [Setting("Enabled", Hint = "Off: the game's own curve; a stat already above 101 then grows again, faster the further it is past 101.")]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// <c>Max Level</c> (201; at least 101): the level no stat passes.
    /// </summary>
    [Setting("Max Level", Hint = "The highest level a skill or attribute reaches.", Min = 101, Max = Top, Step = 1)]
    public float MaxLevel { get; set; } = 201;

    /// <summary>
    /// <c>Fade Level</c> (65; 0 to 101): from this level on the stat follows the curve stretched up to Max Level, starting at the game's rate there.
    /// </summary>
    [Setting("Fade Level", Hint = FadeHint, Min = 0, Max = 101, Step = 1)]
    public float FadeLevel { get; set; } = 65;

    /// <summary>
    /// <c>Player Characters Only</c> (1).
    /// </summary>
    [Setting("Player Characters Only", Hint = "The raised caps apply only to the player's characters; everyone else keeps the game's cap of 101.")]
    public bool PlayerCharactersOnly { get; set; } = true;

    /// <summary>
    /// <c>Debug Console</c> (0): the original opens a console with its settings; the port writes them to the mod log at start and on each change.
    /// </summary>
    [Setting("Debug Console", Hint = "Writes the settings to the mod log at start and whenever they change.")]
    public bool DebugLog { get; set; }

    /// <summary>
    /// <c>Science Max Level</c> (101).
    /// </summary>
    [Setting("Science Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Science { get; set; } = 101;

    /// <summary>
    /// <c>Engineer Max Level</c> (101).
    /// </summary>
    [Setting("Engineer Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Engineer { get; set; } = 101;

    /// <summary>
    /// <c>WeaponSmith Max Level</c> (101).
    /// </summary>
    [Setting("WeaponSmith Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float WeaponSmith { get; set; } = 101;

    /// <summary>
    /// <c>ArmourSmith Max Level</c> (101).
    /// </summary>
    [Setting("ArmourSmith Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float ArmourSmith { get; set; } = 101;

    /// <summary>
    /// <c>BowSmith Max Level</c> (101).
    /// </summary>
    [Setting("BowSmith Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float BowSmith { get; set; } = 101;

    /// <summary>
    /// <c>Robotics Max Level</c> (101).
    /// </summary>
    [Setting("Robotics Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Robotics { get; set; } = 101;

    /// <summary>
    /// <c>Labouring Max Level</c> (101).
    /// </summary>
    [Setting("Labouring Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Labouring { get; set; } = 101;

    /// <summary>
    /// <c>Farming Max Level</c> (101).
    /// </summary>
    [Setting("Farming Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Farming { get; set; } = 101;

    /// <summary>
    /// <c>Cooking Max Level</c> (101).
    /// </summary>
    [Setting("Cooking Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Cooking { get; set; } = 101;

    /// <summary>
    /// <c>Medic Max Level</c> (101; also hive medic and vet, which share the medic stat).
    /// </summary>
    [Setting("Medic Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Medic { get; set; } = 101;

    /// <summary>
    /// <c>Stealth Max Level</c> (101).
    /// </summary>
    [Setting("Stealth Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Stealth { get; set; } = 101;

    /// <summary>
    /// <c>Thieving Max Level</c> (101).
    /// </summary>
    [Setting("Thieving Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Thieving { get; set; } = 101;

    /// <summary>
    /// <c>Assassin Max Level</c> (101).
    /// </summary>
    [Setting("Assassin Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Assassin { get; set; } = 101;

    /// <summary>
    /// <c>Lockpicking Max Level</c> (101).
    /// </summary>
    [Setting("Lockpicking Max Level", Hint = SkillHint, Min = 101, Max = Top, Step = 1, SubGroup = Skills)]
    public float Lockpicking { get; set; } = 101;
}
