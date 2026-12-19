using System.Numerics;
using Meitou.Data.Ogre;
using Meitou.Data.Textures;

namespace Meitou.BerserkMeitou;

/// <summary>
/// A race part map for her body (docs/characters.md "Hidden body parts": each body vertex takes the bit of the exact table colour at its UV texel, and a worn
/// item's <c>hide parts</c> hides the vertices with those bits). Painted from the body's bones so each armour piece hides exactly what it covers:
/// white 0x1 torso, red 0x2 arms and hands, green 0x4 pelvis and thighs, blue 0x8 calves and feet; the neck and head keep none.
/// </summary>
static class PartMap
{
    public const string FileName = "FerneseMask.png";
    public const int Torso = 0x1, Arms = 0x2, Hips = 0x4, Shins = 0x8;
    const int Size = 512;

    static readonly Dictionary<int, (byte R, byte G, byte B)> Colours = new()
    {
        [Torso] = (255, 255, 255), [Arms] = (255, 0, 0), [Hips] = (0, 255, 0), [Shins] = (0, 0, 255),
    };

    public static void Write(SimpleMesh body, OgreSkeleton skeleton, string path)
    {
        var names = skeleton.Bones.ToDictionary(b => b.Handle, b => b.Name);
        var sub = body.SubMeshes[0];
        var rgba = new byte[Size * Size * 4];

        // Torso first, so the limbs win the texels they share with it.
        foreach (int part in new[] { Torso, Hips, Shins, Arms })
        {
            for (int t = 0; t + 2 < sub.Indices.Count; t += 3)
            {
                var corners = new[] { sub.Vertices[sub.Indices[t]], sub.Vertices[sub.Indices[t + 1]], sub.Vertices[sub.Indices[t + 2]] };
                if (corners.Any(v => v.Uv.Y < 0)) continue;   // her head and neck skin (they sample the HEAD texture)
                int piece = corners.Select(v => PartOf(v, names)).GroupBy(p => p).MaxBy(g => g.Count())!.Key;
                if (piece == part) Fill(rgba, corners.Select(v => v.Uv).ToArray(), Colours[part]);
            }
        }

        // What hides a vertex is the texel at its own UV: last, each vertex's own region, so the cut lines match the armour's.
        foreach (var v in sub.Vertices.Where(v => v.Uv.Y >= 0))
        {
            int part = PartOf(v, names);
            var texel = (Math.Clamp((int)(v.Uv.X * Size), 0, Size - 1), Math.Clamp((int)(v.Uv.Y * Size), 1, Size - 1));
            if (part == 0) Clear(rgba, texel.Item1, texel.Item2);
            else Set(rgba, texel.Item1, texel.Item2, Colours[part]);
        }
        PngWriter.Write(path, Size, Size, rgba);
    }

    /// <summary>The region a body vertex is in (<see cref="BodyRegions"/>, hidden a margin below each armour edge), as a part bit; 0 for the neck and head.</summary>
    static int PartOf(Vertex v, Dictionary<ushort, string> names)
    {
        string bone = v.Bones.Length == 0 ? "" : names.GetValueOrDefault(v.Bones.MaxBy(b => b.Weight).Bone, "");
        return BodyRegions.Of(bone, v.Position.Y, BodyRegions.BodyMargin) switch
        {
            BodyRegions.Region.Torso => Torso,
            BodyRegions.Region.Arms => Arms,
            BodyRegions.Region.Hips => Hips,
            BodyRegions.Region.Shins => Shins,
            _ => 0,
        };
    }

    static void Clear(byte[] rgba, int x, int y) => Array.Clear(rgba, (y * Size + x) * 4, 4);

    /// <summary>Fills the triangle's texels, and its corners' own texels (where a vertex samples: clamp(int(size x uv))), leaving row 0 clear for the head's clamped UVs.</summary>
    static void Fill(byte[] rgba, Vector2[] uv, (byte R, byte G, byte B) c)
    {
        var p = uv.Select(u => u * Size).ToArray();
        int x0 = Math.Max(0, (int)p.Min(q => q.X)), x1 = Math.Min(Size - 1, (int)p.Max(q => q.X));
        int y0 = Math.Max(1, (int)p.Min(q => q.Y)), y1 = Math.Min(Size - 1, (int)p.Max(q => q.Y));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Inside(new Vector2(x + 0.5f, y + 0.5f), p[0], p[1], p[2])) Set(rgba, x, y, c);

        foreach (var q in p) Set(rgba, Math.Clamp((int)q.X, 0, Size - 1), Math.Clamp((int)q.Y, 1, Size - 1), c);
    }

    static bool Inside(Vector2 q, Vector2 a, Vector2 b, Vector2 c)
    {
        static float Cross(Vector2 o, Vector2 u, Vector2 v) => (u.X - o.X) * (v.Y - o.Y) - (u.Y - o.Y) * (v.X - o.X);
        float d1 = Cross(a, b, q), d2 = Cross(b, c, q), d3 = Cross(c, a, q);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    static void Set(byte[] rgba, int x, int y, (byte R, byte G, byte B) c)
    {
        int i = (y * Size + x) * 4;
        (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (c.R, c.G, c.B, 255);
    }
}
