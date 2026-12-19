using Meitou.Game.Rendering.Frame;
using System.Numerics;
using Meitou.Data.Characters;
using Meitou.Data.Ogre;

namespace Meitou.Brutality.Rendering;

internal readonly record struct HeadReliefFrame(Vector3 Centre, Vector3 Normal, Vector3 Along, float HalfLength, float HalfWidth)
{
    public Vector3 Side => Vector3.Normalize(Vector3.Cross(Normal, Along));
}

internal sealed record HeadReliefPlan(IReadOnlyList<CutVolume> Skin, IReadOnlyList<CutVolume> Inside,
    IReadOnlyList<CutVolume> Hair, IReadOnlyList<CutHalfspace> Rules, OgreMesh? Relief, HeadReliefFrame Frame)
{
    /// <summary>Skin in the body's own material and texture, drawn with it (a healed lost jaw).</summary>
    public OgreMesh? HealedSkin { get; init; }
}

/// <summary>
/// The pin's blade profiles and projected relief, expressed as CPU pocket subtraction rather than shader discard.
/// Only a projected, outward-facing local head surface is opened; the opposite scalp remains intact.
/// </summary>
internal static class HeadReliefGeometry
{
    const int Sections = 48, PocketSections = 12;
    static readonly Vector3 DefaultNormal = Vector3.Normalize(new(.81257f, .30728f, .49528f));

    public static HeadReliefPlan? Build(OgreMesh body, SkeletonRig rig, CharacterAppearance appearance, in SevereHeadWoundState state)
    {
        if (state.Kind == SevereHeadWoundKind.None || rig.Handle("Bip01 Head") is not { } headBone) return null;
        var groups = MeshCut.BoneGroups(rig);
        var triangles = new List<Vertex>();
        foreach (var part in Model.Build(body, rig.BoneCount, gameBinormals: true).Parts)
        {
            var morph = MeshCut.MorphDeltas(body, part.SubMeshIndex, part.Vertices.Length, appearance.PoseWeights, appearance.Character?.GetBool("shaved") == true);
            for (int i = 0; i + 2 < part.Indices.Length; i += 3)
            {
                if (!Enumerable.Range(0, 3).Any(k => MeshCut.Group(part.Vertices[part.Indices[i + k]], groups) is 6 or 7)) continue;
                for (int k = 0; k < 3; k++)
                {
                    uint index = part.Indices[i + k];
                    triangles.Add(part.Vertices[index] with { Position = part.Vertices[index].Position + morph[index] });
                }
            }
        }
        if (triangles.Count == 0) return null;
        var (min, max) = AnatomyGeometry.Bounds(HeadPoints(body, rig, appearance));
        var extent = max - min;
        if (extent.X <= 0 || extent.Y <= 0 || extent.Z <= 0) return null;
        float fit = Math.Clamp(MathF.Min(extent.Y / 2.8f, extent.X / 1.7f), .45f, 1.7f);
        bool jaw = state.Kind == SevereHeadWoundKind.JawLost;
        if (jaw) return Jaw(triangles, body, headBone, appearance, min, max, state.Healed, state.Profile);
        int mechanism = (int)state.Mechanism;
        var normal = jaw ? Vector3.UnitZ : state.Placement is { IsValid: true } placed ? Unit(placed.Normal) : DefaultNormal;
        var across = Unit(Vector3.Cross(Vector3.UnitY, normal));
        var up = Unit(Vector3.Cross(normal, across));
        int direction = state.Profile % 3;
        var along = jaw ? Vector3.UnitX : state.Placement is { IsValid: true } p ? Unit(p.Tangent - normal * Vector3.Dot(p.Tangent, normal))
            : direction switch { 1 => Unit(-across * .83f + up * .55f), 2 => up, _ => Unit(across * .83f + up * .55f) };
        var estimated = jaw ? new Vector3((min.X + max.X) * .5f, min.Y + extent.Y * .20f, (min.Z + max.Z) * .5f)
            : state.Placement is { IsValid: true } placement ? placement.Point
            : new Vector3(min.X + extent.X * .70f, min.Y + extent.Y * .78f, min.Z + extent.Z * .72f);
        // The saved estimate is human bind space. A head outside it gets the same relative forehead location on its own box.
        if (!jaw && Vector3.DistanceSquared(Vector3.Clamp(estimated, min, max), estimated) > fit * fit)
            estimated = new((min.X + max.X) * .5f, min.Y + extent.Y * .75f, (min.Z + max.Z) * .5f);
        float reach = Math.Max(2, extent.Length());
        if (Project(triangles, estimated, normal, reach) is not { } projected)
        {
            normal = Vector3.UnitZ;
            along = jaw ? Vector3.UnitX : Unit(along - normal * Vector3.Dot(along, normal));
            if (Project(triangles, estimated, normal, reach) is not { } fallback) return null;
            projected = fallback;
        }
        normal = Unit(projected.Normal);
        along = Unit(along - normal * Vector3.Dot(along, normal));
        var (length, width) = Dimensions(state.Profile, mechanism);
        length *= fit * (state.Placement?.LengthScale ?? 1);
        width *= fit * (state.Placement?.WidthScale ?? 1);
        if (jaw) { length = extent.X * .30f; width = extent.Y * .12f; }
        var frame = new HeadReliefFrame(projected.Position, normal, along, length, width);
        uint blood = unchecked((uint)appearance.Race.GetInt("blood colour", 0x800000)) & 0xFFFFFF;
        bool broken = state.Kind == SevereHeadWoundKind.BrokenSkull;
        var relief = Patch(triangles, frame, headBone, mechanism, broken, jaw, blood, reach);
        var skin = Pockets(frame, mechanism, .65f * fit, .65f * fit, false, false);
        var hair = Pockets(frame, mechanism, .65f * fit, reach, false, false).Select(pocket => pocket with { FrontOnly = false }).ToArray();
        var inside = broken ? Pockets(frame, mechanism, .65f * fit, .65f * fit, true, !appearance.Race.GetBool("is robot"))
            : jaw ? skin : Array.Empty<CutVolume>();
        CutHalfspace[] rules = jaw ? [new(new(0, 1, 0, -1_000_000), 1, 6)] : [];
        return new(skin, inside, hair, rules, relief.Count == 0 ? null : MeshCut.FromTriangles(relief, body.SkeletonName), frame);
    }

