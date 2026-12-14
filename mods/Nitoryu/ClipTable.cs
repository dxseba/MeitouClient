namespace Meitou.Nitoryu;

/// <summary>
/// One of the original's 69 pose-engine clips: its track (the ANIMATION record name, the same in <c>Nitoryu_L3_male.skeleton</c> and
/// <c>_female</c>), its <c>[Animations]</c> switch, whether it may drive the legs and the root (full body), and the vanilla clip a full-body
/// attack clip must match in length within 5 % to keep its legs (empty: none).
/// </summary>
readonly record struct PoseClip(string Track, string Switch, bool FullBody, string Base = "");

/// <summary>
/// The original's clip table (its <c>.rdata</c> table of 69 rows, transcribed as data: index, record, switch, full-body flag, timing base) and
/// the index sets its pose engine keys behaviour on. <b>Verified</b> against the track names of <c>Nitoryu_L3_male.skeleton</c> (all 69 present).
/// </summary>
static class ClipTable
{
    public const int HighBlock = 0, ScissorBlock = 1, DualDraw = 2, DualDrawHip = 5, RunTrail = 6, MainBlock = 11, MainBlockImpact = 12;
    public const int OffhandBlock = 13, AngledLeft = 15, AngledRight = 16, AngledLeftImpact = 17, AngledRightImpact = 18;
    public const int OverheadBlock = 19, OverheadBlockImpact = 20, HitTaken = 21, DualSheathe = 22, DualSheatheHip = 23, Chiburi = 24;
    public const int ChiburiHip = 25, FirstStance = 26, BackGuardLow = 42, BackGuardLowMain = 43, BackGuardHigh = 44, BackGuardHighMain = 45;
    public const int FirstRunStance = 52, FirstJogStance = 57, JogTrail = 60, BackGuardLowHeld = 61, BackGuardLowHeldHit = 62;
    public const int BackGuardHighHeld = 63, BackGuardHighHeldHit = 64;

    /// <summary>
    /// The rows by index.
    /// </summary>
    public static readonly PoseClip[] All =
    [
        new("nitoryu block left", "high_block", true), new("nitoryu scissor block", "scissor_block", false),
        new("nitoryu dual draw", "dual_draw", false), new("nitoryu x cut", "x_cut", true, "chop down static"),
        new("nitoryu dash slash", "dash_slash", true, "flyknee"), new("nitoryu dual draw hip", "dual_draw", false),
        new("nitoryu run trail", "run_hold", false), new("nitoryu spin", "spin", true, "flyknee"),
        new("nitoryu twin sweep", "twin_sweep", true, "chop down static"), new("nitoryu dual block left impact", "dual_block", true),
        new("nitoryu dual block right impact", "dual_block", true), new("nitoryu main block", "main_block_single", false),
        new("nitoryu main block impact", "main_block_single", true), new("nitoryu offhand block", "offhand_block", true),
        new("nitoryu twin body cut", "twin_body_cut", true, "chop left"), new("nitoryu angled block left", "angled_block", false),
        new("nitoryu angled block right", "angled_block", false), new("nitoryu angled block left impact", "angled_block", true),
        new("nitoryu angled block right impact", "angled_block", true), new("nitoryu main overhead block", "main_block", false),
        new("nitoryu main overhead block impact", "main_block", true), new("nitoryu hit taken", "hit_taken", true),
        new("nitoryu dual sheathe", "dual_sheathe", false), new("nitoryu dual sheathe hip", "dual_sheathe", false),
        new("nitoryu chiburi", "dual_chiburi", false), new("nitoryu chiburi hip", "dual_chiburi", false),
        new("nitoryu stance deshi", "idle_stances", true), new("nitoryu stance bushi", "idle_stances", true),
        new("nitoryu stance ronin", "idle_stances", true), new("nitoryu stance kenshi", "idle_stances", true),
        new("nitoryu stance kensei", "idle_stances", true), new("nitoryu one two", "one_two", true, "chop down static"),
        new("nitoryu off backhand", "off_backhand", true, "chop down static"), new("nitoryu off leg cut", "off_leg_cut", true, "chop down static"),
        new("nitoryu double chop", "double_chop", true, "chop down static"), new("nitoryu twin shear", "twin_shear", true, "chop down static"),
        new("nitoryu head wrap", "head_wrap", true, "ma 2strike"), new("nitoryu dual cut", "dual_cut", true, "ma chudan"),
        new("nitoryu off hand cut", "off_hand_cut", true, "chop left"), new("nitoryu main hand cut", "main_hand_cut", true, "chop left"),
        new("nitoryu figure eight", "figure_eight", true, "ma 2strike"), new("nitoryu three cuts", "three_cuts", true, "chop down static"),
        new("nitoryu back guard low", "back_guard", true), new("nitoryu back guard low main", "back_guard", true),
        new("nitoryu back guard high", "back_guard", true), new("nitoryu back guard high main", "back_guard", true),
        new("nitoryu off belly cut", "off_belly_cut", true, "chop down static"), new("nitoryu main chop", "main_chop", true, "chop down static"),
        new("nitoryu off shoulder cut", "off_shoulder_cut", true, "chop down static"),
        new("nitoryu main level cut", "main_level_cut", true, "chop down static"),
        new("nitoryu off high cut", "off_high_cut", true, "chop down static"),
        new("nitoryu main short cut", "main_short_cut", true, "chop down static"), new("nitoryu run stance a", "run_hold", true),
        new("nitoryu run stance b", "run_hold", true), new("nitoryu run stance c", "run_hold", true),
        new("nitoryu big chop", "big_chop", true, "bigchopv2"), new("nitoryu two step", "two_step", true, "downward combo"),
        new("nitoryu jog stance a", "jog_hold", true), new("nitoryu jog stance b", "jog_hold", true), new("nitoryu jog stance c", "jog_hold", true),
        new("nitoryu jog trail", "jog_hold", false), new("nitoryu back guard low main held", "back_guard_hold", true),
        new("nitoryu back guard low main held hit", "back_guard_hold", true), new("nitoryu back guard high main held", "back_guard_hold", true),
        new("nitoryu back guard high main held hit", "back_guard_hold", true), new("nitoryu step cut", "step_cut", true, "ma chudan"),
        new("nitoryu big chop 2", "big_chop_2", true, "bigchopv2"), new("nitoryu our rengeki", "our_rengeki", true, "bigchopv2"),
        new("nitoryu advancing three", "advancing_three", true, "flyknee"),
    ];

