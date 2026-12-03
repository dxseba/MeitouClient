using System.Numerics;
using Meitou.Game.Ui;

namespace Meitou.CharacterInspector;

/// <summary>
/// The window's right panel, laid out as the original's (<c>StatsOverviewUI.cpp</c>; the environment rows from the fork's decompile): positions
/// are fractions of the panel, a line 0.072 of its height. The overview: mitigation, cut/blunt/pierce, the fork's Environment rows, "Click a
/// body part" and the parts in two columns with their mitigation. A part: mitigation, cut/blunt/pierce, "Armour on this part" and each piece
/// with its cover, cut, blunt and pierce. Texts go through the original's catalogue (<paramref name="tr"/>).
/// </summary>
sealed class InspectorContent(Func<string, string> tr, string textStyle)
{
    /// <summary>
    /// A line's height, and the bottom past which no more rows are added, as fractions of the panel's height.
    /// </summary>
    const float LineHeight = 0.072f, Bottom = 0.95f;

    /// <summary>
    /// The smallest text scale a label is shrunk to so that it fits its box, and the room kept free in it in pixels (the style's padding and a
    /// margin).
    /// </summary>
    const float MinScale = 0.7f, Padding = 10;

    /// <summary>
    /// The environment rows' labels, in <see cref="CharacterView.Environment"/> order (the fork's catalogue ids).
    /// </summary>
    static readonly string[] EnvironmentLabels = ["Dust", "Acid", "Burn", "Gas", "Rain"];

    /// <summary>
    /// The panel's size in pixels for the build under way.
    /// </summary>
    float _width, _height;

    /// <summary>
    /// The nodes of the build under way.
    /// </summary>
    List<UiNode> _nodes = [];

    /// <summary>
    /// A text's width in pixels at a text scale, for the build under way.
    /// </summary>
    Func<string, float, float> _measure = (_, _) => 0;

    /// <summary>
    /// The overview of <paramref name="view"/> in a panel of <paramref name="width"/> by <paramref name="height"/>.
    /// </summary>
    public List<UiNode> Overview(CharacterView view, float width, float height, Func<string, float, float> measure)
    {
        Begin(width, height, measure);
        float y = 0.02f;
        y = Banner("ci-ov-mitigation", view.Totals, y, 0.012f);
        y = ResistLine("ci-ov-resists", view.Totals, y, 0.02f);
        y = Environment(view.Environment, y);
        Add("ci-ov-hint", tr("Click a body part"), 0, y, 1, Display.Header);
        y += LineHeight + 0.024f;

        if (view.Parts.Count == 0)
        {
            Add("ci-ov-empty", tr("No body parts."), 0, y, 1, Display.Header);
            return _nodes;
        }

        PartGrid(view.Parts, y);
        return _nodes;
    }

    /// <summary>
    /// The view of one part in a panel of <paramref name="width"/> by <paramref name="height"/>.
    /// </summary>
    public List<UiNode> Part(PartView part, float width, float height, Func<string, float, float> measure)
    {
        Begin(width, height, measure);
        float y = 0.02f;
        y = Banner("ci-pt-mitigation", part.Weighted, y, 0.014f);
        y = ResistLine("ci-pt-resists", part.Weighted, y, 0.024f);
        Add("ci-pt-head", tr("Armour on this part"), 0, y, 1, Display.Header);
        y += LineHeight + 0.018f;

        if (part.Pieces.Count == 0)
        {
            Add("ci-pt-none", tr("None - unprotected"), 0, y, 1, Display.Muted);
            return _nodes;
        }

        for (int i = 0; i < part.Pieces.Count && y < Bottom; i++)
        {
            y = Piece(part.Pieces[i], i, y);
        }

        return _nodes;
    }

    /// <summary>
    /// Starts a build.
    /// </summary>
    void Begin(float width, float height, Func<string, float, float> measure)
    {
        _width = width;
        _height = height;
        _measure = measure;
        _nodes = [];
    }

    /// <summary>
    /// "Mitigation ~N%" in its band's colour; the y after it.
    /// </summary>
    float Banner(string id, Resists resists, float y, float gap)
    {
        float mitigation = Display.Mitigation(resists);
        Add(id, Display.Format(tr("Mitigation ~%.0f%%"), Display.Whole(mitigation)), 0, y, 1, Display.Colour(mitigation));
        return y + LineHeight + gap;
    }

    /// <summary>
    /// "Cut N%", "Blunt N%", "Pierce N%" in a <see cref="Row"/>, each in its band's colour; the y after them.
    /// </summary>
    float ResistLine(string id, Resists resists, float y, float gap)
    {
        Row(id, [
            Cell("Cut %s", Display.Percent(resists.Cut)),
            Cell("Blunt %s", Display.Percent(resists.Blunt)),
            Cell("Pierce %s", Display.Percent(resists.Pierce)),
        ], y);
        return y + LineHeight + gap;
    }

