using System.Runtime.CompilerServices;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;

namespace Meitou.Nitoryu;

/// <summary>
/// A rig's pose-engine clips (<see cref="ClipTable"/>), taken from the original's skeletons the races link (<see cref="NitoryuData"/>) and
/// applied by bone handle, and for each full-body attack clip whether it keeps its legs: its length within 5 % of its timing base's (the
/// original's <c>attack_clip_upper_only</c> otherwise).
/// </summary>
sealed class ArmsClips
{
    /// <summary>
    /// How far a full-body attack clip's length may be off its base's and still drive the legs.
    /// </summary>
    const float BaseTolerance = 0.05f;

    static readonly ConditionalWeakTable<SkeletonRig, ArmsClips> Table = [];

    /// <summary>
    /// The skeleton animation each base ANIMATION record plays (its <c>anim name</c>), set from the data at start.
    /// </summary>
    static Dictionary<string, string> s_bases = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Each clip by index (null: the rig has none), and whether it may drive the legs and the root.
    /// </summary>
    public readonly AnimationClip?[] Clips = new AnimationClip?[ClipTable.All.Length];

    /// <summary>
    /// See <see cref="Clips"/>.
    /// </summary>
    public readonly bool[] FullBody = new bool[ClipTable.All.Length];

    ArmsClips(SkeletonRig rig)
    {
        for (int c = 0; c < Clips.Length; c++)
        {
            var row = ClipTable.All[c];
            Clips[c] = rig.Clip(row.Track);
            FullBody[c] = row.FullBody && Clips[c] is { } clip && MatchesBase(rig, row, clip);
        }
    }

    public static ArmsClips Of(SkeletonRig rig) => Table.GetValue(rig, static r => new ArmsClips(r));

    /// <summary>
    /// Reads the base records' animations from <paramref name="db"/>.
    /// </summary>
    public static void Load(GameDatabase db)
    {
        var bases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in ClipTable.All)
        {
            if (row.Base.Length == 0 || bases.ContainsKey(row.Base)) continue;

            var record = db.OfType(FcsRecordType.Animation).FirstOrDefault(r => r.Name == row.Base);
            string anim = record?.GetString("anim name") ?? "";
            bases[row.Base] = anim.Length > 0 ? anim : row.Base;
        }

        s_bases = bases;
    }

    static bool MatchesBase(SkeletonRig rig, PoseClip row, AnimationClip clip)
    {
        if (row.Base.Length == 0) return true;
        if (rig.Clip(s_bases.GetValueOrDefault(row.Base, row.Base)) is not { Length: > 0 } timing) return false;

        return MathF.Abs(clip.Length - timing.Length) <= BaseTolerance * timing.Length;
    }
}
