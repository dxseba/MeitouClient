using System.Numerics;
using Meitou.Brutality.Rendering;
using Meitou.Data.Characters;
using Meitou.Data.Ogre;
using Meitou.Game.Rendering.Frame;

namespace Meitou.Brutality;

/// <summary>
/// Cut-off fingers. Kenshi's human skeletons end at the hand bone (the fingers are modelled but skinned to the hand alone), so a
/// severed finger is found in the mesh itself: past a knuckle line the hand's surface falls apart into separate connected
/// pieces, one per finger, and the cut finger's triangles are dropped whole, curl and all. The opening left at its base is
/// closed with a cap on the real rim, flesh at the edge and bone at the core; once the hand or foot has healed, with the skin drawn
/// over it instead.
/// </summary>
internal static class StockFingerMesh
{
    static readonly bool trace = Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_TRACE_HITS") == "1";

    /// <summary>
    /// Per source submesh, its index list without the cut fingers (null: unchanged), the open stumps' caps, and the healed stumps' skin
    /// (in the body's own texture, to be drawn with its skin).
    /// </summary>
    internal sealed record Cut(uint[]?[] Indices, OgreMesh? Stumps, OgreMesh? Healed = null);

    readonly record struct Corner(int Part, uint Index);

    /// <summary>
    /// The cut-down index lists and stump caps for the fingers of <paramref name="mask"/> and the toes of <paramref name="toeMask"/>
    /// (bits 0-4 left, 5-9 right); null when none apply. The digits of <paramref name="healedMask"/> and <paramref name="healedToes"/> are
    /// closed over with skin.
    /// </summary>
    internal static Cut? Build(OgreMesh mesh, SkeletonRig rig, CharacterAppearance look, int mask, int toeMask = 0,
        int healedMask = 0, int healedToes = 0)
    {
        if (((mask | toeMask) & StockBrokenFingers.AllMask) == 0 || mesh.SkeletonName is not { } skeleton) return null;
        var model = MeshCut.SourceModel(mesh, rig.BoneCount);
        var palette = StockTissuePalette.For(look);
        var removed = new HashSet<(int Part, int Triangle)>();
        var caps = new List<Vertex>();
        var skin = new List<Vertex>();
        foreach (var (name, shift) in new[] { ("L", 0), ("R", StockBrokenFingers.FingersPerHand) })
        {
            int cut = mask >> shift & StockBrokenFingers.LeftMask;
            if (cut == 0 || rig.Handle($"Bip01 {name} Hand") is not int hand || rig.Handle($"Bip01 {name} Forearm") is not int forearm) continue;
            var wrist = rig.BindPosition[hand];
            var along = wrist - rig.BindPosition[forearm];
            if (along.LengthSquared() < 1e-10f) continue;
            along = Vector3.Normalize(along);
            CutHand(model, hand, wrist, along, cut, healedMask >> shift & StockBrokenFingers.LeftMask, name, removed, caps, skin, palette, toes: false);
        }
        foreach (var (name, shift) in new[] { ("L", 0), ("R", StockBrokenFingers.FingersPerHand) })
        {
            // The toes ride on the toe bone, from the ball of the foot forward.
            int cut = toeMask >> shift & StockBrokenFingers.LeftMask;
            if (cut == 0 || rig.Handle($"Bip01 {name} Toe0") is not int toe || rig.Handle($"Bip01 {name} Foot") is not int foot) continue;
            var ball = rig.BindPosition[toe];
            var along = ball - rig.BindPosition[foot];
            if (along.LengthSquared() < 1e-10f) continue;
            along = Vector3.Normalize(along);
            CutHand(model, toe, ball, along, cut, healedToes >> shift & StockBrokenFingers.LeftMask, name, removed, caps, skin, palette, toes: true);
        }
        if (removed.Count == 0) return null;

        var indices = new uint[]?[mesh.SubMeshes.Count];
        for (int p = 0; p < model.Parts.Count; p++)
        {
            var part = model.Parts[p];
            if (!removed.Any(entry => entry.Part == p)) continue;
            var kept = new List<uint>(part.Indices.Length);
            for (int i = 0; i + 2 < part.Indices.Length; i += 3)
                if (!removed.Contains((p, i))) kept.AddRange([part.Indices[i], part.Indices[i + 1], part.Indices[i + 2]]);
            indices[part.SubMeshIndex] = [.. kept];
        }
        OgreMesh? stumps = null;
        if (caps.Count > 0)
        {
            stumps = MeshCut.FromTriangles(caps, skeleton);
            OgreMeshWeld.Apply(stumps);
        }
        OgreMesh? healed = null;
        if (skin.Count > 0)
        {
            healed = MeshCut.FromTriangles(skin, skeleton);
            if (mesh.SubMeshes.FirstOrDefault()?.MaterialName is { } material)
                foreach (var sub in healed.SubMeshes) sub.MaterialName = material;
        }
        if (trace) Console.WriteLine($"Brutality stock digit stumps open={caps.Count / 3} healed={skin.Count / 3} triangles");
        return new(indices, stumps, healed);
    }