    /// <summary>The pin excludes articulated horn slots and torso UV charts when fitting the actual cranial cavity.</summary>
    internal static Vector3[] HeadPoints(OgreMesh body, SkeletonRig rig, CharacterAppearance appearance)
    {
        var groups = MeshCut.BoneGroups(rig);
        var points = new List<(Vector3 Position, bool HeadChart)>();
        foreach (var part in Model.Build(body, rig.BoneCount).Parts)
        {
            bool shared = body.SubMeshes[part.SubMeshIndex].UseSharedVertices;
            var horns = body.Poses.Where(p => p.Target == (shared ? 0 : part.SubMeshIndex + 1) && p.Name.Contains("horn", StringComparison.OrdinalIgnoreCase))
                .SelectMany(p => p.Vertices).Where(v => v.Offset.LengthSquared() > 0).Select(v => v.Index).ToHashSet();
            var morph = MeshCut.MorphDeltas(body, part.SubMeshIndex, part.Vertices.Length, appearance.PoseWeights, appearance.Character?.GetBool("shaved") == true);
            for (int i = 0; i < part.Vertices.Length; i++)
                if (!horns.Contains((uint)i) && MeshCut.Group(part.Vertices[i], groups) is 6 or 7)
                    points.Add((part.Vertices[i].Position + morph[i], part.Vertices[i].Uv.Y < 0));
        }
        bool hasHeadChart = points.Any(p => p.HeadChart);
        return points.Where(p => !hasHeadChart || p.HeadChart).Select(p => p.Position).ToArray();
    }

    static CutVolume[] Pockets(HeadReliefFrame frame, int mechanism, float back, float front, bool cleft, bool boneOnly)
    {
        var result = new List<CutVolume>();
        for (int row = 0; row < PocketSections; row++)
        {
            float a = frame.HalfLength * (2f * row / PocketSections - 1), b = frame.HalfLength * (2f * (row + 1) / PocketSections - 1);
            float wa = ShapeWidth(a, frame.HalfLength, frame.HalfWidth, mechanism), wb = ShapeWidth(b, frame.HalfLength, frame.HalfWidth, mechanism);
            if (cleft) { wa *= ShapeCleft(a, frame.HalfLength, mechanism); wb *= ShapeCleft(b, frame.HalfLength, mechanism); }
            wa = Math.Max(wa, .0001f); wb = Math.Max(wb, .0001f);
            Vector3 P(float u, float side) => frame.Centre + frame.Along * u + frame.Side * (ShapeBend(u, mechanism) + side);
            Vector3[] polygon = [P(a, -wa), P(b, -wb), P(b, wb), P(a, wa)];
            var planes = new List<CutHalfspace>();
            for (int edge = 0; edge < polygon.Length; edge++)
            {
                var n = Unit(Vector3.Cross(frame.Normal, polygon[(edge + 1) % polygon.Length] - polygon[edge]));
                planes.Add(new(new(n, -Vector3.Dot(n, polygon[edge])), MorphedDistance: true));
            }
            planes.Add(new(new(frame.Normal, -Vector3.Dot(frame.Normal, frame.Centre - frame.Normal * back)), MorphedDistance: true));
            planes.Add(new(new(-frame.Normal, Vector3.Dot(frame.Normal, frame.Centre + frame.Normal * front)), MorphedDistance: true));
            result.Add(new(planes, frame.Normal, BoneOnly: boneOnly));
        }
        return result.ToArray();
    }

    static List<Vertex> Patch(List<Vertex> source, HeadReliefFrame frame, int bone, int mechanism, bool broken, bool jaw, uint blood, float reach)
    {
        float[] bands = jaw ? [-1.2f, -.85f, .85f, 1.2f] : broken ? [-1.2f, -.85f, -.52f, -.24f, -.24f, .24f, .24f, .52f, .85f, 1.2f]
            : [-1.2f, -.85f, -.52f, 0, .52f, .85f, 1.2f];
        float[] depths = jaw ? [-.004f, -.04f, -.04f, -.004f] : broken ? [-.004f, -.012f, -.045f, -.045f, -.13f, -.13f, -.045f, -.045f, -.012f, -.004f]
            : [-.004f, -.012f, -.045f, -.045f, -.045f, -.012f, -.004f];
        var points = new Vertex?[Sections + 1, bands.Length];
        for (int row = 0; row <= Sections; row++)
        {
            float u = frame.HalfLength * (2f * row / Sections - 1), width = ShapeWidth(u, frame.HalfLength, frame.HalfWidth, mechanism);
            for (int band = 0; band < bands.Length; band++)
            {
                float side = bands[band];
                if (broken && !jaw && band is >= 3 and <= 6) side = MathF.Sign(side) * ShapeCleft(u, frame.HalfLength, mechanism);
                var p = frame.Centre + frame.Along * u + frame.Side * (ShapeBend(u, mechanism) + side * width);
                if (Project(source, p, frame.Normal, reach) is not { } hit) continue;
                float lift = width / frame.HalfWidth * .004f * MathF.Sin(u * 19 + side * 2);
                bool flesh = jaw || MathF.Abs(side) >= .85f, inner = broken && band is 4 or 5;
                float grain = .94f + .06f * MathF.Sin(u * 31 + side * 5);
                float exposure = Math.Clamp(1.3f - MathF.Abs(u + .03f) / .36f, 0, 1) * (side > 0 ? .60f : 1);
                var tissue = AnatomyGeometry.Recolour(new(.28f, .025f, .03f, 1), blood);
                var colour = (flesh ? tissue : inner ? AnatomyGeometry.Recolour(new(.32f, .19f, .15f, 1), blood)
                    : Vector4.Lerp(tissue, new(.61f, .55f, .44f, 1), exposure)) * grain;
                points[row, band] = new Vertex { Position = hit.Position + frame.Normal * (depths[band] * Math.Clamp(width / frame.HalfWidth * 4, 0, 1) + lift),
                    Normal = frame.Normal, Tangent = new(frame.Along, 1), Colour = colour with { W = 1 }, Bones = (uint)bone, Weights = Vector4.UnitX };
            }
        }
        var output = new List<Vertex>();
        void Triangle(Vertex? a, Vertex? b, Vertex? c)
        {
            if (a is not { } va || b is not { } vb || c is not { } vc) return;
            var cross = Vector3.Cross(vb.Position - va.Position, vc.Position - va.Position);
            if (cross.LengthSquared() < 1e-12f) return;
            if (Vector3.Dot(cross, frame.Normal) < 0) (vb, vc) = (vc, vb);
            output.Add(va); output.Add(vb); output.Add(vc);
        }
        for (int row = 0; row < Sections; row++)
            for (int band = 0; band + 1 < bands.Length; band++)
            {
                if (broken && band == 4 || jaw && band == 1) continue;
                Triangle(points[row, band], points[row + 1, band], points[row, band + 1]);
                Triangle(points[row + 1, band], points[row + 1, band + 1], points[row, band + 1]);
            }
        return output;
    }

