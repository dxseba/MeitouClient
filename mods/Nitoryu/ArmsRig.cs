using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Data.Characters;

namespace Meitou.Nitoryu;

/// <summary>
/// The original's arms rig (its pose engine's rig builder): a skeleton's mirror partners, the body's mirror plane, each bone's mirror correction
/// and the masks and chains the per-frame pose (<see cref="ArmsPose"/>) works with, all from the binding pose.
/// <para>
/// The mirror is one plane in model space: its normal n runs from the right upper arm to the left one (normalised), through their midpoint m. A
/// rotation reflects as refl(w, v) = (w, 2(v·n)n - v), a position as R(p) = p - 2(p·n)n. Each bone has a correction corr = refl(Q_partner)⁻¹ Q
/// (the binding model rotations) and A = corr_parent⁻¹; a bone posed from its partner's local rotation q and position p takes
/// A refl(q) corr and A R(p), which in model space is the partner's pose mirrored through the plane.
/// </para>
/// <para>
/// <b>Verified</b> (a scratch check against <c>male_skeleton</c> and <c>female_skeleton</c> through <c>OgreSkeletonReader</c>): both build, and the
/// binding pose mirrored bone by bone is the binding pose (see the remarks on <see cref="Build"/>).
/// </para>
/// </summary>
sealed class ArmsRig
{
    #region Rig

    /// <summary>
    /// The most bones the original's rig takes.
    /// </summary>
    const int MaxBones = 256;

    /// <summary>
    /// The symmetry the binding pose must keep: no reflected bone further than this share of the shoulders' span from its partner.
    /// </summary>
    const float MaxAsymmetry = 0.1f;

    static readonly ConditionalWeakTable<SkeletonRig, ArmsRig> Table = [];

    /// <summary>
    /// The skeleton's rig, built once (<see cref="Failure"/> says when it cannot be).
    /// </summary>
    public static ArmsRig Of(SkeletonRig rig) => Table.GetValue(rig, static r => Build(r));

    /// <summary>
    /// Why the rig was refused (the original's log keys <c>arms_rig_missing_bones</c>, <c>arms_rig_asymmetric</c>, <c>arms_rig_span</c>,
    /// <c>arms_rig_bones</c>); null when it was built.
    /// </summary>
    public string? Failure;

    /// <summary>
    /// The handles (the rig's bone count).
    /// </summary>
    public int Count;

    /// <summary>
    /// Each bone's parent (-1 for a root) and mirror partner (itself for a centre bone and the props).
    /// </summary>
    public int[] Parent = [], Partner = [];

    /// <summary>
    /// Each bone's side: 1 the right arm (from <c>R Clavicle</c> down), 2 the left arm, 3 the three spine bones, 0 the rest.
    /// </summary>
    public byte[] Side = [];

    /// <summary>
    /// The masks: the upper body (an arm or a spine bone, the neck and the head), the legs (the root, the pelvis, the thighs, calves, feet and
    /// <c>Toe0</c>s) and the torso (the spine, the clavicles, the neck and the head).
    /// </summary>
    public bool[] Upper = [], Legs = [], Torso = [];

    /// <summary>
    /// Each bone's binding local rotation and position, its mirror correction (<c>corr</c>) and its parent's correction inverted (<c>A</c>).
    /// </summary>
    public Quaternion[] BindRot = [], Corr = [], ParentCorrInverse = [];

    /// <summary>
    /// See <see cref="BindRot"/>.
    /// </summary>
    public Vector3[] BindPos = [];

    /// <summary>
    /// The mirror plane's normal (toward the character's left) and a point on it, and the body's up (head over pelvis, off the plane), all in
    /// model space.
    /// </summary>
    public Vector3 Normal;

    /// <summary>
    /// See <see cref="Normal"/>.
    /// </summary>
    public Vector3 Mid;

    /// <summary>
    /// See <see cref="Normal"/>.
    /// </summary>
    public Vector3 Up = Vector3.UnitY;

    /// <summary>
    /// The bones the pose engine names (-1: the skeleton has none).
    /// </summary>
    public int Prop1 = -1, Prop2 = -1, Root = -1, Pelvis = -1, Neck = -1, Head = -1, LUpper = -1, LHand = -1,
        RClavicle = -1, RUpper = -1, RForearm = -1, RHand = -1;

    /// <summary>
    /// <c>Bip01 Spine</c>, <c>Spine1</c> and <c>Spine2</c> (-1 where missing).
    /// </summary>
    public int[] Spine = [-1, -1, -1];