    static void CutHand(Model model, int hand, Vector3 wrist, Vector3 along, int cut, int healed, string name,
        HashSet<(int, int)> removed, List<Vertex> caps, List<Vertex> skin, StockTissuePalette palette, bool toes)
    {
        string kind = toes ? "toe" : "finger";
        // The hand's triangles (all corners carried mostly by the hand bone), with seam-split corners welded by position.
        var weld = new Dictionary<(int, int, int), int>();
        var positions = new List<Vector3>();
        var corners = new List<Vertex>();   // the first source corner welded into each position: its skin texture and weights
        var triangles = new List<(int Part, int Triangle, int A, int B, int C)>();
        Vertex? template = null;
        for (int p = 0; p < model.Parts.Count; p++)
        {
            var part = model.Parts[p];
            var v = part.Vertices;
            for (int i = 0; i + 2 < part.Indices.Length; i += 3)
            {
                uint ia = part.Indices[i], ib = part.Indices[i + 1], ic = part.Indices[i + 2];
                if (ia >= v.Length || ib >= v.Length || ic >= v.Length
                    || Dominant(v[ia]) != hand || Dominant(v[ib]) != hand || Dominant(v[ic]) != hand) continue;
                template ??= v[ia];
                triangles.Add((p, i, Weld(v[ia]), Weld(v[ib]), Weld(v[ic])));
            }
        }
        if (triangles.Count < (toes ? 20 : 40) || template is not { } source) return;
        var t = positions.Select(position => Vector3.Dot(position - wrist, along)).ToArray();
        float reach = t.Max();
        if (!(reach > 1e-4f)) return;

        // Raise the knuckle line until the surface past it parts into four or five sizeable pieces: the fingers and thumb.
        List<int[]>? pieces = null;
        float knuckle = 0;
        for (float fraction = toes ? .1f : .4f; fraction <= .86f && pieces is null; fraction += .02f)
        {
            knuckle = reach * fraction;
            var found = Pieces(fraction * reach);
            if (found.Count is 4 or 5 || toes && found.Count == 3 && fraction > .7f) pieces = found;
        }
        if (pieces is null)
        {
            if (trace) Console.WriteLine($"Brutality stock {kind} cut side={name} triangles={triangles.Count} found no separate digits");
            return;
        }

        // Across the hand: the widest spread of the pieces' centres.
        var centres = pieces.Select(piece => piece.Aggregate(Vector3.Zero, (sum, i) => sum + positions[i]) / piece.Length).ToArray();
        var middle = centres.Aggregate(Vector3.Zero, (sum, c) => sum + c) / centres.Length;
        var across = Widest([.. centres.Select(c => Flatten(c - middle, along))]);
        // The thumb is the piece that starts nearest the wrist when there are five; the index finger lies next to it.
        int thumb = -1;
        if (pieces.Count == 5 && !toes)
            thumb = Enumerable.Range(0, 5).MinBy(k => pieces[k].Min(i => t[i]));
        var order = Enumerable.Range(0, pieces.Count).Where(k => k != thumb).OrderBy(k => Vector3.Dot(centres[k], across)).ToList();
        // With four pieces, a clearly shorter one at either edge is the thumb's tip rather than a finger.
        if (thumb < 0 && order.Count == 4 && !toes)
        {
            float Length(int k) => pieces[k].Max(i => t[i]);
            float others(int skip) => order.Where(k => k != skip).Min(Length);
            foreach (int edge in new[] { order[0], order[^1] })
                if (Length(edge) < others(edge) - reach * .05f && (thumb < 0 || Length(edge) < Length(thumb))) thumb = edge;
            if (thumb >= 0) order.Remove(thumb);
        }
        if (thumb >= 0 && Vector3.Dot(centres[thumb] - middle, across) > 0) order.Reverse();
        // The big toe is the bigger of the two outer pieces; the toes run from it to the little toe.
        if (toes && pieces[order[^1]].Length > pieces[order[0]].Length) order.Reverse();
        // Fingers 1-4 (index to little) in order; the thumb is its own piece, or goes with the index finger without one.
        int PieceOf(int finger) => toes ? order[Math.Min(finger, order.Count - 1)]
            : finger == 0 ? thumb >= 0 ? thumb : order[0] : order[Math.Min(finger - 1, order.Count - 1)];
        if (trace)
            Console.WriteLine(FormattableString.Invariant($"Brutality stock {kind} cut side={name} triangles={triangles.Count} knuckle={knuckle / reach:F2} pieces=[{string.Join(", ", pieces.Select((p, k) => $"{p.Length}@t{p.Min(i => t[i]) / reach:F2}-{p.Max(i => t[i]) / reach:F2}/x{Vector3.Dot(centres[k], across):F2}"))}] thumb={thumb} mask={cut:X}"));

        var gone = new HashSet<int>();
        var done = new HashSet<int>();
        for (int finger = 0; finger < StockBrokenFingers.FingersPerHand; finger++)
        {
            if ((cut >> finger & 1) == 0 || !done.Add(PieceOf(finger))) continue;
            // The fingers are joined well past the real knuckles; take the finger down to them, between the halfway marks to its neighbours.
            int k = PieceOf(finger), at = order.IndexOf(k);
            float Low(int index) => pieces[index].Min(i => Vector3.Dot(positions[i], across));
            float High(int index) => pieces[index].Max(i => Vector3.Dot(positions[i], across));
            float from = at > 0 ? (High(order[at - 1]) + Low(k)) / 2 : float.NegativeInfinity;
            float to = at >= 0 && at < order.Count - 1 ? (High(k) + Low(order[at + 1])) / 2 : float.PositiveInfinity;
            if (at < 0) (from, to) = (Low(k), High(k));
            float floor = Math.Max(reach * (toes ? .05f : .5f), knuckle - reach * .16f);
            var piece = new HashSet<int>(pieces[k]);
            for (int i = 0; i < positions.Count; i++)
                if (t[i] > floor && Vector3.Dot(positions[i], across) is var x && x >= from && x <= to) piece.Add(i);
            var edges = new Dictionary<(int, int), (int Removed, int Kept)>();
            foreach (var tri in triangles)
            {
                bool drop = piece.Contains(tri.A) && piece.Contains(tri.B) && piece.Contains(tri.C);
                if (drop) removed.Add((tri.Part, tri.Triangle));
                foreach (var (x, y) in new[] { (tri.A, tri.B), (tri.B, tri.C), (tri.C, tri.A) })
                {
                    var key = x < y ? (x, y) : (y, x);
                    var count = edges.GetValueOrDefault(key);
                    edges[key] = drop ? (count.Removed + 1, count.Kept) : (count.Removed, count.Kept + 1);
                }
            }
            // The rim: edges between a dropped and a kept triangle.
            var rim = edges.Where(pair => pair.Value.Removed > 0 && pair.Value.Kept > 0).Select(pair => pair.Key).ToList();
            var tip = piece.Aggregate(Vector3.Zero, (sum, i) => sum + positions[i]) / piece.Count;
            foreach (var loop in Loops(rim))
            {
                if (loop.Count < 3) continue;
                if ((healed >> finger & 1) != 0) AddSkin(skin, [.. loop.Select(i => corners[i])], tip);
                else AddCap(caps, source, [.. loop.Select(i => positions[i])], tip, palette);
            }
        }

        int Weld(in Vertex corner)
        {
            var position = corner.Position;
            var key = ((int)MathF.Round(position.X * 4000), (int)MathF.Round(position.Y * 4000), (int)MathF.Round(position.Z * 4000));
            if (weld.TryGetValue(key, out int index)) return index;
            weld.Add(key, index = positions.Count);
            positions.Add(position);
            corners.Add(corner);
            return index;
        }

        // Connected pieces of the surface wholly past the line, at least 2% of the hand's triangles each.
        List<int[]> Pieces(float line)
        {
            var parent = Enumerable.Range(0, positions.Count).ToArray();
            int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            int past = 0;
            foreach (var tri in triangles)
            {
                if (t[tri.A] <= line || t[tri.B] <= line || t[tri.C] <= line) continue;
                past++;
                parent[Root(tri.B)] = Root(tri.A);
                parent[Root(tri.C)] = Root(tri.A);
            }
            var members = new Dictionary<int, List<int>>();
            var counts = new Dictionary<int, int>();
            foreach (var tri in triangles)
                if (t[tri.A] > line && t[tri.B] > line && t[tri.C] > line)
                    counts[Root(tri.A)] = counts.GetValueOrDefault(Root(tri.A)) + 1;
            for (int i = 0; i < positions.Count; i++)
                if (t[i] > line && counts.ContainsKey(Root(i))) (members.TryGetValue(Root(i), out var list) ? list : members[Root(i)] = []).Add(i);
            return [.. members.Where(pair => counts[pair.Key] >= triangles.Count * .02f).Select(pair => pair.Value.ToArray())];
        }
    }

