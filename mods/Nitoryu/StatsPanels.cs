using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace Meitou.Nitoryu;

/// <summary>
/// The original's description panels of the Dual Wielding line (<see cref="StatsLines"/>), drawn as screen controls over the stats window's
/// description panels while the line is selected: the left one's rows (label, value at the right; the title large; rows shrunk to fit as the
/// engine's), the right one's wrapped paragraphs under the engine's next-level bar (the text scaled down until it fits); and, with
/// <c>[Stats] rank_in_title</c>, the rank in the rank's colour right of the window's caption while the character carries a pair at rank 1 or more.
/// Host thread.
/// </summary>
sealed class StatsPanels(NitoryuSession session)
{
    const string Font = "Kenshi_StandardFont_Medium", TitleFont = "Kenshi_StandardFont_Large", TagFont = "Kenshi_StandardFont_Small";

    /// <summary>The window caption's font (<c>Kenshi_WindowCXP</c>'s caption: <c>Kenshi_TextboxPaintedText</c>).</summary>
    const string CaptionFont = "Kenshi_PaintedTextFont_Medium";

    /// <summary>The interface's scale (1 at 1080 lines), from the last frame.</summary>
    static float s_scale = 1;

    readonly StatsLines _lines = new(session);
    readonly TextWrap _wrap = new();
    StatsPane? _pane;
    string _row = "", _value = "", _title = "", _tag = "";

    /// <summary>The window caption's rectangle and text as last arranged.</summary>
    UiRect? _caption;
    string _captionText = "";

    public static void Frame(ModFrame frame) => s_scale = frame.UiScale > 0 ? frame.UiScale : 1;

    public void Register(UiRegistration registration, StatsPane pane)
    {
        _pane = pane;
        _row = registration.RegisterStyle("pane-row", new UiStyle { FontName = Font, TextAlign = "Left VCenter" });
        _value = registration.RegisterStyle("pane-value", new UiStyle { FontName = Font, TextAlign = "Right VCenter" });
        _title = registration.RegisterStyle("pane-title", new UiStyle { FontName = TitleFont, TextAlign = "Left VCenter" });
        _tag = registration.RegisterStyle("pane-tag", new UiStyle { FontName = TagFont, TextAlign = "Left VCenter" });
        registration.AddScreenControls("stats", "Description1Panel", UiAnchorPlacement.Inside, Left);
        registration.AddScreenControls("stats", "Description2Panel", UiAnchorPlacement.Inside, Right);
        registration.AddScreenOverrides("stats", "Root@Caption*", Caption);
        registration.AddScreenControls("stats", "Root", UiAnchorPlacement.Inside, TitleTag);
    }

    PaneInfo? Shown(UiScreenContext context) =>
        _pane is { } pane && pane.Selected(context) && context.Character is { } c && StatsPane.Info.TryGetValue(c.Id, out var info) ? info : null;

    #region Left panel

    UiNode? Left(UiScreenContext context)
    {
        if (!session.Config.StatsShow || Shown(context) is not { } info) return null;

        var rows = _lines.Left(info);
        float scale = s_scale, width = context.Anchor.Width - 27 * scale;
        float row = MathF.Min(20 * scale, (context.Anchor.Height - 28 * scale) / Math.Max(1, rows.Count - 1));
        float text = Math.Clamp(row / (20 * scale), 0.6f, 1);
        var root = new UiNode("nitoryu-pane-left") { Pickable = false };
        float y = 4 * scale;
        for (int i = 0; i < rows.Count; i++)
        {
            float h = rows[i].Title ? 24 * scale : row;
            AddRow(root, i, rows[i], new UiPlacement(width, h, Left: 19 * scale, Top: y), text);
            y += h;
        }

        return root;
    }

    void AddRow(UiNode root, int i, PaneRow row, UiPlacement place, float text)
    {
        root.Children.Add(Label("nitoryu-pane-l" + i, row.Title ? _title : _row, row.Label, place, row.Title ? 1 : text));
        if (row.Value.Length > 0) root.Children.Add(Label("nitoryu-pane-v" + i, _value, row.Value, place, text));
    }

