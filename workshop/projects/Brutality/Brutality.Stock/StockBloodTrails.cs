using System.Numerics;
using Meitou.Brutality.Rendering;
using Meitou.Data.Characters;
using Meitou.Data.Ogre;
using Meitou.Game.Rendering.Frame;

namespace Meitou.Brutality;

/// <summary>
/// Blood run down from open cuts and stabs: two or three streaks from each wound, down the skin (or the garment over it) along
/// the body's length, longer for deeper wounds. They are part of the wound mesh, so they stay until the wound heals. Drawn
/// with the bruise overlay's pipeline (<see cref="StockBruiseGeometry"/>): its stain shape is stretched along each streak.
/// </summary>
internal static class StockBloodTrails
{
    const int MaxWounds = 6;

    readonly record struct Face(Vertex A, Vertex B, Vertex C, Vector3 Centre, Vector3 Normal);

    /// <summary>The streak overlay for <paramref name="bleeds"/> on <paramref name="mesh"/> (the body, or a garment <paramref name="lift"/> above it); null when none land.</summary>
    internal static OgreMesh? Build(OgreMesh mesh, SkeletonRig rig, CharacterAppearance look, IReadOnlyList<BodyWoundBleed> bleeds, float lift = 0)
    {
        var result = new List<Vertex>();
        Add(result, mesh, rig, look, bleeds, lift);
        return Mesh(result, mesh.SkeletonName);
    }

    /// <summary>One overlay mesh for all the runs gathered with <see cref="Add"/>: a single extra mesh per character, whatever it wears.</summary>
    internal static OgreMesh? Mesh(List<Vertex> runs, string? skeleton)
    {
        if (runs.Count == 0 || skeleton is null) return null;
        var overlay = MeshCut.FromTriangles(runs, skeleton);
        OgreMeshWeld.Apply(overlay);
        return overlay;
    }