    /// <summary>
    /// Whether <c>L Hand</c> and <c>Prop1</c> hang below <c>L UpperArm</c>.
    /// </summary>
    public bool LHandUnderUpper;

    /// <summary>
    /// See <see cref="LHandUnderUpper"/>.
    /// </summary>
    public bool Prop1UnderUpper;

    /// <summary>
    /// The right arm's chain for the uncross, in the clavicle's parent frame; null when the chain is not one parent after another.
    /// </summary>
    public ArmChain? Chain;

    /// <summary>
    /// Reflects a rotation through the plane: refl(w, v) = (w, 2(v·n)n - v).
    /// </summary>
    public Quaternion Refl(Quaternion q)
    {
        var v = new Vector3(q.X, q.Y, q.Z);
        var r = 2 * Vector3.Dot(v, Normal) * Normal - v;
        return new Quaternion(r, q.W);
    }

    /// <summary>
    /// Reflects a direction through the plane: R(p) = p - 2(p·n)n.
    /// </summary>
    public Vector3 Reflect(Vector3 p) => p - 2 * Vector3.Dot(p, Normal) * Normal;

    /// <summary>
    /// Bone <paramref name="i"/>'s local rotation as its partner's local rotation <paramref name="partner"/> mirrored: A refl(q) corr.
    /// </summary>
    public Quaternion MirroredRotation(int i, Quaternion partner) =>
        Quaternion.Normalize(ParentCorrInverse[i] * Refl(partner) * Corr[i]);

    /// <summary>
    /// Bone <paramref name="i"/>'s local position as its partner's local position <paramref name="partner"/> mirrored: A R(p).
    /// </summary>
    public Vector3 MirroredPosition(int i, Vector3 partner) => Vector3.Transform(Reflect(partner), ParentCorrInverse[i]);

    #endregion

    #region Build

    /// <summary>
    /// The rig of <paramref name="skeleton"/>, the original's steps in order: bones and partners, the required bones, the binding pose in model
    /// space, the plane, the symmetry test, the corrections, then the sides, masks, up and the right arm's chain.
    /// <para>
    /// <b>Verified</b> (scratch check, <c>male_skeleton.skeleton</c> and <c>female_skeleton.skeleton</c>): each bone's binding local rotation
    /// mirrored from its partner's is its own (props aside), and every arm bone's position is its own within 0.03 units (the toes' within
    /// 0.033).
    /// </para>
    /// </summary>
    public static ArmsRig Build(SkeletonRig skeleton)
    {
        var rig = new ArmsRig();
        if (skeleton.BoneCount > MaxBones)
        {
            rig.Failure = "arms_rig_bones";
            return rig;
        }

        rig.Bones(skeleton);
        if (rig.MissingBones(skeleton)) return rig;

        var (model, at) = BindModel(skeleton);
        if (!rig.Plane(at) || !rig.Symmetric(at)) return rig;

        rig.Corrections(skeleton, model);
        rig.Sides(skeleton);
        rig.Masks(skeleton);
        rig.UpVector(at);
        rig.ArmChainOf(skeleton, model, at);
        return rig;
    }

    /// <summary>
    /// Each bone's parent, binding local transform and mirror partner: the first <c> L </c> of its name swapped for <c> R </c> (or the reverse);
    /// a name with no partner mirrors itself (the props are paired in <see cref="MissingBones"/>).
    /// </summary>
    void Bones(SkeletonRig skeleton)
    {
        Count = skeleton.BoneCount;
        Parent = [.. skeleton.Parent];
        Partner = new int[Count];
        BindRot = new Quaternion[Count];
        BindPos = new Vector3[Count];
        for (int h = 0; h < Count; h++)
        {
            var bone = skeleton.ByHandle[h];
            BindRot[h] = bone?.Orientation ?? Quaternion.Identity;
            BindPos[h] = bone?.Position ?? Vector3.Zero;
            Partner[h] = bone is null ? h : skeleton.Handle(PartnerName(bone.Name)) ?? h;
        }
    }

    /// <summary>
    /// The name with its first <c> L </c> swapped for <c> R </c> or the reverse; the props' own.
    /// </summary>
    static string PartnerName(string name)
    {
        if (name is "Bip01 Prop1" or "Bip01 Prop2") return name;

        int left = name.IndexOf(" L ", StringComparison.Ordinal);
        if (left >= 0) return string.Concat(name.AsSpan(0, left), " R ", name.AsSpan(left + 3));

        int right = name.IndexOf(" R ", StringComparison.Ordinal);
        return right >= 0 ? string.Concat(name.AsSpan(0, right), " L ", name.AsSpan(right + 3)) : name;
    }

