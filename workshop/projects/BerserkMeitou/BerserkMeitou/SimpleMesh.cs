using System.Numerics;
using Meitou.Data.Ogre;

namespace Meitou.BerserkMeitou;

/// <summary>One skinned vertex in the layout the BERSERK meshes use: position, normal, tangent, binormal, uv (all float).</summary>
sealed record Vertex(Vector3 Position, Vector3 Normal, Vector3 Tangent, Vector3 Binormal, Vector2 Uv, (ushort Bone, float Weight)[] Bones);

sealed record SimpleSubMesh(string Material, List<Vertex> Vertices, List<int> Indices);

/// <summary>A flat, editable copy of a simple skinned Ogre mesh (own geometry per submesh, triangle lists, no LOD or poses).</summary>
sealed class SimpleMesh
{
    public string SkeletonName { get; set; } = "";
    public List<SimpleSubMesh> SubMeshes { get; } = [];

    public static SimpleMesh From(OgreMesh mesh)
    {
        var result = new SimpleMesh { SkeletonName = mesh.SkeletonName ?? "" };
        foreach (var sub in mesh.SubMeshes)
            result.SubMeshes.Add(Convert(sub, sub.VertexData ?? mesh.SharedVertexData!));
        return result;
    }

    static SimpleSubMesh Convert(OgreSubMesh sub, OgreVertexData data)
    {
        var pos = Read(data, OgreVertexSemantic.Position);
        var nrm = Read(data, OgreVertexSemantic.Normal);
        var tan = Read(data, OgreVertexSemantic.Tangent);
        var bin = Read(data, OgreVertexSemantic.Binormal);
        var uv = Read(data, OgreVertexSemantic.TextureCoordinates);
        int tanStride = data.Find(OgreVertexSemantic.Tangent) is { } t ? t.Type.Size() / 4 : 3;

        var bones = sub.BoneAssignments.GroupBy(a => a.VertexIndex)
            .ToDictionary(g => g.Key, g => g.Select(a => (a.BoneIndex, a.Weight)).ToArray());

        var vertices = new List<Vertex>((int)data.VertexCount);
        for (int i = 0; i < data.VertexCount; i++)
        {
            vertices.Add(new Vertex(V3(pos, i, 3), V3(nrm, i, 3), V3(tan, i, tanStride), V3(bin, i, 3),
                uv.Length == 0 ? Vector2.Zero : new Vector2(uv[i * 2], uv[i * 2 + 1]),
                bones.GetValueOrDefault((uint)i, [])));
        }
        return new SimpleSubMesh(sub.MaterialName, vertices, sub.Indices.Indices.Select(x => (int)x).ToList());
    }

    static float[] Read(OgreVertexData data, OgreVertexSemantic semantic) =>
        data.Find(semantic) is { } element ? data.ReadFloats(element) : [];

    static Vector3 V3(float[] values, int i, int stride) =>
        values.Length == 0 ? Vector3.Zero : new Vector3(values[i * stride], values[i * stride + 1], values[i * stride + 2]);
}
