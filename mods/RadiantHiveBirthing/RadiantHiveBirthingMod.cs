using Meitou.HiveBirthing;

namespace Meitou.RadiantHiveBirthing;

/// <summary>
/// Port of "Radiant Primordial Hive Queen Birthing" (Workshop 3785575546): a player Primordial Hive queen pays hunger to give birth to a Radiant
/// worker, soldier or prince (README "Rules"). The original's data (its templates, the Praetorian race, the renamed queen race) arrives with it as
/// a required item.
/// </summary>
public sealed class RadiantHiveBirthingMod : HiveBirthingMod
{
    private protected override BirthVariant Variant { get; } = new RadiantHive();

    private protected override string UiId => "dxseba.radianthivebirthing.ui";
}

/// <summary>
/// The original's rules: a queen by <see cref="NamePool.IsAnyQueen"/> whose names contain "primoquen" (the race RadiantHiveBirthing.mod renames to
/// "Primordial Hive PrimoQuen"), "primordial queen" or "radiant queen"; births for 1.30 / 2.30 / 2.30 hunger, the popup 186 wide, hidden after 30
/// frames off it (120 before the pointer was on it).
/// </summary>
sealed class RadiantHive : BirthVariant
{
    const string Prince = "10-RadiantHiveBirthing.mod", Soldier = "11-RadiantHiveBirthing.mod", Worker = "12-RadiantHiveBirthing.mod";

    static readonly BirthPlan Births = new(BirthResource.Hunger, 1.30f, "TOO HUNGRY",
    [
        new(0, "RADIANT WORKER (130)", Worker, 1.30f),
        new(1, "RADIANT SOLDIER (230)", Soldier, 2.30f),
        new(2, "RADIANT PRINCE (230)", Prince, 2.30f),
    ]);

    public override string LogName => "PrimoQueenBirth";

    public override float QueenKnockout => 10;

    public override float MenuWidth => 186;

    public override IReadOnlyList<string> Templates { get; } = [Worker, Soldier, Prince];

    public override int HideFrames(bool hovered) => hovered ? 30 : 120;

    public override BirthPlan? Plan(string pool) =>
        NamePool.IsAnyQueen(pool) && NamePool.HasAny(pool, "primoquen", "primordial queen", "radiant queen") ? Births : null;
}