    UiNode Label(string id, string style, string text, UiPlacement place, float scale) => new(id, UiNodeKind.Label)
    {
        Placement = place,
        Style = style,
        Text = text,
        TextColour = UiColours.Ink,
        TextScale = scale,
        Pickable = false,
    };

    #endregion

    #region Right panel

    /// <summary>The right panel's paragraphs from under the engine's bar (its track 8 px down, 12 high), wrapped to its text's width.</summary>
    UiNode? Right(UiScreenContext context)
    {
        if (!session.Config.StatsShow || Shown(context) is null) return null;

        float scale = s_scale, top = 20 * scale;
        float width = context.Anchor.Width - 50 * scale, room = context.Anchor.Height - top - 4 * scale;
        if (width <= 0 || room <= 0) return null;

        var (lines, size) = Fit(context.Frame, _lines.Right(), width, room);
        float line = TextWrap.LineHeight(context.Frame, Font, size);
        var root = new UiNode("nitoryu-pane-right") { Pickable = false };
        float y = top;
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length > 0)
                root.Children.Add(Label("nitoryu-pane-r" + i, _row, lines[i], new UiPlacement(width, line, Left: 27 * scale, Top: y), size));
            y += lines[i].Length > 0 ? line : line / 2;
        }

        return root;
    }

    /// <summary>The paragraphs' lines at the largest text scale (1 down to 0.6) that fits <paramref name="room"/>; a blank is half a line.</summary>
    (List<string> Lines, float Scale) Fit(UiFrameContext frame, List<PanePara> paras, float width, float room)
    {
        float size = 1;
        while (true)
        {
            var lines = Wrap(frame, paras, width, size);
            float line = TextWrap.LineHeight(frame, Font, size);
            float height = lines.Sum(l => l.Length > 0 ? line : line / 2);
            if (height <= room || size <= 0.6f) return (lines, size);

            size = MathF.Max(0.6f, size * 0.9f);
        }
    }

    List<string> Wrap(UiFrameContext frame, List<PanePara> paras, float width, float size)
    {
        var lines = new List<string>();
        foreach (var para in paras)
        {
            if (para.Text.Length == 0)
            {
                lines.Add("");
                continue;
            }

            foreach (string line in _wrap.Lines(frame, para.Text, Font, size, width)) lines.Add(para.Colour + line);
        }

        return lines;
    }

    #endregion

    #region Rank in the title

    /// <summary>Notes the window caption's rectangle and text (changes nothing).</summary>
    UiWidgetOverride? Caption(UiScreenContext context)
    {
        if (context.Widget is { } caption)
        {
            _caption = caption.Bounds;
            _captionText = caption.Caption;
        }

        return null;
    }

    /// <summary>
    /// The rank tag (the original's <c>Nitoryu_rank_tag</c>): right of the centred caption text by 10 px, as high as the caption, its width the
    /// tag's text width x 1.08 + 8.
    /// </summary>
    UiNode? TitleTag(UiScreenContext context)
    {
        if (!session.Config.RankInTitle || _caption is not { } caption || context.Character is not { } c) return null;
        if (!StatsPane.Info.TryGetValue(c.Id, out var info) || info.Tier <= 0 || !info.Carries) return null;

        int rank = Math.Min(info.Tier, 5);
        string text = UiColours.Rank(rank, session.Config.RankColours) + Ranks.NameOrNumber(session.Text, rank);
        float captionWidth = context.Frame.Measure(_captionText, CaptionFont).X;
        float tagWidth = context.Frame.Measure(text, TagFont).X;
        float left = caption.X - context.Anchor.X + (caption.Width - captionWidth) / 2 + captionWidth + 10;
        var place = new UiPlacement(tagWidth * 1.08f + 8, caption.Height, Left: left, Top: caption.Y - context.Anchor.Y);
        var root = new UiNode("nitoryu-rank-tag-root") { Pickable = false };
        root.Children.Add(new UiNode("nitoryu-rank-tag", UiNodeKind.Label) { Placement = place, Style = _tag, Text = text, Pickable = false });
        return root;
    }

    #endregion
}
