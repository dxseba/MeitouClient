using System.Globalization;
using System.Numerics;

namespace Meitou.Earthworks;

/// <summary>A Leveling or a Passage: what shaped the ground (README "Shaping").</summary>
enum ProjectKind
{
    Leveling,
    Passage,
}

/// <summary>
/// One Leveling or Passage shaping the ground: its building's site, its rectangle (centre, the width axis's angle, width across and depth along) and
/// the floor height it was shaped to. It is written into its terrain patch's id, so the patches in force (kept by the engine with the save) say
/// which projects exist and what they were shaped for.
/// </summary>
sealed record Project(string Site, ProjectKind Kind, Vector2 Centre, float Angle, float Width, float Depth, float Target, bool Auto)
{
    /// <summary>The width axis, across the building (its own X).</summary>
    public Vector2 Across => new(MathF.Cos(Angle), MathF.Sin(Angle));

    /// <summary>The depth axis, along the building (a Passage runs along it).</summary>
    public Vector2 Along => new(-MathF.Sin(Angle), MathF.Cos(Angle));

    /// <summary>The patch id: <c>site;kind;width;depth;target;auto;x;z;angle</c>.</summary>
    public string Id => string.Join(';', Site, Kind == ProjectKind.Leveling ? "L" : "P", F(Width), F(Depth), F(Target), Auto ? "1" : "0",
        F(Centre.X), F(Centre.Y), F(Angle));

    /// <summary>The project a patch id names, or null for another id.</summary>
    public static Project? Parse(string id)
    {
        var parts = id.Split(';');
        if (parts.Length != 9 || parts[1] is not ("L" or "P")) return null;

        var values = new float[7];
        int[] at = [2, 3, 4, 6, 7, 8];
        for (int i = 0; i < at.Length; i++)
        {
            if (!float.TryParse(parts[at[i]], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])) return null;
        }

        var kind = parts[1] == "L" ? ProjectKind.Leveling : ProjectKind.Passage;
        return new Project(parts[0], kind, new Vector2(values[3], values[4]), values[5], values[0], values[1], values[2], parts[5] == "1");
    }

    /// <summary>
    /// Whether this project was shaped for <paramref name="size"/> and <paramref name="height"/> (NaN: the automatic height), the height as
    /// shaping rounds it to a raw step.
    /// </summary>
    public bool Fits(Vector2 size, float height) => Width == size.X && Depth == size.Y
        && (Kind == ProjectKind.Passage || (float.IsNaN(height) ? Auto : !Auto && Target == Shapes.Snap(height)));

    /// <summary>Position <paramref name="at"/> in the rectangle's frame: along the depth axis (u) and across (v).</summary>
    public (float U, float V) Local(Vector2 at) => (Vector2.Dot(at - Centre, Along), Vector2.Dot(at - Centre, Across));

    /// <summary>Whether <paramref name="at"/> lies in the floor's rectangle, edges included (the original's <c>area_contains</c>).</summary>
    public bool Contains(Vector2 at)
    {
        var (u, v) = Local(at);
        return MathF.Abs(u) <= Depth / 2 && MathF.Abs(v) <= Width / 2;
    }

    /// <summary>
    /// Whether <paramref name="other"/>'s rectangle comes within 72 units of this one's (separating axes; the original's height detent
    /// <c>earthwork_height_snap.lua</c> <c>near</c>).
    /// </summary>
    public bool Near(Project other)
    {
        var gap = other.Centre - Centre;
        foreach (var axis in (Vector2[])[Across, Along, other.Across, other.Along])
        {
            if (MathF.Abs(Vector2.Dot(gap, axis)) > Reach(axis) + other.Reach(axis) + 72) return false;
        }

        return true;
    }

    /// <summary>Half the rectangle's extent on <paramref name="axis"/>.</summary>
    public float Reach(Vector2 axis) => (MathF.Abs(Vector2.Dot(axis, Along)) * Depth + MathF.Abs(Vector2.Dot(axis, Across)) * Width) / 2;

    static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>The angle of the width axis for a building turned by <paramref name="rotation"/> (its own X, flattened).</summary>
    public static float AngleOf(Quaternion rotation)
    {
        var x = Vector3.Transform(Vector3.UnitX, rotation);
        return x.X * x.X + x.Z * x.Z > 1e-6f ? MathF.Atan2(x.Z, x.X) : 0;
    }
}