    /// <summary>
    /// The bones the rig needs (the props, both clavicles, upper arms and hands) and the optional ones it records; true (and the failure set)
    /// when a needed one is missing.
    /// </summary>
    bool MissingBones(SkeletonRig skeleton)
    {
        int Find(string name) => skeleton.Handle(name) ?? -1;

        (Prop1, Prop2, Root, Pelvis, Neck, Head) = (Find("Bip01 Prop1"), Find("Bip01 Prop2"), Find("Bip01"), Find("Bip01 Pelvis"),
            Find("Bip01 Neck"), Find("Bip01 Head"));
        (LUpper, LHand, RClavicle, RUpper, RForearm, RHand) = (Find("Bip01 L UpperArm"), Find("Bip01 L Hand"), Find("Bip01 R Clavicle"),
            Find("Bip01 R UpperArm"), Find("Bip01 R Forearm"), Find("Bip01 R Hand"));
        Spine = [Find("Bip01 Spine"), Find("Bip01 Spine1"), Find("Bip01 Spine2")];
        int leftClavicle = Find("Bip01 L Clavicle");
        bool missing = Prop1 < 0 || Prop2 < 0 || leftClavicle < 0 || RClavicle < 0 || LUpper < 0 || RUpper < 0 || LHand < 0 || RHand < 0;
        if (missing)
        {
            Failure = "arms_rig_missing_bones";
            return true;
        }

        // The props have no partner by name and an identity correction; the pose drives each one as the other's mirror (Prop1, the second
        // blade's bone, as Prop2's, the main one's): their binding offsets from the hands differ (Prop1 sits 3.67 units off the left hand,
        // Prop2 0.28 off the right one), so a prop mirrored from itself would leave the hand.
        (Partner[Prop1], Partner[Prop2]) = (Prop2, Prop1);
        return false;
    }

    /// <summary>
    /// The binding pose in model space, parents first: Q = Q_parent q and P = P_parent + Q_parent p.
    /// </summary>
    static (Quaternion[] Model, Vector3[] At) BindModel(SkeletonRig skeleton)
    {
        int n = skeleton.BoneCount;
        var model = new Quaternion[n];
        var at = new Vector3[n];
        foreach (int h in skeleton.Order)
        {
            var bone = skeleton.ByHandle[h]!;
            int parent = skeleton.Parent[h];
            var q = parent < 0 ? Quaternion.Identity : model[parent];
            var p = parent < 0 ? Vector3.Zero : at[parent];
            model[h] = Quaternion.Normalize(q * bone.Orientation);
            at[h] = p + Vector3.Transform(bone.Position, q);
        }

        return (model, at);
    }

    /// <summary>
    /// The mirror plane through the upper arms: normal from the right one to the left, through their midpoint; false under a span of 1e-4.
    /// </summary>
    bool Plane(Vector3[] at)
    {
        var across = at[LUpper] - at[RUpper];
        float span = across.Length();
        if (span < 1e-4f)
        {
            Failure = "arms_rig_span";
            return false;
        }

        Normal = across / span;
        Mid = (at[LUpper] + at[RUpper]) / 2;
        return true;
    }

    /// <summary>
    /// The symmetry test: every bone with a partner of its own lies within 0.1 x the span of its partner reflected through the plane.
    /// </summary>
    bool Symmetric(Vector3[] at)
    {
        float span = (at[LUpper] - at[RUpper]).Length();
        float worst = 0;
        for (int h = 0; h < Count; h++)
        {
            int m = Partner[h];
            if (m == h || h == Prop1 || h == Prop2) continue;

            var reflected = at[m] - 2 * Vector3.Dot(at[m] - Mid, Normal) * Normal;
            worst = MathF.Max(worst, (reflected - at[h]).Length());
        }

        if (worst <= MaxAsymmetry * span) return true;

        Failure = "arms_rig_asymmetric";
        return false;
    }

