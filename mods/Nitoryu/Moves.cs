using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Combat;

namespace Meitou.Nitoryu;

/// <summary>
/// The original's <c>nitoryu move</c> kinds (its <c>FCS.md</c>, read in the DLL's technique loader).
/// </summary>
enum MoveKind
{
    None = 0,
    /// <summary>A strike on the second blade's turn (an impact with <c>limb</c> 1 is a main-blade one).</summary>
    Strike = 1,
    /// <summary>A twin strike: one right-arm and one left-arm impact.</summary>
    Twin = 2,
    /// <summary>A special on a staggering enemy, one under full pressure, or just after a block.</summary>
    Finisher = 3,
    /// <summary>A special from a distance (<c>nitoryu min gap</c> to <c>max gap</c> beyond reach).</summary>
    Opener = 4,
}

/// <summary>
/// One of the private pool's techniques: a COMBAT_TECHNIQUE with <c>nitoryu move</c> set and no weapon flag (<c>animal</c> ATTACK_NULL, so the
/// game never picks it), by its index in the combat system's list, with the original's fields.
/// </summary>
sealed record Move(int Index, CombatTechnique Tech, MoveKind Kind)
{
    public bool BaseStrike { get; init; }
    public bool NeedsClip { get; init; }
    /// <summary>The original's own track laid over the technique (<c>nitoryu clip</c>), or null.</summary>
    public string? Track { get; init; }
    public int CooldownMs { get; init; }
    public float MinGap { get; init; }
    public float MaxGap { get; init; }
    public float Roll { get; init; } = 1;
    /// <summary>The X cut: a finisher by the original's rules though its record says twin.</summary>
    public bool XCut { get; init; }
    /// <summary>The <c>nitoryu clip</c> field as written (its <c>[Animations]</c> switch), empty for none.</summary>
    public string Clip { get; init; } = "";
    /// <summary><c>nitoryu echo</c>: every impact is followed by a hit of the second blade.</summary>
    public bool Echo { get; init; }
    /// <summary><c>nitoryu weight</c> (0 or more) and <c>nitoryu weight high</c> (below 0: unset), the even pick's weights.</summary>
    public float Weight { get; init; } = 1;
    public float WeightHigh { get; init; } = -1;
    /// <summary>The <c>nitoryu move weapons</c> category bits; 0 = every pair.</summary>
    public int WeaponMask { get; init; }
    /// <summary>The technique uses the right arm only (<c>use R arm</c> on, <c>use L arm</c> off): the main-hand pick's.</summary>
    public bool RightArmOnly => Tech.UseRightArm && !Tech.UseLeftArm;
    /// <summary>The original's built-in move this one is, by its clip (9 the Cross, 10 the Dash slash, 12 the Spin, 49 the big chop), else 0.</summary>
    public int BuiltIn => Clip switch { "x_cut" => 9, "dash_slash" => 10, "spin" => 12, "big_chop" => 49, _ => 0 };

    /// <summary>Hits with both blades: the original's twin, finisher and opener kinds.</summary>
    public bool BothBlades => Kind is MoveKind.Twin or MoveKind.Finisher or MoveKind.Opener;

    /// <summary>A special: a finisher or an opener.</summary>
    public bool Special => Kind is MoveKind.Finisher or MoveKind.Opener;

    /// <summary>The even pick's weight at <paramref name="tier"/>: <c>weight high</c> from rank 3 when set, else a base strike's weight x
    /// <paramref name="baseStrikeHigh"/>, else <c>weight</c>.</summary>
    public float WeightAt(int tier, float baseStrikeHigh) =>
        tier < 3 ? Weight : WeightHigh >= 0 ? WeightHigh : BaseStrike ? Weight * baseStrikeHigh : Weight;

    /// <summary>Whether any impact is the second blade's (<c>limb</c> 0, the left arm).</summary>
    public bool UsesSecondBlade
    {
        get
        {
            for (int blow = 1; blow <= Tech.Blows; blow++)
            {
                if (Tech.LimbOf(blow) == 0) return true;
            }

            return false;
        }
    }

}

/// <summary>The private pool of a world's combat techniques.</summary>
sealed class MovePool
{
    public IReadOnlyList<Move> All { get; }

    /// <summary>
    /// The specials' registry: the finishers and openers, at most 12, by <c>chance</c> descending, ties by <c>max gap</c> ascending (the order the
    /// original tries them in).
    /// </summary>
    public IReadOnlyList<Move> Specials { get; }

    readonly Dictionary<int, Move> _byIndex;

    MovePool(List<Move> moves)
    {
        All = moves;
        _byIndex = moves.ToDictionary(m => m.Index);
        Specials = [.. moves.Where(m => m.Special).OrderByDescending(m => m.Tech.Chance).ThenBy(m => m.MaxGap).Take(12)];
    }

    public Move? Of(int techniqueIndex) => _byIndex.GetValueOrDefault(techniqueIndex);

    /// <summary>
    /// The pool of <paramref name="techniques"/>: records with <c>nitoryu move</c> 1 to 4 and no weapon flag (a record that keeps one is ignored, as
    /// the original's log says), not disabled.
    /// </summary>
    public static MovePool Build(GameDatabase db, IReadOnlyList<CombatTechnique> techniques)
    {
        var moves = new List<Move>();
        for (int i = 0; i < techniques.Count; i++)
        {
            var t = techniques[i];
            if (t.Disabled || WeaponFlags(t) != WeaponKinds.None || db.Find(t.StringId) is not { } r) continue;

            int kind = r.GetInt("nitoryu move");
            if (kind is < 1 or > 4) continue;

            moves.Add(FromRecord(i, t, (MoveKind)kind, r));
        }

        return new MovePool(moves);
    }

    /// <summary>
    /// The weapon type flags of a technique. <c>1 handed</c> is left out: the shipped moves all set it, and the game does not match it against the
    /// weapon either.
    /// </summary>
    static WeaponKinds WeaponFlags(CombatTechnique t) => t.Kinds & ~WeaponKinds.OneHanded;

    static Move FromRecord(int index, CombatTechnique t, MoveKind kind, GameRecord r)
    {
        string clip = r.GetString("nitoryu clip");

        // The Cross (x_cut) is the original's built-in finisher (id 9), though its record says twin.
        if (clip == "x_cut") kind = MoveKind.Finisher;
        return new Move(index, t, kind)
        {
            BaseStrike = r.GetBool("nitoryu base strike"),
            NeedsClip = r.GetBool("nitoryu needs clip"),
            Track = clip.Length > 0 ? NitoryuData.TrackOf(clip) : null,
            CooldownMs = Math.Max(0, r.GetInt("nitoryu cooldown ms")),
            MinGap = r.GetFloat("nitoryu min gap"),
            MaxGap = r.GetFloat("nitoryu max gap"),
            Roll = Math.Clamp(r.GetFloat("nitoryu roll", 1), 0, 1),
            XCut = clip == "x_cut",
            Clip = clip,
            Echo = r.GetBool("nitoryu echo"),
            Weight = MathF.Max(0, r.GetFloat("nitoryu weight", 1)),
            WeightHigh = r.GetFloat("nitoryu weight high", -1),
            WeaponMask = Mask(r.GetString("nitoryu move weapons")),
        };
    }

    /// <summary>The category bits of a <c>nitoryu move weapons</c> list (each number 0 to 31).</summary>
    static int Mask(string list)
    {
        int mask = 0;
        foreach (string part in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out int c) && c is >= 0 and <= 31) mask |= 1 << c;
        }

        return mask;
    }
}
