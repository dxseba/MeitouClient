using Meitou.Game.Rendering.Frame;
using System.Numerics;
using Meitou.Brutality.Anatomy;
using Meitou.Brutality.Rendering;
using Meitou.Data.Characters;
using Meitou.Data.Ogre;

namespace Meitou.Brutality;

/// <summary>Fits the bundled skull and brain to the morphed head before the fracture planes are cut.</summary>
internal static partial class StockHeadAnatomy
{
    static readonly object cacheLock = new();
    static AssetCache? cached;

    sealed record Source(IReadOnlyList<AnatomyBatch> Batches, Vector3 Centre, Vector3 Size, int VertexCount);

    sealed class AssetCache(string folder)
    {
        public string Folder { get; } = folder;
        public readonly Lazy<Source?> Skull = new(() => Read(folder, skull: true));
        public readonly Lazy<Source?> Brain = new(() => Read(folder, skull: false));
        public readonly Lazy<Source?> Face = new(() => ReadFace(folder));
        public readonly Lazy<IReadOnlyList<AnatomyBatch>?> Mouth = new(() => ReadMouth(folder));
    }

    static AssetCache CacheFor(string modFolder)
    {
        string folder = Path.GetFullPath(modFolder);
        lock (cacheLock)
        {
            if (cached is null || !string.Equals(cached.Folder, folder, StringComparison.Ordinal)) cached = new(folder);
            return cached;
        }
    }

    /// <summary>
    /// What a lost jaw lays bare, fitted to the morphed head as the skull is: the face's bones and muscles (Ecorche) without the jaw bone and
    /// what hangs on it, and the mouth (Z-Anatomy): the palate, the upper gums, the throat's walls and the tongue, hanging loose.
    /// </summary>
    internal static (OgreMesh? Face, OgreMesh? Mouth) LoadJaw(string modFolder, SkeletonRig rig, OgreMesh body,
        CharacterAppearance look, string skeleton, Vector3 headMin, Vector3 headMax, CancellationToken cancellation, float tongueShift = 0)
    {
        if (rig.Handle("Bip01 Head") is not { } headBone || (uint)headBone >= Math.Min(rig.BoneCount, 256)) return default;
        var size = headMax - headMin;
        if (!Finite(headMin) || !Finite(headMax) || !UsableSize(size)) return default;
        var cache = CacheFor(modFolder);
        var palette = StockTissuePalette.For(look);
        if (palette.Hiver) return default;
        var centre = headMin + size * .5f;
        var margin = Vector3.Min(new Vector3(.12f), size * .06f);
        var envelope = StockCranialEnvelope.Build(body, rig, look, headMin, headMax);
        var face = Fit(cache.Face.Value, skeleton, centre, size - margin * 2, headBone, headBone, palette.Bone, envelope, .004f, cancellation,
            batch => batch.Bone == "Bip01 Jaw" ? null : batch.Layer switch { 0 => palette.Bone, 1 => palette.Muscle, 2 => palette.Fat, 3 => palette.Fat, _ => palette.Flesh });
        cancellation.ThrowIfCancellationRequested();
        return (face, Mouth(cache.Mouth.Value, skeleton, headMin, size, headBone, palette, tongueShift));
    }

