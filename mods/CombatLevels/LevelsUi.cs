using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Meitou.CombatLevels;

/// <summary>
/// Draws the levels on the overlay's Back layer (the original's: under the HUD and the windows, over the world and its name tags), in
/// <c>Kenshi_StandardFont_Large</c> (the original's <c>Kenshi_TextboxStandardText_Large</c>) at the size settings, each text over a dark copy one
/// pixel down and right (the original's text shadow, 0.1 grey). Registers the stats line too (<see cref="StatsLine"/>).
/// <list type="bullet">
/// <item>Over heads (<b>Verified</b>, its <c>nearbyPass</c>): a boxed level centred in its box on the point; an unboxed one in a box 4 pixels
/// wider than the text and 22 pixels (or the text's height) high, centred on the point.</item>
/// <item>By the pointer (<b>Verified</b>, its <c>hoverPass</c>): name and level in one box above and left of the pointer's tip, gap the larger of
/// 6 and 11 pixels, held on the screen; the name (yellow) and the level each centred in a box 2 pixels wider than its text, the larger of 5 and a
/// third of the text height apart. Bold draws a second copy 1 pixel (2 from a 36-pixel text) to the right. Without its box the room round the
/// text is 2 pixels at the sides.</item>
/// </list>
/// </summary>
sealed class LevelsUi(LevelOverlay overlay, LevelSettings settings, LevelBoxes boxes, StatsLine statsLine) : IUiExtension
{
    /// <summary>
    /// The levels' font.
    /// </summary>
    const string Font = "Kenshi_StandardFont_Large";

    /// <summary>
    /// The name tag's row height the original falls back to, pixels.
    /// </summary>
    const float TagRow = 22;

    /// <summary>
    /// The text shadow's colour.
    /// </summary>
    static readonly Vector4 ShadowColour = new(0.1f, 0.1f, 0.1f, 1);

    /// <summary>
    /// The name's colour by the pointer.
    /// </summary>
    static readonly Vector4 Yellow = new(1, 1, 0, 1);

    /// <summary>
    /// The text style's key.
    /// </summary>
    string _text = "";

    public string Id => "dxseba.combatlevels.levels";

    public void Register(UiRegistration registration)
    {
        _text = registration.RegisterStyle("level", new UiStyle { FontName = Font, TextAlign = "Center", TextPadding = new(0, 0, 0, 0) });
        boxes.Register(registration);
        registration.AddCharacterPanelLines(statsLine.Lines);
        registration.Contribute(UiSlots.Overlay, Build, order: 40);
    }

    /// <summary>
    /// The overlay: the levels over heads and by the pointer.
    /// </summary>
    UiNode Build(UiFrameContext frame)
    {
        var overheads = overlay.Overheads;
        var pointer = overlay.Pointer;

        // The levels follow the camera and the pointer, so the overlay is laid out every frame while any shows.
        bool any = overheads.Count > 0 || pointer is not null;
        var root = new UiNode("combatlevels") { Placement = UiPlacement.Fill, Pickable = false, Animated = any, Layer = UiOverlayLayer.Back };
        for (int i = 0; i < overheads.Count; i++)
        {
            AddOverhead(frame, root, "combatlevels-" + i, overheads[i]);
        }

        if (pointer is not null) AddPointer(frame, root, pointer);

        return root;
    }

    #region Over heads

    /// <summary>
    /// A level over a head, boxed or not, centred on its point.
    /// </summary>
    void AddOverhead(UiFrameContext frame, UiNode root, string id, Overhead level)
    {
        var size = Measure(frame, level.Text, level.Scale);
        if (level.Boxed)
        {
            var (padX, padY) = boxes.Pads(size.Y);
            float width = size.X + 2 * padX, height = size.Y + 2 * padY;
            var box = new UiRect(MathF.Floor(level.At.X - width / 2), MathF.Floor(level.At.Y - height / 2), width, height);
            boxes.Add(root, id + "-box", box);
            AddText(root, id, box, level.Text, level.Colour, level.Scale);
            return;
        }

        float wide = size.X + 4, high = MathF.Max(TagRow, size.Y);
        AddText(root, id, new UiRect(MathF.Floor(level.At.X - wide / 2), MathF.Floor(level.At.Y - high / 2), wide, high), level.Text, level.Colour,
            level.Scale);
    }