    /// <summary>
    /// The clips that swing both blades whatever the move's <c>nitoryu arms</c> (the twin mode).
    /// </summary>
    static readonly HashSet<int> Twin = [4, 7, 8, 14, 35, 36, 40, 41, 56, 66, 67, 68];

    /// <summary>
    /// The clips that carry the root forward (Z) and sideways (X) while they drive it.
    /// </summary>
    static readonly HashSet<int> RootZ = [3, 4, 7, 8, 31, 32, 33, 34, 35, 41, 46, 47, 48, 49, 50, 51, 65, 66, 67, 68];

    /// <summary>
    /// See <see cref="RootZ"/>.
    /// </summary>
    static readonly HashSet<int> RootX = [3, 7, 8, 31, 32, 33, 34, 35, 41, 46, 47, 48, 49, 50, 51, 65];

    /// <summary>
    /// The index of the clip with track <paramref name="track"/>, -1 for none.
    /// </summary>
    public static int IndexOf(string? track) => track is null ? -1 : Array.FindIndex(All, c => c.Track == track);

    /// <summary>
    /// Whether clip <paramref name="clip"/> forces the twin mode.
    /// </summary>
    public static bool ForcesTwin(int clip) => Twin.Contains(clip);

    /// <summary>
    /// Whether the move clip <paramref name="clip"/> moves the root along Z, and along X.
    /// </summary>
    public static bool CarriesZ(int clip) => RootZ.Contains(clip);

    /// <summary>
    /// See <see cref="CarriesZ"/>.
    /// </summary>
    public static bool CarriesX(int clip) => RootX.Contains(clip);

    /// <summary>
    /// The move clips that play at full weight from start to end (dash slash, spin, twin sweep).
    /// </summary>
    public static bool FullWeight(int clip) => clip is 4 or 7 or 8;

    /// <summary>
    /// The held back guards (61 to 64), which loop while the block lasts.
    /// </summary>
    public static bool IsHeld(int clip) => clip is >= BackGuardLowHeld and <= BackGuardHighHeldHit;

    /// <summary>
    /// The clips of a block (the blocks, their impacts, the back guards and their holds).
    /// </summary>
    public static bool IsBlock(int clip) => clip is 0 or 1 or (>= 9 and <= 20) or (>= 42 and <= 45) or (>= 61 and <= 64);
}
