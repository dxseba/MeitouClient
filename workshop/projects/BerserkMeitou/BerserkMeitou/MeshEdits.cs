using System.Numerics;
using Meitou.Data.Ogre;

namespace Meitou.BerserkMeitou;

/// <summary>The two mesh fixes: Guts's arm as a whole-limb prosthetic, and a lining for Fernese's cape.</summary>
static class MeshEdits
{
    /// <summary>
    /// A fitted left-arm prosthetic hides the body's left arm below bind-pose Y 13.83 (male; docs/characters.md), but GUTSArm.mesh
    /// stops at Y 12.77, so a bare gap would show above the elbow. This adds a cuff: the GUTS body's own left upper-arm triangles in
    /// that band, pushed out slightly along their normals and textured from the nearest arm vertex, so the arm's metal continues up.
    /// </summary>
    public static SimpleMesh IronArm(OgreMesh arm, OgreMesh body, OgreSkeleton skeleton)
    {
        var result = SimpleMesh.From(arm);
        var armVerts = result.SubMeshes[0].Vertices;

        var bodySub = SimpleMesh.From(body).SubMeshes[0];
        var armBones = new HashSet<ushort> { Bone(skeleton, "Bip01 L UpperArm"), Bone(skeleton, "Bip01 L Forearm") };
        var cuffTris = CuffTriangles(bodySub, armBones);

        var map = new Dictionary<int, int>();
        var cuff = new SimpleSubMesh(result.SubMeshes[0].Material, [], []);
        foreach (int i in cuffTris)
        {
            if (!map.TryGetValue(i, out int j))
            {
                map[i] = j = cuff.Vertices.Count;
                cuff.Vertices.Add(CuffVertex(bodySub.Vertices[i], armVerts));
            }
            cuff.Indices.Add(j);
        }
        result.SubMeshes.Add(cuff);
        return result;
    }

    const float HideBelowY = 13.83f, CuffBottomY = 12.2f, CuffTopY = 14.3f, CuffInflate = 0.03f;

    /// <summary>Triangles fully on the left arm, reaching below the hide line and above the arm mesh's top.</summary>
    static List<int> CuffTriangles(SimpleSubMesh body, HashSet<ushort> armBones)
    {
        var picked = new List<int>();
        for (int t = 0; t + 2 < body.Indices.Count; t += 3)
        {
            var corners = new[] { body.Indices[t], body.Indices[t + 1], body.Indices[t + 2] };
            var vs = corners.Select(c => body.Vertices[c]).ToArray();
            bool onArm = vs.All(v => v.Bones.Length > 0 && armBones.Contains(v.Bones.MaxBy(b => b.Weight).Bone));
            bool inBand = vs.All(v => v.Position.Y is >= CuffBottomY and <= CuffTopY) && vs.Any(v => v.Position.Y < HideBelowY);
            if (onArm && inBand) picked.AddRange(corners);
        }
        return picked;
    }

    static Vertex CuffVertex(Vertex body, List<Vertex> arm)
    {
        var nearest = arm.MinBy(a => Vector3.DistanceSquared(a.Position, body.Position))!;
        var normal = body.Normal == Vector3.Zero ? nearest.Normal : Vector3.Normalize(body.Normal);
        return body with
        {
            Position = body.Position + normal * CuffInflate,
            Normal = normal,
            Tangent = nearest.Tangent,
            Binormal = nearest.Binormal,
            Uv = nearest.Uv,
        };
    }

    static ushort Bone(OgreSkeleton skeleton, string name) =>
        skeleton.Bones.FirstOrDefault(b => b.Name == name)?.Handle ?? throw new InvalidOperationException($"skeleton has no {name}");

    // CapeDIFF.dds: the outer (white) panel the mesh uses, and the painted lining (purple) panel no triangle used.
    static readonly (Vector2 Min, Vector2 Max) OuterPanel = (new(0.088f, 0.013f), new(0.589f, 0.966f));
    static readonly (Vector2 Min, Vector2 Max) LiningPanel = (new(0.641f, 0.008f), new(0.926f, 0.537f));
    const float LiningInset = 0.02f;

    /// <summary>
    /// Adds an inward-facing copy of the cape's outer shell, set slightly inside it and mapped onto the lining panel, so the inside
    /// shows the painted lining instead of the outer cloth seen from behind.
    /// </summary>
    public static SimpleMesh CapeWithLining(OgreMesh cape)
    {
        var result = SimpleMesh.From(cape);
        var outer = result.SubMeshes[0];
        var lining = new SimpleSubMesh(outer.Material, [], []);

        var map = new Dictionary<int, int>();
        for (int t = 0; t + 2 < outer.Indices.Count; t += 3)
        {
            int[] corners = [outer.Indices[t], outer.Indices[t + 2], outer.Indices[t + 1]];   // reversed winding
            if (!corners.All(c => InPanel(outer.Vertices[c].Uv, OuterPanel))) continue;
            foreach (int c in corners)
            {
                if (!map.TryGetValue(c, out int j))
                {
                    map[c] = j = lining.Vertices.Count;
                    lining.Vertices.Add(LiningVertex(outer.Vertices[c]));
                }
                lining.Indices.Add(j);
            }
        }
        result.SubMeshes.Add(lining);
        return result;
    }