    #endregion

    #region By the pointer

    /// <summary>
    /// The name and level by the pointer, in their box.
    /// </summary>
    void AddPointer(UiFrameContext frame, UiNode root, PointerLevel level)
    {
        var size = Measure(frame, level.Text, level.Scale);
        var name = level.Name is { } text ? Measure(frame, text, level.Scale) : Vector2.Zero;
        float height = MathF.Max(size.Y, name.Y);
        int thick = settings.HoverBold ? (height >= 36 ? 2 : 1) : 0;
        float between = MathF.Max(5, MathF.Floor(height / 3)), nameWidth = level.Name is null ? 0 : name.X + 2;
        float lead = level.Name is null ? 0 : nameWidth + thick + between;
        var (padX, padY) = settings.HoverBackground ? boxes.Pads(height) : (2, 0);
        float boxWidth = (lead > 0 ? lead + 2 : 0) + size.X + thick + 2 * padX, boxHeight = height + 2 * padY;
        float gap = MathF.Max(6, TagRow / 2);
        float left = MathF.Max(0, level.Pointer.X - gap - boxWidth), top = MathF.Max(0, level.Pointer.Y - gap - boxHeight);
        if (settings.HoverBackground) boxes.Add(root, "combatlevels-pointer-box", new UiRect(left, top, boxWidth, boxHeight));

        float x = left + padX;
        if (level.Name is { } shownName)
        {
            AddBold(root, "combatlevels-pointer-name", new UiRect(x, top, nameWidth, boxHeight), shownName, Yellow, level.Scale, thick);
            x += nameWidth + thick + between;
        }

        var levelBox = lead > 0 ? new UiRect(x, top, size.X + 2, boxHeight) : new UiRect(left, top, boxWidth - thick, boxHeight);
        AddBold(root, "combatlevels-pointer-level", levelBox, level.Text, level.Colour, level.Scale, thick);
    }

    /// <summary>
    /// A text, and with Bold by the pointer its copy <paramref name="thick"/> pixels to the right.
    /// </summary>
    void AddBold(UiNode root, string id, UiRect box, string text, Vector4 colour, float scale, int thick)
    {
        AddText(root, id, box, text, colour, scale);
        if (thick > 0) AddText(root, id + "-bold", box with { X = box.X + thick }, text, colour, scale);
    }

    #endregion

    /// <summary>
    /// A centred text over its shadow.
    /// </summary>
    void AddText(UiNode root, string id, UiRect box, string text, Vector4 colour, float scale)
    {
        root.Children.Add(Label(id + "-shadow", box with { X = box.X + 1, Y = box.Y + 1 }, text, ShadowColour with { W = colour.W }, scale));
        root.Children.Add(Label(id, box, text, colour, scale));
    }

    /// <summary>
    /// A centred text, not taking the pointer.
    /// </summary>
    UiNode Label(string id, UiRect box, string text, Vector4 colour, float scale) =>
        new(id, UiNodeKind.Label)
        {
            Placement = new UiPlacement(box.Width, box.Height, Left: box.X, Top: box.Y),
            Text = text,
            Style = _text,
            TextColour = colour,
            TextScale = scale,
            Pickable = false,
        };

    /// <summary>
    /// The text's width and line height at <paramref name="scale"/>; the font's 22-pixel row as a stand-in without a measure (a headless host).
    /// </summary>
    static Vector2 Measure(UiFrameContext frame, string text, float scale)
    {
        var size = frame.Measure(text, Font, Math.Clamp(scale, 0.01f, UiHost.MaxTextScale));
        return size.Y > 0 ? size : new Vector2(text.Length * TagRow * 0.5f * scale, TagRow * scale);
    }
}
