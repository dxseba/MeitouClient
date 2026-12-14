using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.CharacterInspector;

/// <summary>
/// The inspector window (non-modal, as the original's): the character's name (", - part" in part view) and a close button over the body
/// silhouette on the left and the protection panel on the right (<see cref="InspectorContent"/>). The silhouette fills each part with its
/// mitigation band and lights the part under the pointer; a click on a part with that layer in the anatomy shows the part (refreshed from the
/// world), Back returns to the overview. STATS for the same character again, the close button or Esc shut it.
/// </summary>
sealed class InspectorWindow(ModContext context, CiSettings settings, InspectorState state, Silhouette silhouette) : IUiExtension
{
    #region State and actions

    /// <summary>
    /// The character shown, or none.
    /// </summary>
    CharacterId _target = CharacterId.None;

    /// <summary>
    /// Whether the window is open (host thread).
    /// </summary>
    bool _open;

    /// <summary>
    /// The layer of the part shown, or "" for the overview.
    /// </summary>
    string _part = "";

    /// <summary>
    /// The pointer at the last frame, screen pixels.
    /// </summary>
    Vector2 _pointer;

    /// <summary>
    /// The silhouette's rectangle at the last build, screen pixels.
    /// </summary>
    UiRect _body;

    /// <summary>
    /// The registered actions' keys.
    /// </summary>
    string _close = "", _back = "", _press = "";

    /// <summary>
    /// The registered styles' keys.
    /// </summary>
    string _panel = "", _title = "", _text = "", _button = "";

    /// <summary>
    /// The right panel's builder, made once the text style is registered.
    /// </summary>
    InspectorContent? _content;

    /// <summary>
    /// The extension's id.
    /// </summary>
    public string Id => "dxseba.characterinspector.window";

    /// <summary>
    /// Opens the window on <paramref name="character"/> (overview), or shuts it when it already shows that character.
    /// </summary>
    public void Toggle(CharacterId character)
    {
        if (_open && _target == character)
        {
            Close();
            return;
        }

        _target = character;
        _open = true;
        _part = "";
        Request();
        Log($"window opened for character {character}");
    }

    /// <summary>
    /// Keeps the pointer for the silhouette's highlight (once a frame).
    /// </summary>
    public void Frame(ModFrame frame) => _pointer = frame.Pointer;

    /// <summary>
    /// Registers the styles, actions, Esc and the overlay.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        var pad = new UiInsets(4, 1, 4, 1);
        _panel = registration.RegisterStyle("panel", new() { Background = new(.10f, .085f, .07f, .95f), Text = Display.Header });
        _title = registration.RegisterStyle("title", new() { Background = new(.16f, .13f, .10f, 1), Text = Display.Header, TextPadding = pad });
        _text = registration.RegisterStyle("text", new() { Text = Display.Header, TextPadding = pad });
        _button = registration.RegisterStyle("button", new()
        {
            Skin = "Kenshi_Button1Skin", FontName = "Kenshi_PaintedTextFont_Medium", TextAlign = "Center",
        });
        _content = new InspectorContent(context.Tr, _text);