    static Vertex LiningVertex(Vertex v)
    {
        var n = v.Normal == Vector3.Zero ? Vector3.Zero : Vector3.Normalize(v.Normal);
        var t = (v.Uv - OuterPanel.Min) / (OuterPanel.Max - OuterPanel.Min);
        return v with
        {
            Position = v.Position - n * LiningInset,
            Normal = -n,
            Uv = LiningPanel.Min + t * (LiningPanel.Max - LiningPanel.Min),
        };
    }

    static bool InPanel(Vector2 uv, (Vector2 Min, Vector2 Max) panel) =>
        uv.X >= panel.Min.X && uv.X <= panel.Max.X && uv.Y >= panel.Min.Y && uv.Y <= panel.Max.Y;

    /// <summary>
    /// BERSERKCape.mesh has a tear across its back that shows the armour through the cape: open edges (used by one triangle) round an empty
    /// area of its UV layout. Each open edge inside <see cref="TearUv"/> gets a triangle to one centre vertex, wound against its own triangle.
    /// </summary>
    public static SimpleMesh CapeWithoutHole(OgreMesh cape)
    {
        var result = SimpleMesh.From(cape);
        var sub = result.SubMeshes[0];
        var edges = OpenEdges(sub, Weld(sub.Vertices))
            .Where(e => InPanel(sub.Vertices[e.A].Uv, TearUv) && InPanel(sub.Vertices[e.B].Uv, TearUv)).ToList();
        if (edges.Count >= 3) Fan(sub, edges);
        return result;
    }

    // berserkcapeDIFF.dds: the area round the tear in the cape's UV layout.
    static readonly (Vector2 Min, Vector2 Max) TearUv = (new(0.34f, 0.6f), new(0.9f, 0.78f));

    public static int FilledTriangles(OgreMesh before, SimpleMesh after) =>
        (after.SubMeshes[0].Indices.Count - before.SubMeshes[0].Indices.Indices.Length) / 3;

    /// <summary>One id per position, so UV seams don't count as open edges.</summary>
    static int[] Weld(List<Vertex> vertices)
    {
        var ids = new Dictionary<(int, int, int), int>();
        return vertices.Select(v => ids.TryGetValue(Key(v.Position), out int id) ? id : ids[Key(v.Position)] = ids.Count).ToArray();

        static (int, int, int) Key(Vector3 p) => ((int)MathF.Round(p.X * 1e4f), (int)MathF.Round(p.Y * 1e4f), (int)MathF.Round(p.Z * 1e4f));
    }

    /// <summary>Edges only one triangle uses, directed as that triangle winds them (vertex indices).</summary>
    static List<(int A, int B)> OpenEdges(SimpleSubMesh sub, int[] weld)
    {
        var uses = new Dictionary<(int, int), int>();
        var directed = new List<(int A, int B)>();
        for (int t = 0; t + 2 < sub.Indices.Count; t += 3)
        {
            for (int e = 0; e < 3; e++)
            {
                int a = sub.Indices[t + e], b = sub.Indices[t + (e + 1) % 3];
                var key = (Math.Min(weld[a], weld[b]), Math.Max(weld[a], weld[b]));
                uses[key] = uses.GetValueOrDefault(key) + 1;
                directed.Add((a, b));
            }
        }
        return directed.Where(d => uses[(Math.Min(weld[d.A], weld[d.B]), Math.Max(weld[d.A], weld[d.B]))] == 1).ToList();
    }

    /// <summary>A triangle from each edge to a new centre vertex, wound against the edge's triangle so the fill faces the same way.</summary>
    static void Fan(SimpleSubMesh sub, List<(int A, int B)> edges)
    {
        var vs = edges.SelectMany(e => new[] { sub.Vertices[e.A], sub.Vertices[e.B] }).ToList();
        var position = Average(vs.Select(v => v.Position));
        var centre = vs.MinBy(v => Vector3.DistanceSquared(v.Position, position))! with
        {
            Position = position,
            Normal = Vector3.Normalize(Average(vs.Select(v => v.Normal))),
            Uv = new Vector2(vs.Average(v => v.Uv.X), vs.Average(v => v.Uv.Y)),
        };

        int c = sub.Vertices.Count;
        sub.Vertices.Add(centre);
        foreach (var (a, b) in edges)
        {
            sub.Indices.Add(b);
            sub.Indices.Add(a);
            sub.Indices.Add(c);
        }
    }