    static int Dominant(in Vertex vertex)
    {
        int best = 0;
        for (int k = 1; k < 4; k++) if (vertex.Weights[k] > vertex.Weights[best]) best = k;
        return (int)(vertex.Bones >> (best * 8) & 255);
    }

    /// <summary>The rim edges chained into closed loops of welded corners (open chains are kept as they are).</summary>
    static List<List<int>> Loops(List<(int, int)> edges)
    {
        var next = new Dictionary<int, List<int>>();
        foreach (var (a, b) in edges)
        {
            (next.TryGetValue(a, out var la) ? la : next[a] = []).Add(b);
            (next.TryGetValue(b, out var lb) ? lb : next[b] = []).Add(a);
        }
        var used = new HashSet<(int, int)>();
        var loops = new List<List<int>>();
        foreach (var (a, b) in edges)
        {
            if (used.Contains(a < b ? (a, b) : (b, a))) continue;
            var loop = new List<int> { a };
            int previous = a, current = b;
            used.Add(a < b ? (a, b) : (b, a));
            while (current != a && loop.Count <= edges.Count)
            {
                loop.Add(current);
                int step = -1;
                foreach (int candidate in next[current])
                {
                    var key = current < candidate ? (current, candidate) : (candidate, current);
                    if (candidate == previous || used.Contains(key)) continue;
                    step = candidate;
                    used.Add(key);
                    break;
                }
                if (step < 0) break;
                (previous, current) = (current, step);
            }
            loops.Add(loop);
        }
        return loops;
    }

