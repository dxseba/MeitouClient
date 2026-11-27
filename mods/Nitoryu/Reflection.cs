using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Data.Characters;

namespace Meitou.Nitoryu;

/// <summary>
/// A skeleton's left-right reflection, bone by bone, as the original's pose engine mirrors the body.
/// <para>
/// Each <c>L</c> bone's local binding is its <c>R</c> partner's reflected, and a centre bone's its own, through the body's side axis as seen in
/// the parent's frame and in the bone's own. A reflection S of a rotation R between frames with side axes a and b is S<sub>a</sub> R S<sub>b</sub>:
/// R conjugated by S<sub>a</sub> (its quaternion's components off axis a negated) and, when a and b differ, a half turn about the third axis; a
/// position flips its component on the parent's axis. A key (applied after the binding rotation) is conjugated by S<sub>b</sub> alone.
/// </para>
/// <para>
/// The axes are found per rig from its binding pose, parents first: the bone's own axis is the one under which the partner's reflected binding
/// is its own. <b>Verified</b> (a scratch check against <c>male_skeleton</c> and <c>female_skeleton</c>): every bone but the toe nubs and the
/// props resolves (local Y from the pelvis down, Z for <c>Bip01</c>); a right arm posed at random and reflected onto the left puts every left joint
/// on the right one's mirror image through the model's side plane (within 0.0001), and <c>desperate attack</c> posed mirrored is the plain pose
/// reflected within 0.1 unit (<c>Bip01</c>'s binding sits 0.045 off centre).
/// </para>
/// </summary>
sealed class Reflection
{
    static readonly ConditionalWeakTable<SkeletonRig, Reflection> Table = [];

    /// <summary>Each bone's mirror bone (itself for a centre bone); -1 where the reflection does not hold.</summary>
    public readonly int[] Partner;

    /// <summary>Each bone's side axis (0 X, 1 Y, 2 Z) in its parent's frame and in its own.</summary>
    readonly int[] _parentAxis, _ownAxis;

    Reflection(SkeletonRig rig)
    {
        int n = rig.ByHandle.Length;
        Partner = new int[n];
        _parentAxis = new int[n];
        _ownAxis = new int[n];
        int model = Axis(rig.SideAxis);
        foreach (int h in rig.Order) Resolve(rig, h, model);
    }

    /// <summary>
    /// The bone's side axes and partner, its parent's resolved first: the axis in its own frame is the one under which the partner's reflected
    /// binding is the bone's own (the geometric side axis tried first); a bone with none keeps that guess and no partner.
    /// </summary>
    void Resolve(SkeletonRig rig, int h, int model)
    {
        _parentAxis[h] = rig.Parent[h] is >= 0 and var parent ? _ownAxis[parent] : model;
        int guess = Axis(Vector3.Transform(rig.SideAxis, rig.BindRotationInverse[h]));
        int p = PartnerOf(rig, h);
        Partner[h] = -1;
        foreach (int axis in (int[])[guess, (guess + 1) % 3, (guess + 2) % 3])
        {
            _ownAxis[h] = axis;
            if (!Holds(rig, h, p)) continue;

            Partner[h] = p;
            return;
        }

        _ownAxis[h] = guess;
    }

    public static Reflection Of(SkeletonRig rig) => Table.GetValue(rig, static r => new Reflection(r));

    /// <summary>A bone's full local rotation, taken from its partner's.</summary>
    public Quaternion Rotation(int h, Quaternion partner)
    {
        var q = Conjugate(partner, _parentAxis[h]);
        return _parentAxis[h] == _ownAxis[h] ? q : Quaternion.Normalize(q * HalfTurn(3 - _parentAxis[h] - _ownAxis[h]));
    }

    /// <summary>A key's rotation (applied after the binding one, in the bone's own frame), taken from its partner's key.</summary>
    public Quaternion KeyRotation(int h, Quaternion partner) => Conjugate(partner, _ownAxis[h]);

    /// <summary>A local position or a key's translation (both in the parent's frame), taken from its partner's.</summary>
    public Vector3 Position(int h, Vector3 partner) => Flip(partner, _parentAxis[h]);

    /// <summary>Whether reflecting the partner's binding gives the bone's own (rotation and position within a small tolerance).</summary>
    bool Holds(SkeletonRig rig, int h, int p)
    {
        if (rig.ByHandle[h] is not { } bone || rig.ByHandle[p] is not { } other) return false;
        var q = Rotation(h, other.Orientation);
        float dq = MathF.Min((q - bone.Orientation).Length(), (q + bone.Orientation).Length());
        float dp = (Position(h, other.Position) - bone.Position).Length();
        return dq < 0.02f && dp < 0.02f + 0.01f * bone.Position.Length();
    }

    /// <summary>The bone with <c>L</c> and <c>R</c> swapped in its name, itself for a centre bone.</summary>
    static int PartnerOf(SkeletonRig rig, int h)
    {
        string name = rig.ByHandle[h]?.Name ?? "";
        string other = name.Contains(" L ", StringComparison.Ordinal) ? name.Replace(" L ", " R ", StringComparison.Ordinal)
            : name.Contains(" R ", StringComparison.Ordinal) ? name.Replace(" R ", " L ", StringComparison.Ordinal)
            : name.EndsWith(" L", StringComparison.Ordinal) ? name[..^2] + " R"
            : name.EndsWith(" R", StringComparison.Ordinal) ? name[..^2] + " L"
            : name;
        return rig.Handle(other) ?? h;
    }

    static int Axis(Vector3 v)
    {
        var a = Vector3.Abs(v);
        return a.X >= a.Y && a.X >= a.Z ? 0 : a.Y >= a.Z ? 1 : 2;
    }

    static Quaternion Conjugate(Quaternion q, int axis) => axis switch
    {
        0 => new Quaternion(q.X, -q.Y, -q.Z, q.W),
        1 => new Quaternion(-q.X, q.Y, -q.Z, q.W),
        _ => new Quaternion(-q.X, -q.Y, q.Z, q.W),
    };

    static Vector3 Flip(Vector3 v, int axis) => axis switch
    {
        0 => new Vector3(-v.X, v.Y, v.Z),
        1 => new Vector3(v.X, -v.Y, v.Z),
        _ => new Vector3(v.X, v.Y, -v.Z),
    };

    static Quaternion HalfTurn(int axis) => axis switch
    {
        0 => new Quaternion(1, 0, 0, 0),
        1 => new Quaternion(0, 1, 0, 0),
        _ => new Quaternion(0, 0, 1, 0),
    };
}
