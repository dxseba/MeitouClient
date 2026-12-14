using System.Numerics;
using Meitou.Data.Characters;

namespace Meitou.Nitoryu;

/// <summary>
/// The quaternion and envelope maths the pose engine shares (<see cref="ArmsPose"/>).
/// </summary>
static class PoseMath
{
    /// <summary>
    /// Smoothstep of <paramref name="t"/> clamped to 0..1: t²(3 - 2t).
    /// </summary>
    public static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// Spherical interpolation from <paramref name="a"/> to <paramref name="b"/> as given (no hemisphere flip).
    /// </summary>
    public static Quaternion SlerpRaw(Quaternion a, Quaternion b, float t)
    {
        float cos = Quaternion.Dot(a, b);
        if (cos > 0.9995f || cos < -0.9995f) return Quaternion.Normalize(Quaternion.Lerp(a, b, t));

        float angle = MathF.Acos(Math.Clamp(cos, -1, 1));
        float sin = MathF.Sin(angle);
        float wa = MathF.Sin((1 - t) * angle) / sin;
        float wb = MathF.Sin(t * angle) / sin;
        return Quaternion.Normalize(new Quaternion(a.X * wa + b.X * wb, a.Y * wa + b.Y * wb, a.Z * wa + b.Z * wb, a.W * wa + b.W * wb));
    }

    /// <summary>
    /// Spherical interpolation on the shorter arc.
    /// </summary>
    public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => SlerpRaw(a, Quaternion.Dot(a, b) < 0 ? -b : b, t);

    /// <summary>
    /// A layer's slerp with hemisphere memory: <paramref name="b"/> keeps the sign it had last frame (<paramref name="memory"/>), so a bone never
    /// flips the way it turns between frames; on the first frame, or when the two are opposite (dot below -0.999), the shorter arc.
    /// </summary>
    public static Quaternion KeptSlerp(Quaternion a, Quaternion b, float t, ref Quaternion memory)
    {
        if (memory != default) b = Quaternion.Dot(b, memory) < 0 ? -b : b;
        if (memory == default || Quaternion.Dot(a, b) < -0.999f) b = Quaternion.Dot(a, b) < 0 ? -b : b;

        memory = b;
        return SlerpRaw(a, b, t);
    }

    /// <summary>
    /// The angle in radians between two rotations.
    /// </summary>
    public static float Angle(Quaternion a, Quaternion b) => 2 * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(a, b)), 0, 1));

    /// <summary>
    /// The shortest rotation turning direction <paramref name="from"/> onto <paramref name="to"/> (identity for a zero vector).
    /// </summary>
    public static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        if (from.LengthSquared() < 1e-12f || to.LengthSquared() < 1e-12f) return Quaternion.Identity;

        var a = Vector3.Normalize(from);
        var b = Vector3.Normalize(to);
        float d = Vector3.Dot(a, b);
        if (d > 0.999999f) return Quaternion.Identity;
        if (d < -0.999999f) return HalfTurn(a);

        var axis = Vector3.Cross(a, b);
        return Quaternion.Normalize(new Quaternion(axis, 1 + d));
    }

    static Quaternion HalfTurn(Vector3 a)
    {
        var axis = Vector3.Cross(a, Vector3.UnitX);
        if (axis.LengthSquared() < 1e-6f) axis = Vector3.Cross(a, Vector3.UnitY);

        return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI);
    }

    /// <summary>
    /// Bone <paramref name="h"/>'s model-space rotation and position from the local pose (parents chained; sizes left out).
    /// </summary>
    public static (Quaternion Rotation, Vector3 Position) Model(ArmsRig rig, Quaternion[] rot, Vector3[] pos, int h)
    {
        if (h < 0) return (Quaternion.Identity, Vector3.Zero);

        var (q, p) = Model(rig, rot, pos, rig.Parent[h]);
        return (Quaternion.Normalize(q * rot[h]), p + Vector3.Transform(pos[h], q));
    }

    /// <summary>
    /// A track's key at <paramref name="time"/>: clamped to the first and last keys, linearly interpolated between (rotations by nlerp).
    /// </summary>
    public static (Vector3 Translation, Quaternion Rotation) Sample(BoneTrack track, float time)
    {
        var times = track.Times;
        int last = times.Length - 1;
        if (last == 0 || time <= times[0]) return (track.Translation[0], track.Rotation[0]);
        if (time >= times[last]) return (track.Translation[last], track.Rotation[last]);

        int lo = 0, hi = last;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (times[mid] <= time) lo = mid;
            else hi = mid;
        }

        float f = (time - times[lo]) / MathF.Max(times[hi] - times[lo], 1e-6f);
        var a = track.Rotation[lo];
        var b = track.Rotation[hi];
        if (Quaternion.Dot(a, b) < 0) b = -b;

        return (Vector3.Lerp(track.Translation[lo], track.Translation[hi], f), Quaternion.Normalize(Quaternion.Lerp(a, b, f)));
    }
}
