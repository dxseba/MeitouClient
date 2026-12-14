using System.Numerics;
using System.Text;

namespace Meitou.BerserkMeitou;

/// <summary>
/// Writes a <see cref="SimpleMesh"/> as an Ogre "[MeshSerializer_v1.100]" binary mesh (docs/formats/ogre-mesh.md): one geometry per
/// submesh with float3 position/normal/tangent/binormal and float2 uv in one buffer, 16-bit indices, per-submesh bone assignments,
/// the skeleton link and bounds. No LOD, edge lists or poses, which these meshes don't have.
/// </summary>
static class SimpleMeshWriter
{
    const ushort Header = 0x1000, Mesh = 0x3000, SubMesh = 0x4000, SubMeshOperation = 0x4010, SubMeshBoneAssignment = 0x4100;
    const ushort Geometry = 0x5000, VertexDeclaration = 0x5100, VertexElement = 0x5110, VertexBuffer = 0x5200, VertexBufferData = 0x5210;
    const ushort SkeletonLink = 0x6000, Bounds = 0x9000;

    // Ogre VertexElementType / VertexElementSemantic values.
    const ushort Float2 = 1, Float3 = 2;
    const ushort SemPosition = 1, SemNormal = 4, SemUv = 7, SemBinormal = 8, SemTangent = 9;
    const int VertexSize = 56;

    public static void WriteFile(SimpleMesh mesh, string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write(Header);
        WriteString(w, "[MeshSerializer_v1.100]");
        Chunk(w, Mesh, () => WriteMeshBody(w, mesh));
    }

    static void WriteMeshBody(BinaryWriter w, SimpleMesh mesh)
    {
        w.Write(true);   // skeletally animated
        foreach (var sub in mesh.SubMeshes)
            Chunk(w, SubMesh, () => WriteSubMesh(w, sub));

        Chunk(w, SkeletonLink, () => WriteString(w, mesh.SkeletonName));
        Chunk(w, Bounds, () => WriteBounds(w, mesh));
    }

    static void WriteSubMesh(BinaryWriter w, SimpleSubMesh sub)
    {
        if (sub.Vertices.Count > ushort.MaxValue) throw new InvalidOperationException($"{sub.Material}: too many vertices for 16-bit indices");

        WriteString(w, sub.Material);
        w.Write(false);   // own vertices
        w.Write((uint)sub.Indices.Count);
        w.Write(false);   // 16-bit indices
        foreach (int i in sub.Indices) w.Write((ushort)i);

        Chunk(w, Geometry, () => WriteGeometry(w, sub.Vertices));
        Chunk(w, SubMeshOperation, () => w.Write((ushort)4));   // triangle list

        for (int v = 0; v < sub.Vertices.Count; v++)
        {
            foreach (var (bone, weight) in sub.Vertices[v].Bones)
            {
                Chunk(w, SubMeshBoneAssignment, () =>
                {
                    w.Write((uint)v);
                    w.Write(bone);
                    w.Write(weight);
                });
            }
        }
    }

    static void WriteGeometry(BinaryWriter w, List<Vertex> vertices)
    {
        w.Write((uint)vertices.Count);
        Chunk(w, VertexDeclaration, () =>
        {
            Element(w, Float3, SemPosition, 0);
            Element(w, Float3, SemNormal, 12);
            Element(w, Float3, SemTangent, 24);
            Element(w, Float3, SemBinormal, 36);
            Element(w, Float2, SemUv, 48);
        });
        Chunk(w, VertexBuffer, () =>
        {
            w.Write((ushort)0);
            w.Write((ushort)VertexSize);
            Chunk(w, VertexBufferData, () =>
            {
                foreach (var v in vertices) WriteVertex(w, v);
            });
        });
    }

    static void WriteVertex(BinaryWriter w, Vertex v)
    {
        Write(w, v.Position);
        Write(w, v.Normal);
        Write(w, v.Tangent);
        Write(w, v.Binormal);
        w.Write(v.Uv.X);
        w.Write(v.Uv.Y);
    }

    static void Element(BinaryWriter w, ushort type, ushort semantic, ushort offset) => Chunk(w, VertexElement, () =>
    {
        w.Write((ushort)0);
        w.Write(type);
        w.Write(semantic);
        w.Write(offset);
        w.Write((ushort)0);
    });

    static void WriteBounds(BinaryWriter w, SimpleMesh mesh)
    {
        var all = mesh.SubMeshes.SelectMany(s => s.Vertices).Select(v => v.Position).ToList();
        var min = all.Aggregate(Vector3.Min);
        var max = all.Aggregate(Vector3.Max);
        Write(w, min);
        Write(w, max);
        w.Write(all.Max(p => p.Length()));
    }

    /// <summary>A chunk: id, then the length including the 6-byte header, patched in after the body is written.</summary>
    static void Chunk(BinaryWriter w, ushort id, Action body)
    {
        long start = w.BaseStream.Position;
        w.Write(id);
        w.Write(0u);
        body();

        long end = w.BaseStream.Position;
        w.BaseStream.Position = start + 2;
        w.Write(checked((uint)(end - start)));
        w.BaseStream.Position = end;
    }

    static void Write(BinaryWriter w, Vector3 v)
    {
        w.Write(v.X);
        w.Write(v.Y);
        w.Write(v.Z);
    }

    static void WriteString(BinaryWriter w, string s)
    {
        w.Write(Encoding.UTF8.GetBytes(s));
        w.Write((byte)'\n');
    }
}