        _close = registration.RegisterAction("close", _ => Close());
        _back = registration.RegisterAction("back", _ => _part = "");
        _press = registration.RegisterAction("body", PressBody);
        registration.AddKeyInput(Escape);
        registration.Contribute(UiSlots.Overlay, Build, order: 56);
    }

    /// <summary>
    /// Shuts the window.
    /// </summary>
    void Close()
    {
        if (_open)
        {
            Log("window closed");
        }

        _open = false;
        _part = "";
    }

    /// <summary>
    /// Esc shuts the open window.
    /// </summary>
    bool Escape(UiKeyInput input)
    {
        if (!_open || !input.Cancel)
        {
            return false;
        }

        Close();
        return true;
    }

    /// <summary>
    /// A click on the silhouette: the part under it, when the anatomy has it, is shown with the character's gear read again.
    /// </summary>
    void PressBody(UiActionContext click)
    {
        string layer = LayerAt(click.Position);
        if (state.View is not { } view || !view.Parts.Any(p => p.Layer == layer))
        {
            return;
        }

        _part = layer;
        Request();
        Log($"part {layer}");
    }

    /// <summary>
    /// Asks the simulation for the shown character's view.
    /// </summary>
    void Request() => context.Enqueue(new InspectRequest(_target) { Tick = context.Tick });

    /// <summary>
    /// The silhouette layer under a screen point, or "".
    /// </summary>
    string LayerAt(Vector2 at)
    {
        if (_body.Width <= 0 || _body.Height <= 0)
        {
            return "";
        }

        return silhouette.LayerAt((at.X - _body.X) / _body.Width, (at.Y - _body.Y) / _body.Height);
    }

    /// <summary>
    /// Writes to the log with Detailed log on.
    /// </summary>
    void Log(string text)
    {
        if (settings.Debug)
        {
            context.Log(text);
        }
    }

    #endregion

    #region Layout

    /// <summary>
    /// The title bar's height in pixels.
    /// </summary>
    const float TitleHeight = 28;

    /// <summary>
    /// The window, or a hidden node while it is shut or the view has not come.
    /// </summary>
    UiNode Build(UiFrameContext frame)
    {
        if (!_open || !settings.Enabled || state.View is not { } view || view.Id != _target || _content is null)
        {
            return new UiNode("ci-hidden") { Visible = false };
        }

        var at = WindowRect(frame.Viewport);
        var shownPart = view.Parts.FirstOrDefault(p => p.Layer == _part && _part.Length > 0);

        var window = new UiNode("ci-window") { Placement = new(at.Width, at.Height, Left: at.X, Top: at.Y), Style = _panel };
        window.Children.Add(TitleBar(view, shownPart, at.Width));
        window.Children.Add(Client(view, shownPart, at, (text, scale) => frame.Measure(text, scale: scale).X));

        var root = new UiNode("ci") { Placement = UiPlacement.Fill, Pickable = false, Layer = UiOverlayLayer.Popup };
        root.Children.Add(window);
        return root;
    }

    /// <summary>
    /// The window's least width in pixels, so the panel's texts fit on small screens (a port choice; the original's is 0.34 of the screen).
    /// </summary>
    const float MinWidth = 640;

    /// <summary>
    /// The window on <paramref name="screen"/>: the original's (0.30, 0.20, 0.34 x 0.48 of it), at least <see cref="MinWidth"/> wide and kept on
    /// the screen.
    /// </summary>
    static UiRect WindowRect(UiRect screen)
    {
        float width = Math.Min(Math.Max(0.34f * screen.Width, MinWidth), screen.Width);
        float left = Math.Min(0.30f * screen.Width, screen.Width - width);
        return new UiRect(left, 0.20f * screen.Height, width, 0.48f * screen.Height);
    }

    /// <summary>
    /// The caption (name, or "name - part") and the close button.
    /// </summary>
    UiNode TitleBar(CharacterView view, PartView? part, float width)
    {
        string caption = part is null ? view.Name : view.Name + " - " + part.Name;
        var bar = new UiNode("ci-titlebar") { Placement = new(width, TitleHeight), Style = _title, Pickable = false };
        bar.Children.Add(new UiNode("ci-caption", UiNodeKind.Label)
        {
            Placement = new(width - TitleHeight, TitleHeight), Text = caption, Style = _text, TextColour = Display.Header,
        });
        bar.Children.Add(new UiNode("ci-close", UiNodeKind.Button)
        {
            Placement = new(TitleHeight - 4, TitleHeight - 4, Left: width - TitleHeight + 2, Top: 2), Text = "X", Style = _button,
            Action = _close,
        });
        return bar;
    }

    /// <summary>
    /// The window's client: the silhouette (0.02, 0.04, 0.40 x 0.92 of it), the right panel (0.44, 0.02, 0.54 x 0.82) and in part view Back
    /// (0.56, 0.88, 0.30 x 0.09), as the original's.
    /// </summary>
    UiNode Client(CharacterView view, PartView? part, UiRect window, Func<string, float, float> measure)
    {
        float width = window.Width, height = window.Height - TitleHeight;
        var client = new UiNode("ci-client") { Placement = new(width, height, Top: TitleHeight), Pickable = false };

        var body = new UiRect(window.X + 0.02f * width, window.Y + TitleHeight + 0.04f * height, 0.40f * width, 0.92f * height);
        _body = body;
        if (silhouette.Available)
        {
            client.Children.Add(Body(view, body, new Vector2(0.02f * width, 0.04f * height)));
        }

        float panelWidth = 0.54f * width, panelHeight = 0.82f * height;
        var panel = new UiNode("ci-panel") { Placement = new(panelWidth, panelHeight, Left: 0.44f * width, Top: 0.02f * height), Pickable = false };
        var rows = part is null
            ? _content!.Overview(view, panelWidth, panelHeight, measure)
            : _content!.Part(part, panelWidth, panelHeight, measure);
        panel.Children.AddRange(rows);
        client.Children.Add(panel);

        if (part is not null)
        {
            client.Children.Add(new UiNode("ci-back", UiNodeKind.Button)
            {
                Placement = new(0.30f * width, 0.09f * height, Left: 0.56f * width, Top: 0.88f * height), Text = context.Tr("Back"),
                Style = _button, Action = _back,
            });
        }

        return client;
    }

    /// <summary>
    /// The silhouette: each layer's band fill (grey when the anatomy lacks it), the highlight of the part under the pointer (or the part shown),
    /// and a clickable area over them.
    /// </summary>
    UiNode Body(CharacterView view, UiRect body, Vector2 offset)
    {
        var node = new UiNode("ci-body") { Placement = new(body.Width, body.Height, Left: offset.X, Top: offset.Y), Action = _press };
        foreach (string layer in Silhouette.Layers)
        {
            node.Children.Add(Picture("ci-fill-" + layer, silhouette.Picture(layer, Fill(view, layer))));
        }

        string lit = LayerAt(_pointer) is { Length: > 0 } hovered ? hovered : _part;
        if (lit.Length > 0)
        {
            node.Children.Add(Picture("ci-hl-" + lit, silhouette.Picture(lit, "hl")));
        }

        return node;
    }

    /// <summary>
    /// The band of a layer's part ("grey" when the anatomy has no part on that layer).
    /// </summary>
    static string Fill(CharacterView view, string layer) =>
        view.Parts.FirstOrDefault(p => p.Layer == layer) is { } part ? Display.Band(Display.Mitigation(part.Weighted)) : "grey";

    /// <summary>
    /// A picture filling its parent.
    /// </summary>
    static UiNode Picture(string id, string path) => new(id, UiNodeKind.Image) { Placement = UiPlacement.Fill, Image = path };

    #endregion
}