    /// <summary>
    /// The fork's "Environment" header and its five values ("Dust N%" ...), each capped to 100% and in its band's colour; the y after them.
    /// </summary>
    float Environment(IReadOnlyList<float> values, float y)
    {
        Add("ci-ov-env", tr("Environment"), 0, y, 1, Display.Header);
        y += LineHeight;

        var cells = new (string Text, Vector4 Colour)[EnvironmentLabels.Length];
        for (int i = 0; i < cells.Length; i++)
        {
            float percent = Display.Percent(values[i]);
            cells[i] = (tr(EnvironmentLabels[i]) + " " + Display.PercentText(percent), Display.Colour(percent));
        }

        Row("ci-ov-env", cells, y);
        return y + LineHeight + 0.02f;
    }

    /// <summary>
    /// The parts in two columns: name, then "~N%" in the mitigation's colour; rows stop at <see cref="Bottom"/>.
    /// </summary>
    void PartGrid(IReadOnlyList<PartView> parts, float top)
    {
        const float column = 0.5f, rowStep = LineHeight + 0.012f;
        for (int i = 0; i < parts.Count; i++)
        {
            float y = top + i / 2 * rowStep;
            if (y > Bottom)
            {
                break;
            }

            float x = i % 2 * column, width = column - 0.02f;
            float mitigation = Display.Mitigation(parts[i].Weighted);
            float percentWidth = width * 0.38f;
            Add($"ci-ov-part{i}", parts[i].Name, x, y, width - percentWidth - width * 0.04f, Display.Header);
            Add($"ci-ov-part{i}-pct", "~" + Display.PercentText(mitigation), x + width - percentWidth, y, percentWidth, Display.Colour(mitigation));
        }
    }

    /// <summary>
    /// One piece: its name, and under it "Cover N%", "C N%", "B N%", "P N%" in four columns; the y after it.
    /// </summary>
    float Piece(PieceView piece, int index, float y)
    {
        string id = $"ci-pt-piece{index}";
        Add(id, piece.Name, 0, y, 1, Display.Header);

        float stats = y + LineHeight + 0.006f;
        Row(id + "-stats", [
            Cell("Cover %s", Math.Clamp(piece.Coverage * 100, 0, 100)),
            Cell("C %s", Display.Percent(piece.Resists.Cut)),
            Cell("B %s", Display.Percent(piece.Resists.Blunt)),
            Cell("P %s", Display.Percent(piece.Resists.Pierce)),
        ], stats);
        return stats + LineHeight + 0.024f;
    }

    /// <summary>
    /// A catalogue text with a percentage put in, in the percentage's band colour.
    /// </summary>
    (string Text, Vector4 Colour) Cell(string format, float percent) =>
        (Display.Format(tr(format), Display.PercentText(percent)), Display.Colour(percent));

    /// <summary>
    /// Labels side by side across the panel, as the original's equal columns while each text fits its own. Otherwise, when they fit so, each is
    /// as wide as its text with equal gaps between them (a port choice, so small screens show whole texts); else equal columns, shrunk.
    /// </summary>
    void Row(string id, IReadOnlyList<(string Text, Vector4 Colour)> cells, float y)
    {
        float column = 1f / cells.Count;
        float[] widths = cells.Select(c => (_measure(c.Text, 1) + Padding) / _width).ToArray();
        bool even = widths.All(w => w <= column) || widths.Sum() > 1;
        float gap = even ? 0 : (1 - widths.Sum()) / Math.Max(1, cells.Count - 1), x = 0;

        for (int i = 0; i < cells.Count; i++)
        {
            float width = even ? column : widths[i];
            Add($"{id}{i}", cells[i].Text, x, y, width, cells[i].Colour);
            x += width + gap;
        }
    }

    /// <summary>
    /// A one-line label at fractions of the panel, its text shrunk (to <see cref="MinScale"/> at most) when it is wider than its box.
    /// </summary>
    void Add(string id, string text, float x, float y, float width, Vector4 colour) =>
        _nodes.Add(new UiNode(id, UiNodeKind.Label)
        {
            Placement = new(width * _width, LineHeight * _height, Left: x * _width, Top: y * _height),
            Text = text, Style = textStyle, TextColour = colour, TextScale = FitScale(text, width * _width - Padding),
        });

    /// <summary>
    /// The scale that fits <paramref name="text"/> into <paramref name="room"/> pixels, or null (the style's) when it fits already.
    /// </summary>
    float? FitScale(string text, float room)
    {
        float needed = _measure(text, 1);
        if (needed <= room || needed <= 0 || room <= 0)
        {
            return null;
        }

        float scale = Math.Max(MinScale, room / needed);
        while (scale > MinScale && _measure(text, scale) > room)
        {
            scale = Math.Max(MinScale, scale - 0.05f);
        }

        return scale;
    }
}
