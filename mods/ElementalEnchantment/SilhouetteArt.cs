namespace Meitou.ElementalEnchantment;

/// <summary>
/// The figure (README "Window"): the original's <c>ee_silhouette.bgra</c> figure on a clear ground, a dot at the head in the main element's
/// colour and one at the chest in the secondary's, each led by a line to an end dot on the right, and the ward's lamp at the belt with its own
/// line. Without the picture, a plain grey figure. Marks are placed in the original's logical units, each a 2 by 2 pixel block.
/// </summary>
static class SilhouetteArt
{
    static readonly Rgb Border = new(120, 108, 100), Grey = new(130, 130, 130), Stand = new(122, 117, 112);

    /// <summary>The element colours, by <see cref="Element"/>.</summary>
    public static readonly Rgb[] Colours =
        [new(130, 130, 130), new(198, 95, 55), new(104, 148, 191), new(105, 160, 113), new(78, 151, 172), new(151, 188, 191)];

    static readonly (int X, int Y) End = (185, 139);

    /// <summary>The figure for a main element, a secondary (None below level 50) and a ward (None without one).</summary>
    public static ArtCanvas Draw(Element main, Element second, Element ward, byte[]? figure)
    {
        var canvas = new ArtCanvas();
        if (figure is not null) Figure(canvas, figure);
        else StandIn(canvas);

        Leaders(canvas, main, second, ward);
        Disc(canvas, (94, 34), 8, Border);
        Disc(canvas, (94, 34), 6, Colours[(int)main]);
        Disc(canvas, (94, 78), 8, Border);
        Disc(canvas, (94, 78), 6, Colours[(int)second]);
        if (ward != Element.None) Lamp(canvas, ward);

        Disc(canvas, End, 9, Border);
        Disc(canvas, End, 6, EndColour(main, second, ward));
        return canvas;
    }

    /// <summary>The picture's opaque part (x 222 to 1073, y 11 to 1295) at 150 by 228 from (5, 7), nearest pixel, opaque pixels only.</summary>
    static void Figure(ArtCanvas canvas, byte[] figure)
    {
        for (int r = 0; r < 228; r++)
        {
            for (int c = 0; c < 150; c++)
            {
                int at = figure.Length == 150 * 228 * 4 ? (r * 150 + c) * 4 : ((11 + r * 1285 / 228) * OriginalArt.SilhouetteWidth + 222 + c * 852 / 150) * 4;
                if (figure[at + 3] != 0) canvas.Copy(5 + c, 7 + r, figure, at);
            }
        }
    }

    /// <summary>The stand-in figure: head, body, arms and legs in grey at alpha 230.</summary>
    static void StandIn(ArtCanvas canvas)
    {
        Disc(canvas, (91, 42), 16, Stand, 230);
        Box(canvas, 76, 61, 106, 121, Stand, 230);
        Line(canvas, (77, 68), (63, 131), Stand, 230);
        Line(canvas, (105, 68), (119, 131), Stand, 230);
        Box(canvas, 77, 121, 89, 195, Stand, 230);
        Box(canvas, 94, 121, 106, 195, Stand, 230);
    }

    static void Leaders(ArtCanvas canvas, Element main, Element second, Element ward)
    {
        if (main != Element.None) Path(canvas, Colours[(int)main], (94, 34), (145, 34), End);
        if (second != Element.None) Path(canvas, Colours[(int)second], (94, 78), (145, 78), End);
        if (ward != Element.None) Path(canvas, Colours[(int)ward], (61, 116), (61, 207), (148, 207), End);
    }

    /// <summary>The ward's lamp: a framed box in its colour with two bars.</summary>
    static void Lamp(ArtCanvas canvas, Element ward)
    {
        Box(canvas, 49, 100, 72, 132, Border);
        Box(canvas, 53, 105, 68, 127, Colours[(int)ward]);
        Line(canvas, (57, 105), (57, 127), Border);
        Line(canvas, (64, 105), (64, 127), Border);
    }

    /// <summary>The end dot: the average of the set slots' colours with two or more set, else grey.</summary>
    static Rgb EndColour(Element main, Element second, Element ward)
    {
        Element[] set = [.. new[] { main, second, ward }.Where(e => e != Element.None)];
        if (set.Length < 2) return Grey;

        int r = 0, g = 0, b = 0;
        foreach (var e in set)
        {
            (r, g, b) = (r + Colours[(int)e].R, g + Colours[(int)e].G, b + Colours[(int)e].B);
        }

        return new((byte)(r / set.Length), (byte)(g / set.Length), (byte)(b / set.Length));
    }

    static void Path(ArtCanvas canvas, Rgb colour, params (int X, int Y)[] points)
    {
        for (int i = 1; i < points.Length; i++) Line(canvas, points[i - 1], points[i], colour);
    }

    /// <summary>A logical line, a radius-1 disc at each of its points.</summary>
    static void Line(ArtCanvas canvas, (int X, int Y) a, (int X, int Y) b, Rgb colour, byte alpha = 255)
    {
        foreach (var p in ArtCanvas.Bresenham(a.X, a.Y, b.X, b.Y)) Disc(canvas, p, 1, colour, alpha);
    }

    static void Disc(ArtCanvas canvas, (int X, int Y) at, int radius, Rgb colour, byte alpha = 255)
    {
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (dx * dx + dy * dy <= radius * radius) Point(canvas, at.X + dx, at.Y + dy, colour, alpha);
            }
        }
    }

    static void Box(ArtCanvas canvas, int x0, int y0, int x1, int y1, Rgb colour, byte alpha = 255)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++) Point(canvas, x, y, colour, alpha);
        }
    }

    /// <summary>A logical point: the 2 by 2 block at ((X - 49) 1.6 + 5, (13 Y - 338) / 10 + 3), each truncated.</summary>
    static void Point(ArtCanvas canvas, int x, int y, Rgb colour, byte alpha)
    {
        int px = (x - 49) * 16 / 10 + 5, py = (y * 13 - 338) / 10 + 3;
        canvas.Set(px, py, colour, alpha);
        canvas.Set(px + 1, py, colour, alpha);
        canvas.Set(px, py + 1, colour, alpha);
        canvas.Set(px + 1, py + 1, colour, alpha);
    }
}
