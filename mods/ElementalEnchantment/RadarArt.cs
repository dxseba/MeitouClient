namespace Meitou.ElementalEnchantment;

/// <summary>
/// The aptitude pentagon (README "Window"): five vertices clockwise from the top (Fire, Wind, Ice, Water, Lightning) at radius 97 around the
/// canvas centre, the aptitudes filled in green over a brown ground, four grid rings and the spokes, the aptitude outline, a dot per vertex
/// (blue on the main element's) and each element's icon from the original's <c>ee_elements.bgra</c>.
/// </summary>
static class RadarArt
{
    const int Centre = 128, Radius = 97, Icon = 80;

    /// <summary>The vertices' elements, clockwise from the top.</summary>
    public static readonly Element[] Order = [Element.Fire, Element.Wind, Element.Ice, Element.Water, Element.Lightning];

    /// <summary>Each vertex's direction, times 1000.</summary>
    static readonly (int X, int Y)[] Units = [(0, -1000), (951, -309), (588, 809), (-588, 809), (-951, -309)];

    /// <summary>Where each vertex's icon is centred.</summary>
    static readonly (int X, int Y)[] IconCentres = [(128, 40), (216, 96), (188, 211), (68, 211), (40, 96)];

    static readonly Rgb Ground = new(125, 112, 101), Fill = new(131, 155, 125), Grid = new(64, 84, 102), Outline = new(34, 55, 99);
    static readonly Rgb MainDot = new(31, 53, 154), Dot = new(34, 51, 73);

    /// <summary>
    /// The pentagon for <paramref name="aptitudes"/> (percent, 0 to 100, in <see cref="Order"/>) with <paramref name="main"/>'s dot marked;
    /// the icons when <paramref name="icons"/> is the original's picture.
    /// </summary>
    public static ArtCanvas Draw(int[] aptitudes, Element main, byte[]? icons)
    {
        var canvas = new ArtCanvas();
        canvas.Clear(Ground, 255);
        FillShape(canvas, aptitudes);
        Rings(canvas);
        for (int v = 0; v < Order.Length; v++)
        {
            Vertex(canvas, aptitudes, v, Order[v] == main);
        }

        if (icons is not null) Icons(canvas, icons);
        return canvas;
    }

    static void FillShape(ArtCanvas canvas, int[] aptitudes)
    {
        for (int v = 0; v < Order.Length; v++)
        {
            canvas.Triangle((Centre, Centre), Value(v, aptitudes[v]), Value((v + 1) % Order.Length, aptitudes[(v + 1) % Order.Length]), Fill);
        }
    }

    static void Rings(ArtCanvas canvas)
    {
        for (int k = 1; k <= 4; k++)
        {
            for (int v = 0; v < Order.Length; v++)
            {
                var (a, b) = (Ring(v, k), Ring((v + 1) % Order.Length, k));
                canvas.Line(a.X, a.Y, b.X, b.Y, Grid);
            }
        }
    }

    /// <summary>A vertex's spoke, its stretch of the aptitude outline and its dot.</summary>
    static void Vertex(ArtCanvas canvas, int[] aptitudes, int v, bool main)
    {
        var full = Full(v);
        canvas.Line(Centre, Centre, full.X, full.Y, Grid);

        var (here, next) = (Value(v, aptitudes[v]), Value((v + 1) % Order.Length, aptitudes[(v + 1) % Order.Length]));
        canvas.Line(here.X, here.Y, next.X, next.Y, Outline);
        DotAt(canvas, here, main ? MainDot : Dot);
    }

    /// <summary>21 pixels: three rows five wide, with a row three wide above and below.</summary>
    static void DotAt(ArtCanvas canvas, (int X, int Y) at, Rgb colour)
    {
        for (int dy = -2; dy <= 2; dy++)
        {
            int reach = Math.Abs(dy) == 2 ? 1 : 2;
            for (int dx = -reach; dx <= reach; dx++) canvas.Set(at.X + dx, at.Y + dy, colour);
        }
    }

    /// <summary>Each vertex's 80 by 80 icon: its element's 434 by 724 cell, squashed square (nearest pixel), blended by its alpha.</summary>
    static void Icons(ArtCanvas canvas, byte[] icons)
    {
        for (int v = 0; v < Order.Length; v++)
        {
            int cell = (int)Order[v] - 1;
            var (cx, cy) = IconCentres[v];
            for (int r = 0; r < Icon; r++)
            {
                for (int c = 0; c < Icon; c++)
                {
                    int sx = c * OriginalArt.CellWidth / Icon + cell * OriginalArt.CellWidth, sy = r * OriginalArt.ElementsHeight / Icon;
                    // New artwork stacks five 80px icons vertically.
                    int pixel = icons.Length == 80 * 400 * 4
                        ? (cell * 80 + r * 80 / Icon) * 80 + c * 80 / Icon
                        : sy * OriginalArt.ElementsWidth + sx;
                    canvas.Blend(cx - Icon / 2 + c, cy - Icon / 2 + r, icons, pixel * 4);
                }
            }
        }
    }

    static (int X, int Y) Full(int v) => (Centre + Radius * Units[v].X / 1000, Centre + Radius * Units[v].Y / 1000);

    static (int X, int Y) Value(int v, int aptitude) =>
        (Centre + aptitude * Radius * Units[v].X / 100000, Centre + aptitude * Radius * Units[v].Y / 100000);

    static (int X, int Y) Ring(int v, int k)
    {
        var full = Full(v);
        return (Centre + (full.X - Centre) * k / 4, Centre + (full.Y - Centre) * k / 4);
    }
}
