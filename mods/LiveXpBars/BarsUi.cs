using System.Globalization;
using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Meitou.LiveXpBars;

/// <summary>
/// The bars on the interface's overlay, rebuilt every frame while shown (they fade on real time): per row the skill's name, its whole level, the
/// progress to the next level in per cent and a bar (the game's empty progress-bar skin, filled by a tinted white square), rows stacked from the
/// kept place; an optional background; in setup mode a hint and a frame that drags the bars.
/// </summary>
sealed class BarsUi(BarTracker tracker, BarSettings settings, Func<string, string> tr, string square, Action<string, int> keep) : IUiExtension
{
    /// <summary>
    /// A row's height (px).
    /// </summary>
    const float RowHeight = 24;

    /// <summary>
    /// The level column's width (px).
    /// </summary>
    const float LevelWidth = 40;

    /// <summary>
    /// The percentage column's width (px).
    /// </summary>
    const float PercentWidth = 60;

    /// <summary>
    /// The bar's height (px).
    /// </summary>
    const float BarHeight = 12;

    /// <summary>
    /// The least bar width (px).
    /// </summary>
    const float MinBar = 20;

    /// <summary>
    /// The least room kept right of the bars' left edge (px).
    /// </summary>
    const float MinRight = 80;

    /// <summary>
    /// The game panel's margin around the rows (px).
    /// </summary>
    const float GamePad = 12;

    /// <summary>
    /// A flat background's and the setup frame's margin around the rows (px).
    /// </summary>
    const float FlatPad = 6;

    /// <summary>
    /// The opacity below which a row is not drawn.
    /// </summary>
    const float Floor = 0.004f;

    /// <summary>
    /// The largest percentage shown.
    /// </summary>
    const float MaxPercent = 99.9f;

    /// <summary>
    /// The setup hint (the original's text, which its catalogues translate).
    /// </summary>
    const string SetupHint = "Drag to place. SHIFT+B when done.";

    /// <summary>
    /// The registered style and action names.
    /// </summary>
    string _text = "", _number = "", _track = "", _filled = "", _panel = "", _frame = "", _drag = "";

    /// <summary>
    /// The drag not yet kept (px).
    /// </summary>
    Vector2 _dragged;

    /// <summary>
    /// The bars' place as last laid out.
    /// </summary>
    Vector2 _placed;

    public string Id => "dxseba.livexpbars.ui";

    public void Register(UiRegistration registration)
    {
        _text = registration.RegisterStyle("text", new() { TextAlign = "Left VCenter" });
        _number = registration.RegisterStyle("number", new() { TextAlign = "Right VCenter" });
        _track = registration.RegisterStyle("track", new() { Skin = "Kenshi_ProgressBarEmptySkin" });
        _filled = registration.RegisterStyle("filled", new() { Skin = "Kenshi_ProgressBarFilledSkin" });
        _panel = registration.RegisterStyle("panel", new() { Skin = "Kenshi_FloatingPanelSkin" });
        _frame = registration.RegisterStyle("frame", new() { Skin = "Kenshi_GenericTextBoxFlatSkin" });
        _drag = registration.RegisterAction("drag", Pointer);
        registration.Contribute(UiSlots.Overlay, Build, order: 50);
    }

    /// <summary>
    /// Turns setup mode on or off (the SHIFT+B key); leaving it keeps a drag not yet kept.
    /// </summary>
    public void ToggleSetup()
    {
        if (tracker.Setup) Keep();
        tracker.Setup = !tracker.Setup;
    }

    /// <summary>
    /// The overlay's node: hidden, or the bars.
    /// </summary>
    UiNode Build(UiFrameContext frame)
    {
        var rows = tracker.Shown ? tracker.Visible(Floor).ToList() : [];
        if (!tracker.Shown || (rows.Count == 0 && !tracker.Setup)) return new UiNode("lxb-hidden") { Visible = false };

        float hint = tracker.Setup ? RowHeight : 0;
        float step = RowHeight + settings.RowSpacing;
        float height = hint + (rows.Count == 0 ? 0 : (rows.Count - 1) * step + RowHeight);
        _placed = Place(frame.Viewport, height);
        var block = new UiRect(_placed.X, _placed.Y, settings.Width, height);
        var root = new UiNode("lxb") { Placement = UiPlacement.Fill, Pickable = false, Animated = true, ShowWithHudHidden = !settings.HideWithGUI };

        AddBackground(root, block, rows.Count == 0 ? 1 : rows.Max(r => r.Alpha));
        if (tracker.Setup) AddSetup(root, block);

        var colours = new RowColours(settings);
        for (int k = 0; k < rows.Count; k++) AddRow(root, rows[k].Row, rows[k].Alpha, block.X, block.Y + hint + k * step, colours);

        return root;
    }