    /// <summary>Closes the opening: its rim points in order round their centre, filled flesh at the edge and bone at the core, seen from both sides.</summary>
    static void AddCap(List<Vertex> triangles, Vertex template, List<Vector3> rim, Vector3 tip, StockTissuePalette palette)
    {
        var centre = rim.Aggregate(Vector3.Zero, (sum, p) => sum + p) / rim.Count;
        var normal = tip - centre;
        if (normal.LengthSquared() < 1e-12f) return;
        normal = Vector3.Normalize(normal);
        var u = Vector3.Normalize(Flatten(rim.MaxBy(p => Vector3.DistanceSquared(p, centre)) - centre, normal));
        var w = Vector3.Cross(normal, u);
        var ring = rim;
        Vertex V(Vector3 p, Vector4 colour, Vector3 facing) => template with { Position = p, Normal = facing, Colour = colour, Uv = Vector2.Zero };
        foreach (bool front in new[] { true, false })
        {
            var facing = front ? normal : -normal;
            void Tri(Vertex a, Vertex b, Vertex c)
            {
                triangles.Add(a);
                triangles.Add(front ? b : c);
                triangles.Add(front ? c : b);
            }
            for (int i = 0; i < ring.Count; i++)
            {
                var p = ring[i];
                var q = ring[(i + 1) % ring.Count];
                var pc = Vector3.Lerp(centre, p, .45f);
                var qc = Vector3.Lerp(centre, q, .45f);
                Tri(V(pc, palette.Flesh, facing), V(p, palette.Flesh, facing), V(q, palette.Flesh, facing));
                Tri(V(pc, palette.Flesh, facing), V(q, palette.Flesh, facing), V(qc, palette.Flesh, facing));
                Tri(V(centre, palette.Bone, facing), V(pc, palette.Bone, facing), V(qc, palette.Bone, facing));
            }
        }
    }

