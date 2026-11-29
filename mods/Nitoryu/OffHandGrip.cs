using System.Globalization;
using System.Numerics;

namespace Meitou.Nitoryu;

/// <summary>
/// Where the second blade is held: a bone and an offset in its frame (the original's attachment of its <c>nitoryu_offhand</c> points).
/// <list type="bullet">
/// <item>With the pose engine (<c>[OffHand] mirror_pose</c> on, the race's <c>nitoryu rig</c> 0, the rig built): on <c>Bip01 Prop1</c> with
/// no offset (<see cref="Prop"/>); the engine poses that bone each frame as <c>Bip01 Prop2</c> mirrored, so the blade is the main one's mirror
/// image (<see cref="ArmsRig"/>).</item>
/// <item>Otherwise on <c>[OffHand] bone</c> (<c>Bip01 L Hand</c>) at <c>pos</c> (0.01, 0, -0.275) turned by <c>rot</c> (w 0.7053, x -0.0007,
/// y 0.0007, z -0.7089), applied as written, with no mirroring (the original's log: "pose engine off; the second blade hangs in the left hand
/// with a fixed grip").</item>
/// </list>
/// </summary>
readonly record struct OffHandGrip(string Bone, Vector3 Position, Quaternion Rotation)
{
    /// <summary>
    /// The pose engine's grip: <c>Bip01 Prop1</c>, no offset.
    /// </summary>
    public static readonly OffHandGrip Prop = new("Bip01 Prop1", Vector3.Zero, Quaternion.Identity);

    /// <summary>
    /// The fixed grip's defaults (the original's <c>[OffHand]</c> defaults; its quaternion is w x y z in Ogre's order).
    /// </summary>
    public static readonly OffHandGrip Default = new("Bip01 L Hand", new Vector3(0.01f, 0, -0.275f),
        Quaternion.Normalize(new Quaternion(-0.0007f, 0.0007f, -0.7089f, 0.7053f)));

    /// <summary>
    /// The fixed grip with the original's ini overrides: <c>[OffHand] bone</c>, <c>pos</c> (exactly 3 numbers) and <c>rot</c> (exactly 4, w x y
    /// z). A value that does not parse keeps the default.
    /// </summary>
    public static OffHandGrip From(NitoryuConfig config)
    {
        var grip = Default;
        string bone = config.IniRaw("OffHand.bone").Trim();
        if (bone.Length > 0) grip = grip with { Bone = bone };

        if (Floats(config.IniRaw("OffHand.pos"), 3) is { } p) grip = grip with { Position = new Vector3(p[0], p[1], p[2]) };

        if (Floats(config.IniRaw("OffHand.rot"), 4) is { } r)
            grip = grip with { Rotation = Quaternion.Normalize(new Quaternion(r[1], r[2], r[3], r[0])) };

        return grip;
    }

    static float[]? Floats(string text, int count)
    {
        var parts = text.Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != count) return null;

        var values = new float[count];
        for (int i = 0; i < count; i++)
        {
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])) return null;
        }

        return values;
    }
}