    /// <summary>
    /// The bars' top left: the kept place plus a drag under way, held on the screen (the left edge at most 80 px from the right, the block
    /// inside the bottom).
    /// </summary>
    Vector2 Place(UiRect viewport, float height)
    {
        float left = settings.Left + _dragged.X;
        float top = settings.Top + _dragged.Y;
        float maxLeft = Math.Max(0, viewport.Width - MinRight);
        float maxTop = Math.Max(0, viewport.Height - Math.Max(RowHeight, height));
        return new(Math.Clamp(left, 0, maxLeft), Math.Clamp(top, 0, maxTop));
    }

    /// <summary>
    /// The background under the rows (Background: game panel, a flat colour, or none), as opaque as the most opaque row times its opacity.
    /// </summary>
    void AddBackground(UiNode root, UiRect block, float alpha)
    {
        string kind = settings.Background.Trim();
        float opacity = Math.Clamp(settings.BackgroundOpacity, 0, 1) * alpha;
        if (string.Equals(kind, "game", StringComparison.OrdinalIgnoreCase))
        {
            root.Children.Add(new UiNode("lxb-bg") { Style = _panel, Pickable = false, Opacity = opacity, Placement = At(Grown(block, GamePad)) });
            return;
        }

        if (Palette.Parse(kind) is not { } colour || square.Length == 0) return;

        root.Children.Add(new UiNode("lxb-bg", UiNodeKind.Image)
        {
            Image = square, Tint = colour, Pickable = false, Opacity = opacity, Placement = At(Grown(block, FlatPad)),
        });
    }

    /// <summary>
    /// Setup mode's frame (it takes the drag) and hint line.
    /// </summary>
    void AddSetup(UiNode root, UiRect block)
    {
        root.Children.Add(new UiNode("lxb-frame")
        {
            Style = _frame, Pickable = true, Action = _drag, Pointer = UiPointerEvents.Drag | UiPointerEvents.Release,
            Placement = At(Grown(block, FlatPad)),
        });
        root.Children.Add(new UiNode("lxb-hint", UiNodeKind.Label)
        {
            Text = SetupHint, Style = _text, TextColour = Palette.TextColour(settings.Hint, Palette.HintFallback),
            Placement = At(new(block.X, block.Y, settings.Width, RowHeight)),
        });
    }

    /// <summary>
    /// One row: name, level, percentage and bar at <paramref name="y"/>.
    /// </summary>
    void AddRow(UiNode root, BarRow row, float alpha, float x, float y, RowColours colours)
    {
        float gap = settings.ColumnGap;
        float levelX = x + settings.NameWidth + gap;
        float percentX = levelX + LevelWidth + gap;
        float barX = percentX + PercentWidth + gap;
        float level = MathF.Floor(row.Value);
        float percent = Math.Min((row.Value - level) * 100, MaxPercent);
        string id = $"lxb-{(int)row.Stat}";

        root.Children.Add(Label($"{id}-name", tr(row.Label), _text, colours.Name, alpha, new(x, y, settings.NameWidth, RowHeight)));
        root.Children.Add(Label($"{id}-level", level.ToString("0", CultureInfo.InvariantCulture), _number, colours.Level(level), alpha,
            new(levelX, y, LevelWidth, RowHeight)));
        root.Children.Add(Label($"{id}-percent", percent.ToString("0.0", CultureInfo.InvariantCulture) + "%", _number, colours.Percent(percent),
            alpha, new(percentX, y, PercentWidth, RowHeight)));
        AddBar(root, id, new(barX, y + (RowHeight - BarHeight) / 2, Math.Max(MinBar, x + settings.Width - barX), BarHeight), percent / 100, alpha,
            colours);
    }