    /// <summary>
    /// The lost jaw as real geometry: the face below the upper lip is cut away, and the open mouth is built in its place from the upper lip
    /// back: the palate with the upper teeth, the torn inner cheeks, the throat behind and the tongue hanging loose. Healed, the hollow is
    /// closed by a sheet of puckered scar tissue from the lip line back to the throat; the jaw stays gone.
    /// </summary>
    static HeadReliefPlan? Jaw(List<Vertex> triangles, OgreMesh body, int bone, CharacterAppearance appearance, Vector3 min, Vector3 max, bool healed, int variant = 0)
    {
        var extent = max - min;
        float reach = Math.Max(2, extent.Length());
        float faceCx = (min.X + max.X) * .5f, faceHx = extent.X * .31f, top = min.Y + extent.Y * .215f;
        // The variant picks how much of the jaw is gone: all of it, or one half torn off past the middle.
        float cx = variant switch { 1 => faceCx - faceHx * .42f, 2 => faceCx + faceHx * .42f, _ => faceCx };
        float hx = variant is 1 or 2 ? faceHx * .62f : faceHx;
        float? FrontAt(float x, float y) => Project(triangles, new(x, y, (min.Z + max.Z) * .5f), Vector3.UnitZ, reach)?.Position.Z;
        if (FrontAt(cx, top) is not { } lip) return null;
        int innerSign = variant switch { 1 => 1, 2 => -1, _ => 0 };
        float depth = extent.Z * .40f, back = lip - depth, drop = extent.Y * .22f, bottom = top - drop;
        const int Columns = 32;
        var front = new float[Columns + 1];
        float X(int c) => cx + hx * (2f * c / Columns - 1);
        // The torn lower edge: a U, higher at the jaw's angles, ragged.
        float Edge(int c)
        {
            float t = 2f * c / Columns - 1;
            // Healed, the scar has pulled the edge smooth.
            float rag = healed ? .015f : .2f;
            return bottom + drop * (.30f * t * t + rag * (.07f * MathF.Sin(c * 2.7f) + .04f * MathF.Sin(c * 5.3f + 1)));
        }
        // The edge as the skin is cut, column by column.
        float Low(int c)
        {
            return Edge(Math.Clamp(c, 0, Columns));
        }
        for (int c = 0; c <= Columns; c++)
            front[c] = MathF.Max(back + depth * .25f, (FrontAt(X(c), top) ?? lip - depth * .3f) - extent.Z * .012f);
        uint blood = unchecked((uint)appearance.Race.GetInt("blood colour", 0x800000)) & 0xFFFFFF;
        var torn = AnatomyGeometry.Recolour(new(.55f, .07f, .07f, 1), blood);
        var muscle = AnatomyGeometry.Recolour(new(.20f, .018f, .022f, 1), blood);
        var throat = AnatomyGeometry.Recolour(new(.045f, .005f, .007f, 1), blood);
        var palate = AnatomyGeometry.Recolour(new(.30f, .07f, .08f, 1), blood);
        var tongueColour = AnatomyGeometry.Recolour(new(.42f, .12f, .13f, 1), blood);
        var tooth = new Vector4(.78f, .72f, .60f, 1);
        var scar = new Vector4(.50f, .31f, .29f, 1);
        var scarDark = new Vector4(.38f, .21f, .20f, 1);
        var output = new List<Vertex>();
        var scarSkin = new List<Vertex>();
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector4 colour, Vector3 facing)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.LengthSquared() < 1e-14f) return;
            if (Vector3.Dot(n, facing) < 0) { (b, c) = (c, b); n = -n; }
            n = Vector3.Normalize(n);
            colour = colour with { W = 1 };
            output.Add(new Vertex { Position = a, Normal = n, Tangent = new(Vector3.UnitX, 1), Colour = colour, Bones = (uint)bone, Weights = Vector4.UnitX });
            output.Add(new Vertex { Position = b, Normal = n, Tangent = new(Vector3.UnitX, 1), Colour = colour, Bones = (uint)bone, Weights = Vector4.UnitX });
            output.Add(new Vertex { Position = c, Normal = n, Tangent = new(Vector3.UnitX, 1), Colour = colour, Bones = (uint)bone, Weights = Vector4.UnitX });
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 colour, Vector3 facing) { Tri(a, b, c, colour, facing); Tri(a, c, d, colour, facing); }

        if (!healed)
        {
            // The cavity: a rounded pocket from the torn rim back into the throat, deepest in the middle and closing at the cheeks, so nothing
            // behind the head shows through. Torn red muscle at the rim, the pink roof of the palate above, near black deep in the throat.
            // Sampled finely, with colour per corner and smooth normals, so it reads as soft wet tissue rather than facets.
            const int Across = 48, Rows = 28;
            float Interp(Func<int, float> at, float col)
            {
                int i = Math.Clamp((int)MathF.Floor(col), 0, Columns), j = Math.Min(i + 1, Columns);
                float f = col - i;
                return at(i) + (at(j) - at(i)) * f;
            }
            // The bottom follows the torn edge, never above the skin's cut there.
            float LowAt(float col)
            {
                int i = Math.Clamp((int)MathF.Floor(col), 0, Columns);
                return Low(i) + (Low(Math.Min(i + 1, Columns)) - Low(i)) * (col - i);
            }
            Vector3 C(int ia, int row)
            {
                float col = (float)ia * Columns / Across;
                float t = 2f * col / Columns - 1, th = -MathF.PI / 2 + MathF.PI * row / Rows;
                float x = cx + hx * (t * innerSign > 0 ? 1.14f : 1.03f) * t, lowY = LowAt(col) + drop * .02f, highY = top + extent.Y * .02f;
                float midY = (lowY + highY) * .5f, hy = (highY - lowY) * .5f;
                // A partial loss ends inside the thick of the face, so its pocket stays deep to the edge.
                float d = depth * MathF.Max(t * innerSign > 0 ? .9f : .12f, MathF.Sqrt(MathF.Max(0, 1 - t * t * .92f)));
                float frontZ = Interp(i => front[i], col);
                float neck = back + depth * .35f, f = neck + (frontZ + extent.Z * .01f - neck) * MathF.Pow((MathF.Sin(th) + 1) * .5f, .7f);
                // Soft folds of torn tissue.
                float fold = 1 + .035f * MathF.Sin(t * 9.1f + row * .45f) * MathF.Sin(row * .7f + t * 3);
                return new(x, midY + hy * MathF.Sin(th), f - d * MathF.Cos(th) * fold);
            }
            Vector4 Shade(int ia, int row)
            {
                float t = MathF.Abs(2f * ia / Across - 1), th = -MathF.PI / 2 + MathF.PI * row / Rows;
                float k = MathF.Cos(th); // 0 at the rim, 1 deepest
                var deep = Vector4.Lerp(muscle * 1.6f, throat * 1.5f, Math.Clamp(MathF.Pow(k, .6f) * .85f - t * .3f, 0, 1));
                float roof = Math.Clamp((th - .6f) / .5f, 0, 1);
                var colour = Vector4.Lerp(deep, Vector4.Lerp(palate, deep, .35f), roof);
                float n = .93f + .07f * MathF.Sin(ia * .9f + row * .5f) * MathF.Cos(ia * .37f - row * .8f);
                return colour * n;
            }
            void Vert(Vector3 p, Vector3 n, Vector4 colour) =>
                output.Add(new Vertex { Position = p, Normal = n, Tangent = new(Vector3.UnitX, 1), Colour = colour with { W = 1 }, Bones = (uint)bone, Weights = Vector4.UnitX });
            for (int c = 0; c < Across; c++)
                for (int r = 0; r < Rows; r++)
                {
                    var p00 = C(c, r); var p10 = C(c + 1, r); var p11 = C(c + 1, r + 1); var p01 = C(c, r + 1);
                    var n = Vector3.Cross(p10 - p00, p11 - p00);
                    if (n.LengthSquared() < 1e-14f) n = Vector3.Cross(p11 - p00, p01 - p00);
                    bool flip = Vector3.Dot(n, Vector3.UnitZ) < 0;
                    n = Unit(flip ? -n : n);
                    var q = new[] { (p00, Shade(c, r)), (p10, Shade(c + 1, r)), (p11, Shade(c + 1, r + 1)), (p01, Shade(c, r + 1)) };
                    int[] order = flip ? [0, 2, 1, 0, 3, 2] : [0, 1, 2, 0, 2, 3];
                    foreach (int i in order) Vert(q[i].Item1, n, q[i].Item2);
                }
            // Half a jaw: where the remaining half was torn from, a wall of raw flesh fills the face from just under its skin back to the throat,
            // larger than the opening, so no gap left by the cut shows through.
            if (variant is 1 or 2)
            {
                int inner = variant == 1 ? Across : 0;
                float wallX = cx + (inner == 0 ? -1 : 1) * hx * 1.1f, y0 = LowAt(inner == 0 ? 0 : Columns) - drop * .25f, y1 = top + extent.Y * .07f;
                var facing = new Vector3(inner == 0 ? 1 : -1, 0, 0);
                const int Up = 14, Deep = 8;
                Vector3? W(int i, int j)
                {
                    float y = y0 + (y1 - y0) * i / Up;
                    if (FrontAt(wallX, y) is not { } skinZ) return null;
                    float z0 = back - depth * .05f, z1 = skinZ - extent.Z * .006f;
                    return z1 <= z0 ? null : new Vector3(wallX, y, z0 + (z1 - z0) * j / Deep);
                }
                for (int i = 0; i < Up; i++)
                    for (int j = 0; j < Deep; j++)
                    {
                        if (W(i, j) is not { } a || W(i + 1, j) is not { } b || W(i + 1, j + 1) is not { } c || W(i, j + 1) is not { } d) continue;
                        var raw = Vector4.Lerp(muscle * 1.6f, torn, .35f + .25f * MathF.Sin(i * 1.3f + j * .7f)) * (.85f + .15f * j / Deep);
                        var n = facing;
                        foreach (var p in new[] { a, b, c, a, c, d }) Vert(p, n, raw);
                        foreach (var p in new[] { a, c, b, a, d, c }) Vert(p, -n, raw * .8f);
                    }
            }
            if (innerSign != 0)
            {
                float edgeX = cx + innerSign * hx * 1.02f, yTop = top + extent.Y * .01f, yLow = Low(innerSign > 0 ? Columns : 0);
                const int Along = 24, Bands = 5;
                var bruise = new Vector4(.22f, .08f, .10f, 1);
                Vector3? OnFace(float x, float y) => FrontAt(x, y) is { } z ? new Vector3(x, y, z + extent.Z * .032f) : null;
                for (int i = 0; i < Along; i++)
                    for (int b = 0; b < Bands; b++)
                    {
                        // The torn margin: wide and ragged, its width wandering along the tear.
                        float Reach(int k) => hx * (.14f + .16f * (.5f + .5f * MathF.Sin(k * 1.9f) * MathF.Cos(k * .7f + 1)));
                        float Y(int k) => yTop + (yLow - yTop) * k / Along;
                        float RimX(int k, int band) => edgeX + innerSign * Reach(k) * band / Bands;
                        if (OnFace(RimX(i, b), Y(i)) is not { } p00 || OnFace(RimX(i + 1, b), Y(i + 1)) is not { } p10
                            || OnFace(RimX(i + 1, b + 1), Y(i + 1)) is not { } p11 || OnFace(RimX(i, b + 1), Y(i)) is not { } p01) continue;
                        Vector4 Col(int band) => band == 0 ? torn * 1.4f : Vector4.Lerp(torn * 1.1f, bruise, MathF.Pow(MathF.Min(1, band / (float)(Bands - 1)), 1.6f));
                        var n = Unit(Vector3.Cross(p10 - p00, p01 - p00));
                        if (Vector3.Dot(n, Vector3.UnitZ) < 0) n = -n;
                        void V(Vector3 p, Vector4 c) => Vert(p, n, c);
                        bool flip = Vector3.Dot(Vector3.Cross(p10 - p00, p11 - p00), Vector3.UnitZ) < 0;
                        if (!flip) { V(p00, Col(b)); V(p10, Col(b)); V(p11, Col(b + 1)); V(p00, Col(b)); V(p11, Col(b + 1)); V(p01, Col(b + 1)); }
                        else { V(p00, Col(b)); V(p11, Col(b + 1)); V(p10, Col(b)); V(p00, Col(b)); V(p01, Col(b + 1)); V(p11, Col(b + 1)); }
                    }
                // A torn flap of lip and skin hanging from the corner of the remaining half.
                if (OnFace(edgeX + innerSign * hx * .02f, top - drop * .02f) is { } corner)
                {
                    var flap = new Vector4(.40f, .22f, .19f, 1);
                    const int Segs = 7;
                    Vector3 F(int k, float u)
                    {
                        float f = (float)k / Segs;
                        return corner + new Vector3(innerSign * (u * hx * .09f * (1 - .5f * f) - hx * .05f * f), -drop * .45f * f, extent.Z * (.012f + .02f * f * f));
                    }
                    for (int k = 0; k < Segs; k++)
                    {
                        var shade = Vector4.Lerp(flap, torn, .3f + .4f * k / Segs);
                        var a = F(k, 0); var b2 = F(k, 1); var c = F(k + 1, 1); var d = F(k + 1, 0);
                        foreach (var p in new[] { a, b2, c, a, c, d }) Vert(p, Vector3.UnitZ, shade);
                        foreach (var p in new[] { a, c, b2, a, d, c }) Vert(p, -Vector3.UnitZ, torn * .8f);
                    }
                }
            }
            // The ends of the pocket: walls of torn cheek closing it at each side, fanned from the middle of the opening.
            foreach (int end in innerSign == 0 ? Array.Empty<int>() : [innerSign > 0 ? Across : 0])
            {
                var hub = (C(end, 0) + C(end, Rows)) * .5f;
                var inward = new Vector3(end == 0 ? 1 : -1, 0, 0);
                for (int r = 0; r < Rows; r++)
                {
                    var a = C(end, r); var b = C(end, r + 1);
                    var n = Vector3.Cross(a - hub, b - hub);
                    if (n.LengthSquared() < 1e-14f) continue;
                    bool flip = Vector3.Dot(n, inward) < 0;
                    n = Unit(flip ? -n : n);
                    var wall = Shade(end, r) * .85f;
                    if (flip) { Vert(hub, n, wall); Vert(b, n, Shade(end, r + 1) * .85f); Vert(a, n, wall); }
                    else { Vert(hub, n, wall); Vert(a, n, wall); Vert(b, n, Shade(end, r + 1) * .85f); }
                }
            }
            // Rings swept along a path make the round parts: each ring is (centre, half size across, half size front to back).
            void Sweep(IReadOnlyList<(Vector3 Centre, float Across, float Deep)> rings, Vector3 side0, Vector3 deep0, Func<int, int, Vector4> colour, bool capEnds)
            {
                const int Sides = 16;
                Vector3 At(int r, int k)
                {
                    float a = MathF.Tau * k / Sides;
                    var (c, ax, dz) = rings[r];
                    Vector3 side = side0, deep = deep0;
                    if (rings.Count > 1)
                    {
                        var t = Unit(rings[Math.Min(r + 1, rings.Count - 1)].Centre - rings[Math.Max(r - 1, 0)].Centre);
                        side = Unit(side0 - t * Vector3.Dot(side0, t)); deep = Unit(Vector3.Cross(t, side));
                        if (Vector3.Dot(deep, deep0) < 0) deep = -deep;
                    }
                    return c + side * (ax * MathF.Cos(a)) + deep * (dz * MathF.Sin(a));
                }
                for (int r = 0; r + 1 < rings.Count; r++)
                    for (int k = 0; k < Sides; k++)
                    {
                        var mid = (rings[r].Centre + rings[r + 1].Centre) * .5f;
                        var outward = (At(r, k) + At(r, k + 1) + At(r + 1, k) + At(r + 1, k + 1)) * .25f - mid;
                        Quad(At(r, k), At(r, k + 1), At(r + 1, k + 1), At(r + 1, k), colour(r, k), outward);
                    }
                if (!capEnds) return;
                foreach (int r in new[] { 0, rings.Count - 1 })
                {
                    var away = rings[r].Centre - rings[r == 0 ? 1 : r - 1].Centre;
                    for (int k = 0; k < Sides; k++) Tri(rings[r].Centre + away * .15f, At(r, k), At(r, k + 1), colour(r, k), away);
                }
            }
            float H(int i, float salt) => .5f + .5f * MathF.Sin(i * 12.9898f + salt * 78.233f) * MathF.Cos(i * 4.1f + salt * 2.7f);
            // The arch of the upper teeth, just behind the lip, following the palate round.
            const int Teeth = 14;
            float toothY = top - drop * .045f;
            Vector3 Arch(float a)
            {
                float lipZ = FrontAt(faceCx + faceHx * .7f * MathF.Sin(a), top) ?? lip;
                return new(faceCx + faceHx * .72f * MathF.Sin(a), toothY, lipZ - extent.Z * .04f - depth * .38f * (1 - MathF.Cos(a)));
            }
            // Torn gum: a swollen ridge along the arch, bulging over each tooth root.
            var gumRings = new List<(Vector3, float, float)>();
            for (int i = 0; i <= 90; i++)
            {
                float a = -1.32f + 2.64f * i / 90;
                if (MathF.Abs(Arch(a).X - cx) > hx * .97f) continue; // the teeth are only bared where the jaw is gone
                float bulge = .75f + .25f * MathF.Abs(MathF.Cos(a * Teeth / 2.64f * MathF.PI));
                gumRings.Add((Arch(a) + new Vector3(0, drop * .055f, 0), drop * .04f * bulge, extent.Z * .026f * bulge));
            }
            var gum = Vector4.Lerp(palate, torn, .45f);
            if (gumRings.Count > 1) Sweep(gumRings, Vector3.UnitY, Vector3.UnitZ, (r, k) => gum * (.9f + .1f * MathF.Sin(r * .7f)), true);
            for (int i = 0; i < Teeth; i++)
            {
                if (i is 3 or 11) continue; // knocked out
                float a = -1.25f + 2.5f * (i + .5f + (H(i, 1) - .5f) * .25f) / Teeth;
                if (MathF.Abs(Arch(a).X - cx) > hx * .9f) continue;
                bool incisor = MathF.Abs(a) < .5f, canine = !incisor && MathF.Abs(a) < .75f;
                float len = drop * (incisor ? .10f : canine ? .115f : .075f) * (.85f + .3f * H(i, 2)) * (i is 6 ? .5f : 1); // one snapped
                float wide = hx * (incisor ? .055f : canine ? .05f : .07f) * (.9f + .2f * H(i, 4));
                float thick = extent.Z * (incisor ? .016f : .026f);
                var root = Arch(a) + new Vector3(0, drop * .03f, 0);
                // Teeth splay a little and some are knocked crooked.
                var lean = Unit(new Vector3((H(i, 5) - .5f) * .35f, -1, (H(i, 6) - .5f) * .3f + (i is 2 or 9 ? .45f : 0)));
                var rings = new List<(Vector3, float, float)>();
                for (int k = 0; k <= 8; k++)
                {
                    float f = k / 8f;
                    // Narrow at the neck, full at the crown, a thin edge (incisor) or blunt point (canine) at the tip.
                    float w = f < .3f ? .75f + f : 1 - (incisor ? .1f : canine ? .6f : .25f) * MathF.Pow(MathF.Max(0, f - .5f) * 2, 1.5f);
                    float d = incisor ? 1 - .6f * f : w;
                    rings.Add((root + lean * len * f, wide * w, thick * d));
                }
                var enamel = Vector4.Lerp(tooth, new Vector4(.62f, .52f, .36f, 1), H(i, 7) * .6f);
                Sweep(rings, Vector3.UnitX, Vector3.UnitZ, (r, k) => enamel * (r == 0 ? .7f : 1), true);
            }
        }
        else
        {
            // Healed: the face's own skin, taken from the surface that was there and sunk in where the jaw is gone, deepest in the middle
            // of the old wound and meeting the untouched skin at its edge, so there is no seam to see. The jaw stays gone.
            const int Wide = 72, Tall = 40;
            float x0 = cx - hx * (innerSign > 0 ? 1.06f : innerSign < 0 ? 1.16f : 1.06f), x1 = cx + hx * (innerSign < 0 ? 1.06f : innerSign > 0 ? 1.16f : 1.06f);
            float yHigh = top + extent.Y * .035f;
            float LowFor(float x)
            {
                float col = Math.Clamp((x - (cx - hx)) / (2 * hx) * Columns, 0, Columns);
                int i = Math.Min((int)col, Columns - 1);
                return Edge(i) + (Edge(i + 1) - Edge(i)) * (col - i) - drop * .3f;
            }
            (Vector3 Position, Vector2 Uv)? S(int i, int j)
            {
                float u = (float)i / Wide, v = (float)j / Tall, x = x0 + (x1 - x0) * u;
                float y = LowFor(x) + (yHigh - LowFor(x)) * v;
                if (Project(triangles, new(x, y, (min.Z + max.Z) * .5f), Vector3.UnitZ, reach) is not { } hit) return null;
                // No chin any more: from just under the upper lip the skin runs back and down to the throat, slightly hollow, and only at the
                // wound's sides and top does it rise to meet the face that is still there.
                float faceZ = hit.Position.Z + extent.Z * .028f;
                float lipZ = (FrontAt(x, top) ?? hit.Position.Z) + extent.Z * .028f, neckZ = back + depth * .3f;
                float vv = Math.Clamp(v / .85f, 0, 1);
                float sheet = neckZ + (lipZ - neckZ) * MathF.Pow(vv, 1.3f) - extent.Z * .03f * MathF.Sin(MathF.PI * vv);
                float side = MathF.Pow(MathF.Sin(MathF.PI * u), .35f) * (v <= .85f ? 1 : 1 - (v - .85f) / .15f) * MathF.Min(1, v / .32f);
                float pucker = extent.Z * .005f * MathF.Sin(u * 23 + v * 7) * MathF.Sin(MathF.PI * vv) * side;
                float z = faceZ + (MathF.Min(sheet, faceZ) - faceZ) * side + pucker;
                return (new(x, y, z), hit.Uv);
            }
            // The sides of the cheeks were cut too: their own skin, found from the side, closes them again.
            foreach (int sign in new[] { -1, 1 })
            {
                if (sign == innerSign) continue;
                float wallX = cx + sign * hx * 1.0f;
                const int Up = 30, Back = 22;
                (Vector3 Position, Vector2 Uv)? Q(int i, int j)
                {
                    float y = LowFor(wallX) + (yHigh - LowFor(wallX)) * i / Up;
                    // Only back to where the healed skin runs: the side keeps no chin.
                    float v = (y - LowFor(wallX)) / (yHigh - LowFor(wallX)), vv = Math.Clamp(v / .85f, 0, 1);
                    float lipZ = (FrontAt(wallX, top) ?? lip) + extent.Z * .028f, neckZ = back + depth * .3f;
                    float sheet = v > .85f ? lipZ : neckZ + (lipZ - neckZ) * MathF.Pow(vv, 1.3f) - extent.Z * .03f * MathF.Sin(MathF.PI * vv);
                    float zBack = back - depth * .1f, z = zBack + (MathF.Max(sheet, zBack + extent.Z * .01f) - zBack) * j / Back;
                    if (Project(triangles, new(wallX - sign * hx * .5f, y, z), new Vector3(sign, 0, 0), reach) is not { } hit) return null;
                    return (hit.Position + new Vector3(sign * extent.X * .02f, 0, 0), hit.Uv);
                }
                for (int i = 0; i < Up; i++)
                    for (int j = 0; j < Back; j++)
                    {
                        if (Q(i, j) is not { } a || Q(i + 1, j) is not { } b || Q(i + 1, j + 1) is not { } c || Q(i, j + 1) is not { } d) continue;
                        float spread = MathF.Max(MathF.Max(Vector2.Distance(a.Uv, b.Uv), Vector2.Distance(a.Uv, c.Uv)), Vector2.Distance(a.Uv, d.Uv));
                        if (spread > .15f) { b.Uv = a.Uv; c.Uv = a.Uv; d.Uv = a.Uv; }
                        var n = Unit(Vector3.Cross(b.Position - a.Position, c.Position - a.Position));
                        bool flip = n.X * sign < 0;
                        if (flip) n = -n;
                        void V((Vector3 Position, Vector2 Uv) p) =>
                            scarSkin.Add(new Vertex { Position = p.Position, Normal = n, Tangent = new(Vector3.UnitZ, 1), Uv = p.Uv, Colour = Vector4.One, Bones = (uint)bone, Weights = Vector4.UnitX });
                        if (!flip) { V(a); V(b); V(c); V(a); V(c); V(d); } else { V(a); V(c); V(b); V(a); V(d); V(c); }
                    }
            }
            for (int i = 0; i < Wide; i++)
                for (int j = 0; j < Tall; j++)
                {
                    if (S(i, j) is not { } a || S(i + 1, j) is not { } b || S(i + 1, j + 1) is not { } c || S(i, j + 1) is not { } d) continue;
                    float spread = MathF.Max(MathF.Max(Vector2.Distance(a.Uv, b.Uv), Vector2.Distance(a.Uv, c.Uv)), Vector2.Distance(a.Uv, d.Uv));
                    if (spread > .15f) { b.Uv = a.Uv; c.Uv = a.Uv; d.Uv = a.Uv; }
                    var n = Unit(Vector3.Cross(b.Position - a.Position, c.Position - a.Position));
                    bool flip = n.Z < 0;
                    if (flip) n = -n;
                    void V((Vector3 Position, Vector2 Uv) p) =>
                        scarSkin.Add(new Vertex { Position = p.Position, Normal = n, Tangent = new(Vector3.UnitX, 1), Uv = p.Uv, Colour = Vector4.One, Bones = (uint)bone, Weights = Vector4.UnitX });
                    if (!flip) { V(a); V(b); V(c); V(a); V(c); V(d); } else { V(a); V(c); V(b); V(a); V(d); V(c); }
                }
        }
        // The face below the upper lip is gone: the jaw, chin and lower lip, between the cheeks.
        // One slab per column, its bottom sloping along the torn edge.
        var skin = new List<CutVolume>();
        for (int c = 0; c < Columns; c++)
        {
            float x0 = c == 0 ? cx - hx * 1.02f : X(c), x1 = c + 1 >= Columns ? cx + hx * 1.02f : X(c + 1);
            // The bottom slopes from this column's edge to the next, so the cut follows the curve.
            float slope = (Low(c + 1) - Low(c)) / (X(c + 1) - X(c)), norm = MathF.Sqrt(1 + slope * slope);
            skin.Add(new([
                new(new(0, -1, 0, top + extent.Y * .005f), MorphedDistance: true),
                new(new(0, 0, 1, -back), MorphedDistance: true),
                new(new(1, 0, 0, -x0), MorphedDistance: true),
                new(new(-1, 0, 0, x1), MorphedDistance: true),
                new(new(-slope / norm, 1 / norm, 0, (slope * X(c) - Low(c)) / norm), MorphedDistance: true),
            ], Vector3.UnitZ, FrontOnly: false));
        }
        if (innerSign != 0)
        {
            float edgeX = cx + innerSign * hx * 1.02f, yTop = top + extent.Y * .005f, yLow = Low(innerSign > 0 ? Columns : 0);
            const int Notches = 7;
            for (int i = 0; i < Notches; i++)
            {
                float y0 = yTop + (yLow - yTop) * (i + .1f) / Notches, y1 = yTop + (yLow - yTop) * (i + .9f) / Notches;
                float bite = hx * (.025f + .06f * (.5f + .5f * MathF.Sin(i * 2.4f + 1.1f)));
                float near = edgeX - innerSign * hx * .01f, far = edgeX + innerSign * bite;
                float lo = MathF.Min(near, far), hi = MathF.Max(near, far);
                skin.Add(new([
                    new(new(0, -1, 0, MathF.Max(y0, y1)), MorphedDistance: true),
                    new(new(0, 1, 0, -MathF.Min(y0, y1)), MorphedDistance: true),
                    new(new(0, 0, 1, -back), MorphedDistance: true),
                    new(new(1, 0, 0, -lo), MorphedDistance: true),
                    new(new(-1, 0, 0, hi), MorphedDistance: true),
                ], Vector3.UnitZ, FrontOnly: false));
            }
        }
        CutHalfspace[] rules = [new(new(0, 1, 0, -1_000_000), 1, 6)];
        var frame = new HeadReliefFrame(new(cx, top, lip), Vector3.UnitZ, Vector3.UnitX, hx, drop * .5f);
        OgreMesh? healedSkin = null;
        if (scarSkin.Count > 0)
        {
            // Smooth shading: each corner takes the mean normal of the triangles meeting there.
            var sums = new Dictionary<Vector3, Vector3>();
            foreach (var v in scarSkin) sums[v.Position] = sums.GetValueOrDefault(v.Position) + v.Normal;
            for (int i = 0; i < scarSkin.Count; i++)
                scarSkin[i] = scarSkin[i] with { Normal = Unit(sums[scarSkin[i].Position]) };
            healedSkin = MeshCut.FromTriangles(scarSkin, body.SkeletonName);
            if (body.SubMeshes.FirstOrDefault()?.MaterialName is { } material)
                foreach (var sub in healedSkin.SubMeshes) sub.MaterialName = material;
        }
        if (output.Count > 0)
        {
            var byPosition = new Dictionary<Vector3, List<Vector3>>();
            foreach (var v in output)
            {
                if (!byPosition.TryGetValue(v.Position, out var list)) byPosition[v.Position] = list = [];
                list.Add(v.Normal);
            }
            for (int i = 0; i < output.Count; i++)
            {
                var own = output[i].Normal; var sum = Vector3.Zero;
                foreach (var n in byPosition[output[i].Position]) if (Vector3.Dot(n, own) > .5f) sum += n;
                output[i] = output[i] with { Normal = Unit(sum) };
            }
        }
        return new(skin, skin, skin, rules, output.Count == 0 ? null : MeshCut.FromTriangles(output, body.SkeletonName), frame) { HealedSkin = healedSkin };
    }

    static Vertex? Project(List<Vertex> source, Vector3 point, Vector3 normal, float reach)
    {
        var start = point + normal * reach;
        var direction = -normal;
        float best = float.MaxValue;
        Vertex? found = null;
        for (int i = 0; i + 2 < source.Count; i += 3)
        {
            var a = source[i]; var b = source[i + 1]; var c = source[i + 2];
            var e1 = b.Position - a.Position; var e2 = c.Position - a.Position;
            var cross = Vector3.Cross(direction, e2);
            float determinant = Vector3.Dot(e1, cross);
            if (MathF.Abs(determinant) < 1e-7f) continue;
            var delta = start - a.Position;
            float u = Vector3.Dot(delta, cross) / determinant;
            if (u < -.00001f || u > 1.00001f) continue;
            var q = Vector3.Cross(delta, e1);
            float v = Vector3.Dot(direction, q) / determinant;
            if (v < -.00001f || u + v > 1.00001f) continue;
            float t = Vector3.Dot(e2, q) / determinant;
            if (t < 0 || t > reach * 2 || t >= best) continue;
            var n = Unit(a.Normal * (1 - u - v) + b.Normal * u + c.Normal * v);
            if (Vector3.Dot(n, normal) < .05f) continue;
            best = t;
            found = a with { Position = start + direction * t, Normal = n };
        }
        return found;
    }

    static Vector3 Unit(Vector3 p) => p.LengthSquared() > 1e-12f ? Vector3.Normalize(p) : Vector3.UnitX;
    static (float Length, float Width) Dimensions(int profile, int mechanism)
    {
        bool heavy = profile >= 3;
        if (mechanism == 2) return heavy ? (.24f, .12f) : (.20f, .095f);
        if (mechanism == 3) return heavy ? (.36f, .23f) : (.30f, .19f);
        return ((profile % 3) switch { 1 => .53f * (heavy ? 1.08f : 1), 2 => heavy ? .58f : .52f, _ => .62f * (heavy ? 1.12f : 1) }, .105f * (heavy ? 1.3f : 1));
    }
    static float ShapeWidth(float u, float length, float width, int mechanism) => mechanism switch
    {
        2 => width * MathF.Pow(MathF.Max(0, 1 - MathF.Abs(u) / length), .8f) * (1 + .08f * MathF.Sin(u * 69)),
        3 => width * MathF.Pow(MathF.Max(0, 1 - MathF.Abs(u) / length), .55f) * (1 + .20f * MathF.Sin(u * 51) + .12f * MathF.Sin(u * 97) + .08f * MathF.Cos(u * 39)),
        _ => width * MathF.Pow(MathF.Max(0, 1 - MathF.Abs(u) / length), .65f) * (1 + .10f * MathF.Sin(u * 47) + .06f * MathF.Sin(u * 83)),
    };
    static float ShapeBend(float u, int mechanism) => mechanism switch
    {
        2 => .003f * MathF.Sin(u * 53), 3 => .025f * MathF.Sin(u * 37) + .010f * MathF.Sin(u * 83),
        _ => .008f * MathF.Sin(u * 15) + .003f * MathF.Sin(u * 37),
    };
    static float ShapeCleft(float u, float length, int mechanism) => mechanism switch
    {
        2 => .34f + .12f * MathF.Exp(-MathF.Pow(u / (length * .45f), 2)),
        3 => Math.Clamp(.40f + .14f * MathF.Sin(u * 43) + .10f * MathF.Exp(-MathF.Pow(u / (length * .6f), 2)), .25f, .65f),
        _ => .24f + .20f * MathF.Exp(-MathF.Pow((u - .12f) / .20f, 2)),
    };
}