    /// <summary>
    /// Each bone's correction corr = refl(Q_partner)⁻¹ Q (identity for the props) and A = corr_parent⁻¹ (identity for a root).
    /// </summary>
    void Corrections(SkeletonRig skeleton, Quaternion[] model)
    {
        Corr = new Quaternion[Count];
        ParentCorrInverse = new Quaternion[Count];
        for (int h = 0; h < Count; h++)
        {
            bool prop = h == Prop1 || h == Prop2 || skeleton.ByHandle[h] is null;
            Corr[h] = prop ? Quaternion.Identity : Quaternion.Normalize(Quaternion.Inverse(Refl(model[Partner[h]])) * model[h]);
        }

        for (int h = 0; h < Count; h++)
        {
            ParentCorrInverse[h] = Parent[h] < 0 ? Quaternion.Identity : Quaternion.Inverse(Corr[Parent[h]]);
        }
    }

    /// <summary>
    /// The sides: 1 below the right clavicle (itself included), 2 below the left one, 3 the spine bones.
    /// </summary>
    void Sides(SkeletonRig skeleton)
    {
        Side = new byte[Count];
        int leftClavicle = skeleton.Handle("Bip01 L Clavicle")!.Value;
        for (int h = 0; h < Count; h++)
        {
            if (Below(h, RClavicle)) Side[h] = 1;
            else if (Below(h, leftClavicle)) Side[h] = 2;
        }

        foreach (int s in Spine)
        {
            if (s >= 0) Side[s] = 3;
        }

        LHandUnderUpper = Below(LHand, LUpper);
        Prop1UnderUpper = Below(Prop1, LUpper);
    }

    /// <summary>
    /// The upper, legs and torso masks.
    /// </summary>
    void Masks(SkeletonRig skeleton)
    {
        Upper = new bool[Count];
        Legs = new bool[Count];
        Torso = new bool[Count];
        int leftClavicle = skeleton.Handle("Bip01 L Clavicle")!.Value;
        for (int h = 0; h < Count; h++)
        {
            string name = skeleton.ByHandle[h]?.Name ?? "";
            bool neckOrHead = h == Neck || h == Head;
            Upper[h] = Side[h] != 0 || neckOrHead;
            Torso[h] = Side[h] == 3 || h == RClavicle || h == leftClavicle || neckOrHead;
            Legs[h] = h == Root || h == Pelvis || IsLeg(name);
        }
    }

    static bool IsLeg(string name)
    {
        if (!name.StartsWith("Bip01 L ", StringComparison.Ordinal) && !name.StartsWith("Bip01 R ", StringComparison.Ordinal)) return false;

        return name.Contains("Thigh", StringComparison.Ordinal) || name.Contains("Calf", StringComparison.Ordinal)
            || name.Contains("Foot", StringComparison.Ordinal) || name.Contains("Toe0", StringComparison.Ordinal);
    }

    /// <summary>
    /// The body's up: head over pelvis with its part along the normal taken out, normalised (unit Y when too short).
    /// </summary>
    void UpVector(Vector3[] at)
    {
        if (Head < 0 || Pelvis < 0) return;

        var up = at[Head] - at[Pelvis];
        up -= Vector3.Dot(up, Normal) * Normal;
        if (up.LengthSquared() > 1e-8f) Up = Vector3.Normalize(up);
    }

    /// <summary>
    /// The right arm's chain (clavicle, upper arm, forearm, hand, each the parent of the next, the clavicle under a parent) and its axes in the
    /// clavicle's parent frame.
    /// </summary>
    void ArmChainOf(SkeletonRig skeleton, Quaternion[] model, Vector3[] at)
    {
        if (RForearm < 0 || Parent[RUpper] != RClavicle || Parent[RForearm] != RUpper || Parent[RHand] != RForearm) return;

        int frame = Parent[RClavicle];
        if (frame < 0) return;

        var inverse = Quaternion.Inverse(model[frame]);
        var n = Vector3.Normalize(Vector3.Transform(Normal, inverse));
        var u = Vector3.Transform(Up, inverse);
        u -= Vector3.Dot(u, n) * n;
        if (u.LengthSquared() < 1e-8f) return;

        u = Vector3.Normalize(u);
        float lateral = Vector3.Dot(Normal, at[RUpper] - Mid);
        Chain = new ArmChain(n * lateral, u, Vector3.Cross(u, n));
    }

    bool Below(int h, int root)
    {
        for (int b = h; b >= 0; b = Parent[b])
        {
            if (b == root) return true;
        }

        return false;
    }

    #endregion
}

/// <summary>
/// The right arm's axes in its clavicle's parent frame: the lateral axis scaled by the right shoulder's signed offset from the plane (so a·x
/// measures how far to the right in shoulder units), the body's up off the plane, and forward (up × normal).
/// </summary>
sealed record ArmChain(Vector3 Lateral, Vector3 Up, Vector3 Forward);