    /// <summary>
    /// The bar: the empty track and its fill to <paramref name="fraction"/> (BarColour: by progress, the game's filled skin, or a colour).
    /// </summary>
    void AddBar(UiNode root, string id, UiRect track, float fraction, float alpha, RowColours colours)
    {
        root.Children.Add(new UiNode($"{id}-track") { Style = _track, Pickable = false, Opacity = alpha, Placement = At(track) });

        var fill = track with { Width = track.Width * Math.Clamp(fraction, 0, 1) };
        if (fill.Width < 1) return;

        if (colours.Fill(fraction * 100) is not { } colour)
        {
            root.Children.Add(new UiNode($"{id}-fill") { Style = _filled, Pickable = false, Opacity = alpha, Placement = At(fill) });
            return;
        }

        if (square.Length == 0) return;

        root.Children.Add(new UiNode($"{id}-fill", UiNodeKind.Image)
        {
            Image = square, Tint = colour, Pickable = false, Opacity = alpha, Placement = At(fill),
        });
    }

    /// <summary>
    /// The setup frame's events: a drag moves the bars, the release keeps the place.
    /// </summary>
    void Pointer(UiActionContext context)
    {
        if (!tracker.Setup) return;

        if (context.Kind == UiEventKind.Drag) _dragged += context.Delta;
        else if (context.Kind == UiEventKind.Release) Keep();
    }

    /// <summary>
    /// Keeps the dragged place in the settings (<c>Left</c>, <c>Top</c>), as the original writes them to its ini.
    /// </summary>
    void Keep()
    {
        if (_dragged == Vector2.Zero) return;

        _dragged = Vector2.Zero;
        keep(nameof(BarSettings.Left), (int)MathF.Round(_placed.X));
        keep(nameof(BarSettings.Top), (int)MathF.Round(_placed.Y));
    }

    /// <summary>
    /// A text cell.
    /// </summary>
    static UiNode Label(string id, string text, string style, Vector4 colour, float alpha, UiRect at) =>
        new(id, UiNodeKind.Label) { Text = text, Style = style, TextColour = colour, Opacity = alpha, Placement = At(at) };

    /// <summary>
    /// A placement at a screen rectangle (the overlay's root fills the screen).
    /// </summary>
    static UiPlacement At(UiRect r) => new(r.Width, r.Height, Left: r.X, Top: r.Y);

    /// <summary>
    /// <paramref name="r"/> grown by <paramref name="pad"/> on every side.
    /// </summary>
    static UiRect Grown(UiRect r, float pad) => new(r.X - pad, r.Y - pad, r.Width + 2 * pad, r.Height + 2 * pad);
}

/// <summary>
/// The colours of one frame's rows, from the settings: the name's, the level's and percentage's (by value or plain) and the fill's.
/// </summary>
sealed class RowColours(BarSettings settings)
{
    /// <summary>
    /// The level steps.
    /// </summary>
    readonly Vector4[] _steps = Palette.Steps(settings.LevelTexts());

    /// <summary>
    /// The plain level and percentage colour.
    /// </summary>
    readonly Vector4 _plain = Palette.TextColour(settings.Plain, Palette.TextFallback);

    /// <summary>
    /// The skill name's colour.
    /// </summary>
    public Vector4 Name { get; } = Palette.TextColour(settings.Name, Palette.TextFallback);

    /// <summary>
    /// The level's colour.
    /// </summary>
    public Vector4 Level(float level) => settings.ColourLevel ? Palette.Of(_steps, level, settings.SmoothColours) : _plain;

    /// <summary>
    /// The percentage's colour.
    /// </summary>
    public Vector4 Percent(float percent) => settings.ColourPercent ? Palette.Of(_steps, percent, settings.SmoothColours) : _plain;

    /// <summary>
    /// The fill's colour; null for <c>skin</c> (the game's filled skin).
    /// </summary>
    public Vector4? Fill(float percent)
    {
        string kind = settings.BarColour.Trim();
        if (string.Equals(kind, "skin", StringComparison.OrdinalIgnoreCase)) return null;

        return Palette.Parse(kind) ?? Palette.Of(_steps, percent, settings.SmoothColours);
    }
}