    static Vector3 Average(IEnumerable<Vector3> values)
    {
        var list = values.ToList();
        return list.Aggregate(Vector3.Add) / list.Count;
    }

    const float ArmourInflate = 0.04f;

    /// <summary>
    /// Lady Fernese's race mesh is her body with the armour modelled on (FerneseHerself.mesh, one submesh, female skeleton). As armour: without her head and the neck's
    /// skin (the triangles mapped to negative V, where a body samples its HEAD texture at UV + (0, 1)), pushed out a little along its normals so the body under it
    /// does not show through where they meet, and split into body armour (with the arms), pants (tassets and skirt) and boots (greaves) by
    /// <see cref="BodyRegions"/>, the rule the body's part map is painted by.
    /// </summary>
    public static (SimpleMesh Body, SimpleMesh Pants, SimpleMesh Boots) FerneseArmourPieces(OgreMesh fernese, OgreSkeleton skeleton)
    {
        var whole = SimpleMesh.From(fernese);
        var armour = Keep(whole.SubMeshes[0], v => v.Uv.Y >= 0);
        for (int i = 0; i < armour.Vertices.Count; i++)
        {
            var v = armour.Vertices[i];
            var n = v.Normal == Vector3.Zero ? Vector3.Zero : Vector3.Normalize(v.Normal);
            armour.Vertices[i] = v with { Position = v.Position + n * ArmourInflate };
        }

        var names = skeleton.Bones.ToDictionary(b => b.Handle, b => b.Name);
        string BoneOf(Vertex v) => v.Bones.Length == 0 ? "" : names.GetValueOrDefault(v.Bones.MaxBy(b => b.Weight).Bone, "");
        int TrianglePiece(int[] corners)
        {
            var vs = corners.Select(c => armour.Vertices[c]).ToArray();
            float y = vs.Average(v => v.Position.Y);
            // A triangle goes with the arm when most of its corners do, else by its centre's height (BodyRegions, as the body's part map).
            var region = vs.Count(v => BodyRegions.IsArm(BoneOf(v))) >= 2 ? BodyRegions.Region.Arms : BodyRegions.ByHeight(y, 0);
            return region switch { BodyRegions.Region.Shins => 2, BodyRegions.Region.Hips => 1, _ => 0 };
        }

        SimpleMesh Piece(int piece)
        {
            var mesh = new SimpleMesh { SkeletonName = whole.SkeletonName };
            mesh.SubMeshes.Add(KeepTriangles(armour, corners => TrianglePiece(corners) == piece));
            return mesh;
        }
        return (Piece(0), Piece(1), Piece(2));
    }

    /// <summary>
    /// Her body without armour: the vanilla female body (its triangles mapped to V &gt;= 0) with her own head and neck skin (hers mapped to negative V), so her HEAD
    /// texture keeps fitting. The vanilla mesh's poses (body shape morphs) are not carried over.
    /// </summary>
    public static SimpleMesh FerneseBody(OgreMesh vanillaFemale, OgreMesh fernese)
    {
        var body = Keep(SimpleMesh.From(vanillaFemale).SubMeshes[0], v => v.Uv.Y >= 0);
        var head = Keep(SimpleMesh.From(fernese).SubMeshes[0], v => v.Uv.Y < 0);

        int offset = body.Vertices.Count;
        body.Vertices.AddRange(head.Vertices);
        body.Indices.AddRange(head.Indices.Select(i => i + offset));

        var result = new SimpleMesh { SkeletonName = vanillaFemale.SkeletonName ?? "" };
        result.SubMeshes.Add(body);
        return result;
    }

    /// <summary>The triangles whose three corners pass <paramref name="keep"/>, with only the vertices they use.</summary>
    static SimpleSubMesh Keep(SimpleSubMesh sub, Func<Vertex, bool> keep) =>
        KeepTriangles(sub, corners => corners.All(c => keep(sub.Vertices[c])));

    /// <summary>The triangles (their three vertex indices) that pass <paramref name="keep"/>, with only the vertices they use.</summary>
    static SimpleSubMesh KeepTriangles(SimpleSubMesh sub, Func<int[], bool> keep)
    {
        var result = new SimpleSubMesh(sub.Material, [], []);
        var map = new Dictionary<int, int>();
        for (int t = 0; t + 2 < sub.Indices.Count; t += 3)
        {
            int[] corners = [sub.Indices[t], sub.Indices[t + 1], sub.Indices[t + 2]];
            if (!keep(corners)) continue;
            foreach (int c in corners)
            {
                if (!map.TryGetValue(c, out int j))
                {
                    map[c] = j = result.Vertices.Count;
                    result.Vertices.Add(sub.Vertices[c]);
                }
                result.Indices.Add(j);
            }
        }
        return result;
    }
}