    static Source? ReadFace(string folder)
    {
        try
        {
            if (new AnatomyAssets(folder).Ecorche is not { } path) return null;
            using var stream = File.OpenRead(path);
            var batches = AnatomyFile.Read(stream).Where(b => b.Layer <= 1 && b.Bone is "Bip01 Head" or "Bip01 Jaw").ToArray();
            // Sized by the bones alone, so the muscles sit on the skull exactly as the skull is fitted.
            var bones = batches.Where(b => b.Layer == 0).SelectMany(b => b.Vertices).Select(v => v.Position).ToArray();
            if (bones.Length < 3) return null;
            var min = bones.Aggregate(new Vector3(float.MaxValue), Vector3.Min);
            var max = bones.Aggregate(new Vector3(float.MinValue), Vector3.Max);
            var size = max - min;
            return UsableSize(size) ? new(batches, min + size * .5f, size, batches.Sum(b => b.Vertices.Length)) : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    static IReadOnlyList<AnatomyBatch>? ReadMouth(string folder)
    {
        try
        {
            if (new AnatomyAssets(folder).Mouth is not { } path) return null;
            using var stream = File.OpenRead(path);
            return AnatomyFile.Read(stream);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The mouth placed box to box in the head's lower part, as the earlier renderer placed it: the lower gums and the throat below the
    /// palate left with the jaw, the tongue swung down from its root to hang out of the open mouth.</summary>
    static OgreMesh? Mouth(IReadOnlyList<AnatomyBatch>? mouth, string skeleton, Vector3 headMin, Vector3 head, int bone, StockTissuePalette palette, float shift = 0)
    {
        if (mouth is null || mouth.Count == 0) return null;
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        foreach (var part in mouth) foreach (var v in part.Vertices) { min = Vector3.Min(min, v.Position); max = Vector3.Max(max, v.Position); }
        var span = max - min;
        if (!UsableSize(span)) return null;
        float scale = MathF.Min(head.X * .62f / span.X, head.Y * .5f / span.Y);
        var middle = headMin + head * .5f;
        var place = new Vector3(middle.X + shift, headMin.Y + head.Y * .27f, middle.Z + head.Z * (shift == 0 ? .08f : .05f));
        float gumMiddle = mouth.Where(b => b.Bone == "Gingiva").SelectMany(b => b.Vertices).Select(v => v.Position.Y).DefaultIfEmpty(0).Average();
        var tongue = mouth.Where(b => b.Bone == "Tongue").SelectMany(b => b.Vertices).Select(v => v.Position).ToArray();
        // The tongue's root: its back, at the top.
        var root = tongue.Length == 0 ? Vector3.Zero : new Vector3(tongue.Average(p => p.X), tongue.Max(p => p.Y), tongue.Min(p => p.Z));
        var swing = Matrix4x4.CreateRotationX(1.15f);
        var vertices = new List<Vertex>();
        foreach (var part in mouth)
        {
            var colour = part.Bone.Contains("constrictor", StringComparison.Ordinal) ? palette.Flesh
                : part.Bone == "Gingiva" ? palette.Tint(new(.62f, .26f, .27f, 1), .5f)
                : part.Bone == "Tongue" ? palette.Tint(new(.56f, .20f, .22f, 1), .55f) : palette.Tint(new(.52f, .18f, .19f, 1), .55f);
            for (int t = 0; t + 2 < part.Vertices.Length; t += 3)
            {
                float y = part.Vertices[t].Position.Y;
                if (part.Bone == "Gingiva" && y < gumMiddle) continue;
                if (part.Bone != "Tongue") continue;
                for (int k = 0; k < 3; k++)
                {
                    var v = part.Vertices[t + k];
                    var p = v.Position; var n = v.Normal;
                    if (part.Bone == "Tongue") { p = root + Vector3.Transform((p - root) * new Vector3(.7f, .75f, .8f), swing); n = Vector3.TransformNormal(n, swing); }
                    // The tongue hangs out over the torn edge.
                    var hang = part.Bone == "Tongue" ? new Vector3(0, head.Y * .01f, head.Z * .19f) : Vector3.Zero;
                    vertices.Add(new Vertex { Position = (p - (min + max) * .5f) * scale + place + hang, Normal = n, Uv = v.Uv, Colour = colour,
                        Bones = (uint)bone, Weights = Vector4.UnitX });
                }
            }
        }
        return vertices.Count == 0 ? null : MeshCut.FromTriangles(vertices, skeleton);
    }

    internal static (OgreMesh? Skull, OgreMesh? Brain) Load(string modFolder, SkeletonRig rig, OgreMesh body,
        CharacterAppearance look, string skeleton, Vector3 headMin, Vector3 headMax, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (rig.Handle("Bip01 Head") is not { } headBone || (uint)headBone >= Math.Min(rig.BoneCount, 256))
            return default;

        var size = headMax - headMin;
        if (!Finite(headMin) || !Finite(headMax) || !UsableSize(size)) return default;

        string folder = Path.GetFullPath(modFolder);
        AssetCache cache;
        lock (cacheLock)
        {
            if (cached is null || !string.Equals(cached.Folder, folder, StringComparison.Ordinal))
                cached = new(folder);
            cache = cached;
        }

        int jawBone = rig.Handle("Bip01 Jaw") ?? headBone;
        if ((uint)jawBone >= Math.Min(rig.BoneCount, 256)) jawBone = headBone;
        var centre = headMin + size * .5f;
        var margin = Vector3.Min(new Vector3(.12f), size * .06f);
        var palette = StockTissuePalette.For(look);
        var envelope = StockCranialEnvelope.Build(body, rig, look, headMin, headMax);
        var skull = palette.Hiver ? HiverCranium(envelope, headMin, size, skeleton, headBone, palette)
            : Fit(cache.Skull.Value, skeleton, centre, size - margin * 2, headBone, jawBone,
                palette.Bone, envelope, .015f, cancellation);
        cancellation.ThrowIfCancellationRequested();
        var brainCentre = centre with { Y = headMin.Y + size.Y * .68f };
        var brain = Fit(cache.Brain.Value, skeleton, brainCentre, size * new Vector3(.72f, .48f, .72f), headBone, headBone,
            palette.Brain, envelope, .085f, cancellation);
        return (skull, brain);
    }

    static Source? Read(string folder, bool skull)
    {
        try
        {
            var assets = new AnatomyAssets(folder);
            string? path = skull ? assets.Ecorche : assets.Brain;
            if (path is null) return null;
            using var stream = File.OpenRead(path);
            var batches = skull ? AnatomyFile.ReadSkull(stream)
                : AnatomyFile.Read(stream).Where(batch => batch.Layer == 6).ToArray();
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            int count = 0;
            foreach (var batch in batches)
            {
                count += batch.Vertices.Length;
                foreach (var vertex in batch.Vertices)
                {
                    min = Vector3.Min(min, vertex.Position);
                    max = Vector3.Max(max, vertex.Position);
                }
            }
            var size = max - min;
            return count >= 3 && UsableSize(size) ? new(batches, min + size * .5f, size, count) : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    static OgreMesh? Fit(Source? source, string skeleton, Vector3 centre, Vector3 size,
        int headBone, int jawBone, Vector4 colour, StockCranialEnvelope envelope, float clearance, CancellationToken cancellation,
        Func<AnatomyBatch, Vector4?>? paint = null)
    {
        if (source is null) return null;
        var scale = size / source.Size;
        if (!UsableSize(scale)) return null;
        var vertices = new List<Vertex>(source.VertexCount);
        var fitted = new Dictionary<Vector3, Vector3>();
        foreach (var batch in source.Batches)
        {
            var batchColour = paint is null ? colour : paint(batch);
            if (batchColour is not { } painted) continue;
            uint bone = (uint)(batch.Bone == "Bip01 Jaw" ? jawBone : headBone);
            for (int i = 0; i < batch.Vertices.Length; i++)
            {
                if ((i & 2047) == 0) cancellation.ThrowIfCancellationRequested();
                var vertex = batch.Vertices[i];
                if (!fitted.TryGetValue(vertex.Position, out var position))
                {
                    position = envelope.Contain(centre + (vertex.Position - source.Centre) * scale, clearance);
                    fitted.Add(vertex.Position, position);
                }
                var normal = vertex.Normal / scale;
                float length = normal.LengthSquared();
                vertices.Add(new Vertex
                {
                    Position = position,
                    Normal = float.IsFinite(length) && length > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY,
                    Uv = vertex.Uv,
                    Colour = painted,
                    Bones = bone,
                    Weights = Vector4.UnitX,
                });
            }
        }
        cancellation.ThrowIfCancellationRequested();
        var mesh = MeshCut.FromTriangles(Simplify(vertices, size, clearance > .05f ? 6500 : 8000), skeleton);
        OgreMeshWeld.Apply(mesh);
        return mesh;
    }

    static bool UsableSize(Vector3 size) => Finite(size) && size.X > 1e-5f && size.Y > 1e-5f && size.Z > 1e-5f;

    static bool Finite(Vector3 vector) => float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);
}
