using Meitou.Data.Textures;

namespace Meitou.BerserkMeitou;

/// <summary>
/// BERSERK's armour diffuses with a painted gloss in their alpha. MeitouClient makes a worn plate (ARMOUR material type 3) metal as far as that
/// alpha says (none below 0.1, all from 0.5); BERSERK's alpha is at most 0.26 and mostly near 0, so its plate looked matte. The copy puts the
/// alpha on the bare metal only: unsaturated, not near-black texels, outside the cloth islands listed per texture. The game itself ignores it
/// (worn items have glossMult 0).
/// </summary>
public static class MetalGloss
{
    /// <summary>A diffuse to copy: its BERSERK file, the copy's name, and UV rectangles (u0, v0, u1, v1) of cloth to keep matte.</summary>
    public sealed record Source(string File, string Copy, (float U0, float V0, float U1, float V1)[] Cloth);

    public static readonly Source[] Sources =
    [
        new("GUTSArmourDIFF.dds", "GUTSArmourMetal.dds", [(0.46f, 0.61f, 0.93f, 0.99f)]),
        new("BerserkarmourDIFF.dds", "BerserkarmourMetal.dds", [(0f, 0.57f, 0.43f, 1f)]),
        new("BerserkhelmetDIFF.dds", "BerserkhelmetMetal.dds", []),
        new("FerneseBODDIFF.dds", "FerneseBODMetal.dds",
        [
            (0.38f, 0.62f, 0.63f, 0.74f), (0.70f, 0.67f, 0.87f, 0.79f), (0.50f, 0.36f, 0.75f, 0.455f), (0.79f, 0f, 1f, 0.44f),
        ]),
    ];

    public static void Write(string berserk, string output)
    {
        foreach (var source in Sources)
        {
            var image = DdsDecoder.Decode(DdsReader.Read(File.ReadAllBytes(Path.Combine(berserk, source.File))));
            Paint(image, source.Cloth);
            DdsWriter.WriteBgra(Path.Combine(output, source.Copy), image.Width, image.Height, image.Pixels);
        }
    }

    static void Paint(RgbaImage image, (float U0, float V0, float U1, float V1)[] cloth)
    {
        var px = image.Pixels;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                int i = (y * image.Width + x) * 4;
                float u = (x + 0.5f) / image.Width, v = (y + 0.5f) / image.Height;
                bool isCloth = cloth.Any(c => u >= c.U0 && u < c.U1 && v >= c.V0 && v < c.V1);
                float metal = isCloth ? 0 : Bare(px[i], px[i + 1], px[i + 2]);
                float gloss = metal * Math.Min(0.45f + 1.5f * px[i + 3] / 255f, 0.9f);
                px[i + 3] = (byte)MathF.Round(gloss * 255);
            }
        }
    }

    /// <summary>How much a texel looks like bare metal: not near black, and with no colour of its own (rust, leather, paint, skin are saturated).</summary>
    static float Bare(byte r, byte g, byte b)
    {
        float top = Math.Max(r, Math.Max(g, b)) / 255f;
        float bottom = Math.Min(r, Math.Min(g, b)) / 255f;
        float saturation = 1 - bottom / Math.Max(top, 1e-3f);
        return SmoothStep(0.03f, 0.1f, top) * (1 - SmoothStep(0.15f, 0.3f, saturation));
    }

    static float SmoothStep(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
