using System.Numerics;
using Meitou.Data.Gameplay;

namespace Meitou.BerserkMeitou;

/// <summary>Icon cameras for an upright item (no turn): the mesh moved by minus its centre, the zoom fitting it with a margin (ItemIconStyle's camera).</summary>
static class IconFraming
{
    const float Margin = 1.1f;

    public static (float H, float V, float Zoom) Centred(SimpleMesh mesh, int width, int height)
    {
        var points = mesh.SubMeshes.SelectMany(s => s.Vertices).Select(v => v.Position).ToList();
        var (min, max) = (points.Aggregate(Vector3.Min), points.Aggregate(Vector3.Max));
        var centre = (min + max) / 2;
        var half = (max - min) / 2;

        float tan = MathF.Tan(ItemIconStyle.FieldOfView / 2 * MathF.PI / 180);
        float aspect = (float)width / height;
        // The front of the mesh is nearer the camera than its centre: fit from there.
        float distance = MathF.Max(half.Y / tan, half.X / (tan * aspect)) * Margin + half.Z;
        return (-centre.X, -centre.Y, distance / ItemIconStyle.DistancePerZoom);
    }
}
