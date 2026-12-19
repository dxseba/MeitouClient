using Meitou.Data.Textures;

namespace Meitou.BerserkMeitou;

/// <summary>
/// Fernese's eyelashes are cards of her hair mesh mapped to the top-right tile of FerneseHAIRDIFF.dds: black lashes on white, cut out by the
/// alpha. Filtering at the cut blends in the white, so the tips showed white. The copy makes the whole tile black; the alpha is unchanged.
/// </summary>
public static class LashTexture
{
    public const string Source = "FerneseHAIRDIFF.dds", Copy = "FerneseHAIRLashes.dds";

    /// <summary>The lash tile as fractions of the texture: u from 0.75, v up to 0.5.</summary>
    const float TileU = 0.75f, TileV = 0.5f;

    public static void Write(string berserk, string output)
    {
        var image = DdsDecoder.Decode(DdsReader.Read(File.ReadAllBytes(Path.Combine(berserk, Source))));
        int x0 = (int)(image.Width * TileU), y1 = (int)(image.Height * TileV);
        for (int y = 0; y < y1; y++)
        {
            for (int x = x0; x < image.Width; x++)
            {
                int i = (y * image.Width + x) * 4;
                image.Pixels[i] = image.Pixels[i + 1] = image.Pixels[i + 2] = 0;
            }
        }
        DdsWriter.WriteBgra(Path.Combine(output, Copy), image.Width, image.Height, image.Pixels);
    }
}
