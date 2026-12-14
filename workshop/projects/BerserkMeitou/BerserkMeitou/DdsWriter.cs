namespace Meitou.BerserkMeitou;

/// <summary>Uncompressed 32-bit DDS (A8R8G8B8, BGRA in memory) with a box-filtered mip chain, from the public DDS_HEADER layout.</summary>
public static class DdsWriter
{
    const int DDSD_CAPS = 0x1, DDSD_HEIGHT = 0x2, DDSD_WIDTH = 0x4, DDSD_PITCH = 0x8, DDSD_PIXELFORMAT = 0x1000, DDSD_MIPMAPCOUNT = 0x20000;
    const int DDPF_ALPHAPIXELS = 0x1, DDPF_RGB = 0x40;
    const int DDSCAPS_COMPLEX = 0x8, DDSCAPS_TEXTURE = 0x1000, DDSCAPS_MIPMAP = 0x400000;

    public static void WriteBgra(string path, int width, int height, byte[] rgba)
    {
        var levels = Mips(width, height, rgba);
        using var w = new BinaryWriter(File.Create(path));
        Header(w, width, height, levels.Count);
        foreach (var (_, _, level) in levels) WriteBgraLevel(w, level);
    }

    static void Header(BinaryWriter w, int width, int height, int mips)
    {
        w.Write(0x20534444);   // "DDS "
        w.Write(124);
        w.Write(DDSD_CAPS | DDSD_HEIGHT | DDSD_WIDTH | DDSD_PITCH | DDSD_PIXELFORMAT | DDSD_MIPMAPCOUNT);
        w.Write(height);
        w.Write(width);
        w.Write(width * 4);
        w.Write(0);
        w.Write(mips);
        for (int i = 0; i < 11; i++) w.Write(0);

        w.Write(32);
        w.Write(DDPF_RGB | DDPF_ALPHAPIXELS);
        w.Write(0);
        w.Write(32);
        w.Write(0x00FF0000);
        w.Write(0x0000FF00);
        w.Write(0x000000FF);
        unchecked { w.Write((int)0xFF000000); }

        w.Write(DDSCAPS_COMPLEX | DDSCAPS_TEXTURE | DDSCAPS_MIPMAP);
        for (int i = 0; i < 4; i++) w.Write(0);
    }

    static void WriteBgraLevel(BinaryWriter w, byte[] rgba)
    {
        var bgra = new byte[rgba.Length];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            bgra[i] = rgba[i + 2];
            bgra[i + 1] = rgba[i + 1];
            bgra[i + 2] = rgba[i];
            bgra[i + 3] = rgba[i + 3];
        }
        w.Write(bgra);
    }

    static List<(int W, int H, byte[] Rgba)> Mips(int width, int height, byte[] rgba)
    {
        var levels = new List<(int, int, byte[])> { (width, height, rgba) };
        while (width > 1 || height > 1)
        {
            int nw = Math.Max(1, width / 2), nh = Math.Max(1, height / 2);
            rgba = Half(rgba, width, height, nw, nh);
            (width, height) = (nw, nh);
            levels.Add((width, height, rgba));
        }
        return levels;
    }

    static byte[] Half(byte[] src, int width, int height, int nw, int nh)
    {
        var dst = new byte[nw * nh * 4];
        for (int y = 0; y < nh; y++)
        {
            for (int x = 0; x < nw; x++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int sum = 0;
                    for (int dy = 0; dy < 2; dy++)
                    {
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int sx = Math.Min(x * 2 + dx, width - 1), sy = Math.Min(y * 2 + dy, height - 1);
                            sum += src[(sy * width + sx) * 4 + c];
                        }
                    }
                    dst[(y * nw + x) * 4 + c] = (byte)((sum + 2) / 4);
                }
            }
        }
        return dst;
    }
}
