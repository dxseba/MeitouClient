using Meitou.HiveBirthing;

namespace Meitou.DarkHiveBirthing;

/// <summary>
/// Port of "Dark Hive Queen Birthing" (Workshop 3786129514): a player Dark Hive queen pays hunger to give birth to a Dark worker, soldier or
/// prince (README "Rules"). The original's data (its templates, the renamed queen race, the cage dialogue) arrives with it as a required item.
/// </summary>
public sealed class DarkHiveBirthingMod : HiveBirthingMod
{
    private protected override BirthVariant Variant { get; } = new DarkHive();

    private protected override string UiId => "dxseba.darkhivebirthing.ui";
}

/// <summary>
/// The original's rules: a queen by <see cref="NamePool.IsAnyQueen"/> whose names contain "dquen" (the race DarkHiveBirthing.mod renames to
/// "Dark Hive DQuen"), births for 1.30 / 2.30 / 2.30 hunger, the popup 186 wide, hidden after 30 frames off it (120 before the pointer was on it).
/// </summary>
sealed class DarkHive : BirthVariant
{
    const string Prince = "10-DarkHiveBirthing.mod", Soldier = "11-DarkHiveBirthing.mod", Worker = "12-DarkHiveBirthing.mod";

    static readonly BirthPlan Births = new(BirthResource.Hunger, 1.30f, "TOO HUNGRY",
    [
        new(0, "DARK WORKER (130)", Worker, 1.30f),
        new(1, "DARK SOLDIER (230)", Soldier, 2.30f),
        new(2, "DARK PRINCE (230)", Prince, 2.30f),
    ]);

    public override string LogName => "DarkQueenBirth";

    public override float QueenKnockout => 10;

    public override float MenuWidth => 186;

    public override IReadOnlyList<string> Templates { get; } = [Worker, Soldier, Prince];

    public override int HideFrames(bool hovered) => hovered ? 30 : 120;

    public override BirthPlan? Plan(string pool) => NamePool.IsAnyQueen(pool) && pool.Contains("dquen", StringComparison.Ordinal) ? Births : null;
}