    /// <summary>Adds the streaks for <paramref name="bleeds"/> on <paramref name="mesh"/> (the body, or a garment <paramref name="lift"/> above it) to <paramref name="result"/>.</summary>
    internal static void Add(List<Vertex> result, OgreMesh mesh, SkeletonRig rig, CharacterAppearance look, IReadOnlyList<BodyWoundBleed> bleeds, float lift = 0)
    {
        if (bleeds.Count == 0 || mesh.SkeletonName is null || look.Race.GetBool("is robot")
            || rig.Handle("Bip01 Pelvis") is not int pelvis || rig.Handle("Bip01 Neck") is not int neck) return;
        var up = rig.BindPosition[neck] - rig.BindPosition[pelvis];
        if (up.LengthSquared() < 1e-8f) return;
        up = Vector3.Normalize(up);
        var faces = Faces(mesh, rig, look);
        if (faces.Count == 0) return;
        uint blood = unchecked((uint)look.Race.GetInt("blood colour", 0x800000)) & 0xFFFFFF;
        var colour = Pigment(blood);
        foreach (var bleed in bleeds.OrderByDescending(b => b.Age).Take(MaxWounds))
        {
            var origin = bleed.Centre.Position;
            var normal = Unit(bleed.Centre.Normal, Vector3.UnitZ);
            var down = Unit(-up - normal * Vector3.Dot(-up, normal), -up);
            var side = Vector3.Cross(normal, down);
            float depth = Math.Clamp(bleed.Depth, 0, 1);
            ulong seed = Mix(unchecked((ulong)bleed.Born * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)bleed.Age));
            // One to four runs, more for deeper wounds, each from its own place along the opening.
            int streaks = 1 + (int)(Unit01(seed, 0) * (1.6f + 2.4f * depth));
            for (int s = 0; s < streaks; s++)
            {
                ulong roll = Mix(seed + (ulong)s * 0xD1B54A32D192ED03UL);
                float spot = (Unit01(roll, 0) * 2 - 1) * bleed.HalfLength * .9f;
                float length = (.35f + 2.1f * depth) * (.35f + .9f * Unit01(roll, 16));
                float width = (.04f + .06f * depth) * (.7f + .6f * Unit01(roll, 32));
                var start = origin + bleed.Along * spot + down * (Unit01(roll, 48) - .5f) * .06f;
                float reach = length + width * 3;
                foreach (var face in faces)
                {
                    var d = face.Centre - start;
                    float t = Vector3.Dot(d, down);
                    if (t < -width * 2 || t > reach || MathF.Abs(Vector3.Dot(d, side)) > width * 4
                        || MathF.Abs(Vector3.Dot(d, normal)) > .6f + lift || Vector3.Dot(face.Normal, normal) < .1f) continue;
                    result.Add(Overlay(face.A, start, down, side, length, width, colour, s, lift));
                    result.Add(Overlay(face.B, start, down, side, length, width, colour, s, lift));
                    result.Add(Overlay(face.C, start, down, side, length, width, colour, s, lift));
                }
            }
        }
    }

    /// <summary>
    /// The bruise stain is a feathered disc of radius about 1 in UV. Across the streak the UV runs over its width, narrowing
    /// toward the drop at the end; along it the UV stays inside the disc until the streak's end, then leaves it.
    /// </summary>
    static Vertex Overlay(in Vertex vertex, Vector3 start, Vector3 down, Vector3 side, float length, float width, Vector4 colour, int layer, float lift)
    {
        var d = vertex.Position - start;
        float t = Vector3.Dot(d, down) / length;
        float taper = 1 - .45f * Math.Clamp(t, 0, 1);
        // A run wanders a little as it goes down.
        float wander = .32f * MathF.Sin(t * 7.3f + layer * 2.1f) + .14f * MathF.Sin(t * 17.9f + layer);
        float across = Vector3.Dot(d, side) / (width * taper) - wander;
        // Inside the streak the along coordinate is small; past either end it grows quickly so the stain fades out there.
        float along = t < 0 ? t * length / width : t > 1 ? (t - 1) * length / width + .3f : .3f * t;
        return vertex with
        {
            Position = vertex.Position + vertex.Normal * (.006f + layer * .0004f + lift * .02f),
            Uv = new(across, along),
            Colour = colour with { W = .62f + .18f * MathF.Max(0, 1 - Math.Clamp(t, 0, 1) * 1.4f) },
        };
    }

    static Vector4 Pigment(uint blood)
    {
        var raw = new Vector3((blood >> 16 & 255) / 255f, (blood >> 8 & 255) / 255f, (blood & 255) / 255f);
        // Dried blood on skin: the race colour, darkened.
        return new(raw * .42f + new Vector3(.05f, .006f, .006f), 1);
    }

    static List<Face> Faces(OgreMesh mesh, SkeletonRig rig, CharacterAppearance look)
    {
        var faces = new List<Face>();
        bool shaved = look.Character?.GetBool("shaved") == true;
        foreach (var part in MeshCut.SourceModel(mesh, rig.BoneCount).Parts)
        {
            var vertices = part.Vertices;
            var morphs = MeshCut.MorphDeltas(mesh, part.SubMeshIndex, vertices.Length, look.PoseWeights, shaved);
            var indices = part.Indices;
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                uint ia = indices[i], ib = indices[i + 1], ic = indices[i + 2];
                if (ia >= vertices.Length || ib >= vertices.Length || ic >= vertices.Length) continue;
                var a = vertices[ia] with { Position = vertices[ia].Position + morphs[ia] };
                var b = vertices[ib] with { Position = vertices[ib].Position + morphs[ib] };
                var c = vertices[ic] with { Position = vertices[ic].Position + morphs[ic] };
                var cross = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                if (cross.LengthSquared() <= 1e-12f) continue;
                faces.Add(new(a, b, c, (a.Position + b.Position + c.Position) / 3, Vector3.Normalize(a.Normal + b.Normal + c.Normal)));
            }
        }
        return faces;
    }

    static float Unit01(ulong value, int shift) => (value >> shift & 0xFFFF) / 65535f;

    static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    static Vector3 Unit(Vector3 v, Vector3 fallback) => v.LengthSquared() > 1e-10f && float.IsFinite(v.LengthSquared()) ? Vector3.Normalize(v) : fallback;
}
