using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Meitou.SimpleCompass;

/// <summary>
/// Draws the compass (<b>Verified</b>, DLL decompile, its widget set-up and update): a <c>Kenshi_Button1</c> button centred at the top, 1 % of the
/// screen's height down, sized by the look in fractions of the screen (number and direction 0.05 by 0.02, direction only 0.025 by 0.02, full 0.2
/// by 0.04). Its text is grey-brown, gold while the pointer is over it; a click steps to the next look. The full look adds the strip
/// (<see cref="CompassStrip"/>) in three boxes of <c>Kenshi_StandardFont_Medium</c> on the button's top edge, the centre one in larger type, and a
/// red caret under the centre.
/// </summary>
sealed class CompassUi(Compass compass) : IUiExtension
{
    /// <summary>
    /// The strip boxes' font (the original's <c>Kenshi_TextboxStandardText</c>).
    /// </summary>
    const string StripFont = "Kenshi_StandardFont_Medium";

    /// <summary>
    /// The strip's distance from the button's top and sides, pixels; the centre character's size over the font's.
    /// </summary>
    const float Inset = 5, CentreScale = 1.5f;

    /// <summary>
    /// The text's colour.
    /// </summary>
    static readonly Vector4 TextColour = new(0.4f, 0.380392f, 0.356863f, 1);

    /// <summary>
    /// The text's colour while the pointer is over the compass.
    /// </summary>
    static readonly Vector4 FocusColour = new(0.505882f, 0.4f, 0.207843f, 1);

    /// <summary>
    /// The caret's colour.
    /// </summary>
    static readonly Vector4 CaretColour = new(1, 0, 0, 1);

    /// <summary>
    /// The strip font's character widths, measured once each.
    /// </summary>
    readonly Dictionary<char, float> _widths = [];

    /// <summary>
    /// The registered style and action keys.
    /// </summary>
    string _button = "", _left = "", _centre = "", _right = "", _press = "";

    public string Id => "dxseba.simplecompass.compass";

    public void Register(UiRegistration registration)
    {
        var button = new UiStyle { Skin = "Kenshi_Button1Skin", FontName = "Kenshi_PaintedTextFont_Medium", TextAlign = "Center" };
        _button = registration.RegisterStyle("button", button);
        _left = registration.RegisterStyle("left", Strip("Right VCenter"));
        _centre = registration.RegisterStyle("centre", Strip("Center"));
        _right = registration.RegisterStyle("right", Strip("Left VCenter"));
        _press = registration.RegisterAction("press", Pointer);
        registration.Contribute(UiSlots.Overlay, Build, order: 30);
    }

    /// <summary>
    /// A strip box's style: the strip font, no padding, aligned as <paramref name="align"/>.
    /// </summary>
    static UiStyle Strip(string align) => new() { FontName = StripFont, TextAlign = align, TextPadding = new(0, 0, 0, 0) };

    /// <summary>
    /// The button's pointer events: the pointer coming and going lights the text, a press steps the look.
    /// </summary>
    void Pointer(UiActionContext action)
    {
        switch (action.Kind)
        {
            case UiEventKind.Enter:
                compass.Hovered = true;
                break;
            case UiEventKind.Leave:
                compass.Hovered = false;
                break;
            case UiEventKind.Press:
                compass.Next();
                break;
        }
    }

    /// <summary>
    /// The overlay: the button, with the strip in the full look.
    /// </summary>
    UiNode Build(UiFrameContext frame)
    {
        // The heading follows the camera, so the compass is laid out every frame.
        var root = new UiNode("simplecompass") { Placement = UiPlacement.Fill, Pickable = false, Animated = true };
        if (!compass.Visible) return root;

        var box = ButtonBox(frame.Viewport, compass.Look);
        var colour = compass.Hovered ? FocusColour : TextColour;
        var button = new UiNode("simplecompass-button", UiNodeKind.Button)
        {
            Placement = new UiPlacement(box.Width, box.Height, Left: box.X, Top: box.Y),
            Style = _button,
            Text = compass.Caption(),
            TextColour = colour,
            Action = _press,
            Pointer = UiPointerEvents.Hover,
        };
        if (compass.Look == CompassLook.Full) AddStrip(frame, button, box.Width, colour);

        root.Children.Add(button);
        return root;
    }