    /// <summary>
    /// A healed stump: the rim's own skin drawn over the end in a low dome towards where the digit was, its texture carried in from the rim.
    /// </summary>
    static void AddSkin(List<Vertex> triangles, List<Vertex> rim, Vector3 tip)
    {
        var centre = rim.Aggregate(Vector3.Zero, (sum, p) => sum + p.Position) / rim.Count;
        var outward = tip - centre;
        if (outward.LengthSquared() < 1e-12f) return;
        outward = Vector3.Normalize(outward);
        float radius = rim.Average(p => Vector3.Distance(p.Position, centre));
        var top = centre + outward * radius * .55f;
        var uv = rim.Aggregate(Vector2.Zero, (sum, p) => sum + p.Uv) / rim.Count;
        var apex = rim[0] with { Position = top, Normal = outward, Uv = uv };
        Vertex Mid(in Vertex p) => p with
        {
            Position = Vector3.Lerp(p.Position, top, .5f) + outward * radius * .15f,
            Normal = Vector3.Normalize(Vector3.Lerp(p.Normal, outward, .6f)), Uv = Vector2.Lerp(p.Uv, uv, .5f),
        };
        void Face(in Vertex a, in Vertex b, in Vertex c)
        {
            bool flip = Vector3.Dot(Vector3.Cross(b.Position - a.Position, c.Position - a.Position), outward) < 0;
            triangles.Add(a); triangles.Add(flip ? c : b); triangles.Add(flip ? b : c);
        }
        for (int i = 0; i < rim.Count; i++)
        {
            var a = rim[i];
            var b = rim[(i + 1) % rim.Count];
            var aMid = Mid(a); var bMid = Mid(b);
            Face(a, b, bMid); Face(a, bMid, aMid); Face(aMid, bMid, apex);
        }
    }

    static Vector3 Flatten(Vector3 v, Vector3 axis) => v - axis * Vector3.Dot(v, axis);

    /// <summary>The principal direction of the points (power iteration on their scatter), a unit vector.</summary>
    static Vector3 Widest(Vector3[] points)
    {
        Vector3 x = Vector3.Zero, y = Vector3.Zero, z = Vector3.Zero;
        foreach (var p in points)
        {
            x += p * p.X;
            y += p * p.Y;
            z += p * p.Z;
        }
        var guess = Vector3.Normalize(new(1, .3f, .2f));
        for (int i = 0; i < 24; i++)
        {
            var next = x * guess.X + y * guess.Y + z * guess.Z;
            if (next.LengthSquared() < 1e-20f) break;
            guess = Vector3.Normalize(next);
        }
        return guess;
    }
}
