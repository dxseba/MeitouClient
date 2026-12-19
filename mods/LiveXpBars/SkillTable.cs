using Meitou.Data.Gameplay.Bodies;

namespace Meitou.LiveXpBars;

/// <summary>
/// The skills the bars watch, in the plugin's table order (the game's skills window: attributes, combat, thievery, science, crafting, labour),
/// with the English labels of the game's skills window (shown through the catalogues, as the plugin shows the window's own names).
/// </summary>
static class SkillTable
{
    /// <summary>
    /// The watched stats and their labels.
    /// </summary>
    public static readonly (StatsEnumerated Stat, string Label)[] Skills =
    [
        (StatsEnumerated.Strength, "Strength"), (StatsEnumerated.Toughness, "Toughness"), (StatsEnumerated.Dexterity, "Dexterity"),
        (StatsEnumerated.Perception, "Perception"), (StatsEnumerated.Katanas, "Katanas"), (StatsEnumerated.Sabres, "Sabres"),
        (StatsEnumerated.Hackers, "Hackers"), (StatsEnumerated.HeavyWeapons, "Heavy weapons"), (StatsEnumerated.Blunt, "Blunt"),
        (StatsEnumerated.Polearms, "Polearms"), (StatsEnumerated.MeleeAttack, "Melee attack"), (StatsEnumerated.MeleeDefence, "Melee defence"),
        (StatsEnumerated.Dodge, "Dodge"), (StatsEnumerated.MartialArts, "Martial arts"), (StatsEnumerated.Turrets, "Turrets"),
        (StatsEnumerated.Crossbows, "Crossbows"), (StatsEnumerated.FriendlyFire, "Precision shooting"), (StatsEnumerated.Stealth, "Stealth"),
        (StatsEnumerated.Lockpicking, "Lockpicking"), (StatsEnumerated.Thieving, "Thievery"), (StatsEnumerated.Assassination, "Assassination"),
        (StatsEnumerated.Athletics, "Athletics"), (StatsEnumerated.Swimming, "Swimming"), (StatsEnumerated.Medic, "Field medic"),
        (StatsEnumerated.Engineering, "Engineer"), (StatsEnumerated.Robotics, "Robotics"), (StatsEnumerated.Science, "Science"),
        (StatsEnumerated.SmithingWeapon, "Weapon smith"), (StatsEnumerated.SmithingArmour, "Armour smith"),
        (StatsEnumerated.SmithingBow, "Crossbow smith"), (StatsEnumerated.Labouring, "Labouring"), (StatsEnumerated.Farming, "Farming"),
        (StatsEnumerated.Cooking, "Cooking"),
    ];
}
