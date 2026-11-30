namespace Meitou.ElementalEnchantment;

/// <summary>An opaque colour of the panel's pictures.</summary>
readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>
/// A 256 by 256 RGBA picture: the size of the canvases the original draws its radar and silhouette into (README "Window"). Integer
/// coordinates; anything outside is dropped.
/// </summary>
sealed class ArtCanvas
{
    public const int Size = 256;

    /// <summary>The pixels, rows top to bottom, R, G, B, A.</summary>
    public byte[] Pixels { get; } = new byte[Size * Size * 4];

    /// <summary>Every pixel <paramref name="c"/> at <paramref name="alpha"/>.</summary>
    public void Clear(Rgb c, byte alpha)
    {
        for (int i = 0; i < Pixels.Length; i += 4)
        {
            Write(i, c, alpha);
        }
    }

    /// <summary>One pixel, replaced.</summary>
    public void Set(int x, int y, Rgb c, byte alpha = 255)
    {
        if (Index(x, y) is int i) Write(i, c, alpha);
    }

    /// <summary>One pixel of a picture's BGRA bytes at <paramref name="at"/>, copied as it is.</summary>
    public void Copy(int x, int y, byte[] bgra, int at)
    {
        if (Index(x, y) is not int i) return;

        Pixels[i] = bgra[at + 2];
        Pixels[i + 1] = bgra[at + 1];
        Pixels[i + 2] = bgra[at];
        Pixels[i + 3] = bgra[at + 3];
    }

    /// <summary>One pixel of a picture's BGRA bytes at <paramref name="at"/>, blended over by its alpha; the result is opaque.</summary>
    public void Blend(int x, int y, byte[] bgra, int at)
    {
        int a = bgra[at + 3];
        if (a == 0 || Index(x, y) is not int i) return;

        Pixels[i] = (byte)((Pixels[i] * (255 - a) + bgra[at + 2] * a) / 255);
        Pixels[i + 1] = (byte)((Pixels[i + 1] * (255 - a) + bgra[at + 1] * a) / 255);
        Pixels[i + 2] = (byte)((Pixels[i + 2] * (255 - a) + bgra[at] * a) / 255);
        Pixels[i + 3] = 255;
    }

    /// <summary>A one-pixel line, both ends included (Bresenham).</summary>
    public void Line(int x0, int y0, int x1, int y1, Rgb c)
    {
        foreach (var (x, y) in Bresenham(x0, y0, x1, y1)) Set(x, y, c);
    }

    /// <summary>
    /// A filled triangle: every pixel whose three edge functions are all at least 0 or all at most 0 (its edges included); none when the three
    /// points are on one line.
    /// </summary>
    public void Triangle((int X, int Y) a, (int X, int Y) b, (int X, int Y) c, Rgb colour)
    {
        if (Edge(a, b, c.X, c.Y) == 0) return;

        int left = Math.Max(0, Math.Min(a.X, Math.Min(b.X, c.X))), right = Math.Min(Size - 1, Math.Max(a.X, Math.Max(b.X, c.X)));
        int top = Math.Max(0, Math.Min(a.Y, Math.Min(b.Y, c.Y))), bottom = Math.Min(Size - 1, Math.Max(a.Y, Math.Max(b.Y, c.Y)));
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                long e0 = Edge(a, b, x, y), e1 = Edge(b, c, x, y), e2 = Edge(c, a, x, y);
                if (e0 >= 0 && e1 >= 0 && e2 >= 0 || e0 <= 0 && e1 <= 0 && e2 <= 0) Set(x, y, colour);
            }
        }
    }

    /// <summary>The points of a line from one end to the other, both included.</summary>
    public static IEnumerable<(int X, int Y)> Bresenham(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, error = dx + dy;
        while (true)
        {
            yield return (x0, y0);
            if (x0 == x1 && y0 == y1) yield break;

            int twice = 2 * error;
            if (twice >= dy)
            {
                error += dy;
                x0 += sx;
            }

            if (twice <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    static long Edge((int X, int Y) a, (int X, int Y) b, int x, int y) => (long)(b.X - a.X) * (y - a.Y) - (long)(b.Y - a.Y) * (x - a.X);

    static int? Index(int x, int y) => x is >= 0 and < Size && y is >= 0 and < Size ? (y * Size + x) * 4 : null;

    void Write(int i, Rgb c, byte alpha)
    {
        Pixels[i] = c.R;
        Pixels[i + 1] = c.G;
        Pixels[i + 2] = c.B;
        Pixels[i + 3] = alpha;
    }
}