    /// <summary>
    /// The button's rectangle in the overlay: centred, 1 % of the height from the top, its size by the look.
    /// </summary>
    static UiRect ButtonBox(UiRect view, CompassLook look)
    {
        var size = look switch
        {
            CompassLook.Full => new Vector2(0.2f, 0.04f),
            CompassLook.DirectionOnly => new Vector2(0.025f, 0.02f),
            _ => new Vector2(0.05f, 0.02f),
        };
        float width = MathF.Floor(view.Width * size.X), height = MathF.Floor(view.Height * size.Y);
        return new(MathF.Floor((view.Width - width) / 2), MathF.Floor(view.Height * 0.01f), width, height);
    }

    #region Strip

    /// <summary>
    /// The strip's boxes, in pixels in the button with the strip font's height h: the centre box h * 0.8 wide in the middle, the left and right
    /// boxes filling the rest to 5 pixels from the button's sides, all 5 from its top; the caret in the centre box's column, h * 0.7 lower.
    /// </summary>
    void AddStrip(UiFrameContext frame, UiNode button, float width, Vector4 colour)
    {
        float height = frame.Measure("N", StripFont).Y is > 0 and var line ? line : 20;
        float centreWidth = MathF.Floor(height * 0.8f);
        float centreLeft = MathF.Floor((width - centreWidth) / 2);
        float sideWidth = Math.Max(0, width - (centreLeft + centreWidth) - Inset);
        var (left, centre, right) = CompassStrip.At(compass.Heading);

        string leftText = FitEnd(frame, left, sideWidth), rightText = FitStart(frame, right, sideWidth);
        button.Children.Add(Label("left", new(Inset, Inset, sideWidth, height), leftText, _left, colour, null));
        button.Children.Add(Centre(centre, centreLeft, centreWidth, height, colour));
        button.Children.Add(Label("right", new(centreLeft + centreWidth, Inset, sideWidth, height), rightText, _right, colour, null));
        float caretTop = Inset + MathF.Floor(height * 0.7f);
        button.Children.Add(Label("caret", new(centreLeft, caretTop, centreWidth, height), "^", _centre, CaretColour, null));
    }

    /// <summary>
    /// The centre character at 1.5 times the font's height, its box grown to that height round the same middle so the larger type is not
    /// shrunk to the box.
    /// </summary>
    UiNode Centre(string text, float left, float width, float height, Vector4 colour)
    {
        float tall = height * CentreScale;
        var box = new UiRect(left, Inset - (tall - height) / 2, width, tall);
        return Label("centre", box, text, _centre, colour, CentreScale);
    }

    /// <summary>
    /// A text box of the strip, not taking the pointer.
    /// </summary>
    static UiNode Label(string name, UiRect box, string text, string style, Vector4 colour, float? scale) =>
        new("simplecompass-" + name, UiNodeKind.Label)
        {
            Placement = new UiPlacement(box.Width, box.Height, Left: box.X, Top: box.Y),
            Text = text,
            Style = style,
            TextColour = colour,
            TextScale = scale,
            Pickable = false,
        };

    /// <summary>
    /// The end of <paramref name="text"/> that fits <paramref name="width"/> (the left box is right-aligned, so its start is cut off).
    /// </summary>
    string FitEnd(UiFrameContext frame, string text, float width)
    {
        float used = 0;
        int start = text.Length;
        while (start > 0 && used + Width(frame, text[start - 1]) <= width)
        {
            used += Width(frame, text[--start]);
        }

        return text[start..];
    }

    /// <summary>
    /// The start of <paramref name="text"/> that fits <paramref name="width"/> (the right box is left-aligned, so its end is cut off).
    /// </summary>
    string FitStart(UiFrameContext frame, string text, float width)
    {
        float used = 0;
        int end = 0;
        while (end < text.Length && used + Width(frame, text[end]) <= width)
        {
            used += Width(frame, text[end++]);
        }

        return text[..end];
    }

    /// <summary>
    /// The width of <paramref name="c"/> in the strip font.
    /// </summary>
    float Width(UiFrameContext frame, char c)
    {
        if (_widths.TryGetValue(c, out float width)) return width;

        width = frame.Measure(c.ToString(), StripFont).X;
        if (width > 0) _widths[c] = width;

        return width;
    }

    #endregion
}
