using Meitou.HiveBirthing;

namespace Meitou.UWEHiveQueenBirth;

/// <summary>
/// Port of "UWE Hive Queen Birth" (Workshop 3783836117): every player hive queen pays hunger (a mechanical queen pays oil) to give birth to her own
/// line's worker, soldier or prince (README "Rules"). The original's data (the templates, the two game starts, the recruiting dialogue) arrives
/// with it as a required item, and needs Universal Wasteland Expansion.
/// </summary>
public sealed class UweHiveQueenBirthMod : HiveBirthingMod
{
    private protected override BirthVariant Variant { get; } = new UweHive();

    private protected override string UiId => "dxseba.uwehivequeenbirth.ui";
}

/// <summary>
/// The original's rules: a queen is any character whose names contain "queen", "princess" or "mother"; a "mechanical" one pays oil (blood) 70 /
/// 100 / 100 and shows LOW OIL below 50, the others pay hunger 1.30 / 2.30 / 2.30 and show TOO HUNGRY below 1.00; her line's templates by
/// <see cref="LineOf"/>; she is knocked out 60 s; the popup 176 wide, hidden after 10 frames off it.
/// </summary>
sealed class UweHive : BirthVariant
{
    /// <summary>
    /// One queen line's worker, soldier and prince templates (record numbers in UWE Hive Queen Birth.mod).
    /// </summary>
    sealed record Line(int Worker, int Soldier, int Prince);

    static readonly Line WestSouth = new(10, 11, 12), Midland = new(13, 14, 15), Northern = new(16, 17, 18), Mechanical = new(19, 20, 21);

    static readonly Line Mist = new(22, 23, 24), Western = new(34, 33, 32), Southern = new(37, 36, 35), MotherOfAll = new(41, 40, 39);

    static readonly Line[] Lines = [WestSouth, Midland, Northern, Mechanical, Mist, Western, Southern, MotherOfAll];

    public override string LogName => "QueenBirth";

    public override float QueenKnockout => 60;

    public override float MenuWidth => 176;

    public override IReadOnlyList<string> Templates { get; } =
        [.. Lines.SelectMany(l => new[] { Id(l.Worker), Id(l.Soldier), Id(l.Prince) })];

    public override int HideFrames(bool hovered) => 10;

    public override BirthPlan? Plan(string pool)
    {
        if (!NamePool.HasAny(pool, "queen", "princess", "mother")) return null;

        var line = LineOf(pool);
        if (!pool.Contains("mechanical", StringComparison.Ordinal))
        {
            return new(BirthResource.Hunger, 1.00f, "TOO HUNGRY",
                [Kind(0, "WORKER DRONE (130)", line.Worker, 1.30f), Kind(1, "SOLDIER DRONE (230)", line.Soldier, 2.30f),
                 Kind(2, "HIVE PRINCE (230)", line.Prince, 2.30f)]);
        }

        return new(BirthResource.Blood, 50, "LOW OIL",
            [Kind(0, "WORKER DRONE (70 OIL)", line.Worker, 70), Kind(1, "SOLDIER DRONE (100 OIL)", line.Soldier, 100),
             Kind(2, "HIVE PRINCE (100 OIL)", line.Prince, 100)]);
    }

    /// <summary>
    /// The queen's line, by the first of these her names contain: "mother of all", "midland", "northern", "mechanical", "mist",
    /// "westsouth" or "west south", "western" or "west ", "southern" or "south "; else WestSouth.
    /// </summary>
    static Line LineOf(string pool)
    {
        if (pool.Contains("mother of all", StringComparison.Ordinal)) return MotherOfAll;
        if (pool.Contains("midland", StringComparison.Ordinal)) return Midland;
        if (pool.Contains("northern", StringComparison.Ordinal)) return Northern;
        if (pool.Contains("mechanical", StringComparison.Ordinal)) return Mechanical;
        if (pool.Contains("mist", StringComparison.Ordinal)) return Mist;
        if (NamePool.HasAny(pool, "westsouth", "west south")) return WestSouth;
        if (NamePool.HasAny(pool, "western", "west ")) return Western;
        if (NamePool.HasAny(pool, "southern", "south ")) return Southern;

        return WestSouth;
    }

    static BirthKind Kind(int index, string caption, int record, float cost) => new(index, caption, Id(record), cost);

    static string Id(int record) => $"{record}-UWE Hive Queen Birth.mod";
}
