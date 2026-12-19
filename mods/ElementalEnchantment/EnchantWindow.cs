using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.ElementalEnchantment;

/// <summary>
/// The ENCHANTMENT panel (<see cref="EnchantPanel"/>) as the original shows it (README "Window"): beside the stats window, 12 pixels right of
/// it and 10 down, while one of your characters is shown there; the ENCHANTMENT button inside the stats window, under the attributes,
/// shows and hides it, open at first and for every character alike (not saved). The character menu row and the HUD panel line (this port's)
/// open it on its own, centred, unless the stats window already shows it for that character. Dragging the header moves both; a choice is a
/// command the world applies in its slow step.
/// </summary>
sealed class EnchantWindow(ModContext context, EnchantSettings settings) : IUiExtension
{
    const string Beside = "beside", Alone = "alone";

    /// <summary>The panel beside the stats window is shown (the original's shared flag, open at first).</summary>
    volatile bool _shown = true;
    bool _explicit;

    /// <summary>The panel's view: the secondary's effect instead of the main's.</summary>
    volatile bool _subView;

    /// <summary>The character the panel was opened on alone; none while closed.</summary>
    CharacterId _open = CharacterId.None;

    /// <summary>The character the stats window showed the panel for, and when (milliseconds), so the lone panel stands aside.</summary>
    CharacterId _besideFor = CharacterId.None;
    long _besideAt;

    /// <summary>How far the player dragged the panel, pixels (kept for the session).</summary>
    Vector2 _moved;

    string _enchant = "", _enchantAction = "";
    OriginalArt? _art;
    EnchantPanel? _panel;

    public string Id => "dxseba.elementalenchantment.window";

    /// <summary>Opens the panel alone on <paramref name="character"/> (interface thread).</summary>
    public void Open(CharacterId character) => _open = character;

    public void Register(UiRegistration registration)
    {
        _art = new OriginalArt(context);
        _panel = new EnchantPanel(settings, _art, Keys(registration));
        _enchant = registration.RegisterStyle("enchant", Button(new(.4f, .38f, .357f, 1)));
        _enchantAction = registration.RegisterAction("enchant", _ => { _shown = !_shown; _explicit = true; });
        registration.Contribute(UiSlots.Overlay, BuildAlone, order: 62);
        registration.AddScreenControls("stats", "Root", UiAnchorPlacement.Inside, EnchantButton);
        registration.AddScreenControls("stats", "Root", UiAnchorPlacement.Right, BuildBeside);
    }

    PanelKeys Keys(UiRegistration r) => new(
        r.RegisterStyle("header", new() { Skin = "Kenshi_GenericWindowHeaderSkin" }),
        r.RegisterStyle("title", Ink(new(.78f, .72f, .62f, 1)) with { TextAlign = "Center" }),
        r.RegisterStyle("close", new() { Skin = "Kenshi_CloseButtonSkin" }),
        r.RegisterStyle("body", new() { Skin = "Kenshi_GenericWindowSkin" }),
        r.RegisterStyle("inner", new() { Skin = "Kenshi_GenericTextBoxSkin" }),
        r.RegisterStyle("ink", Ink(new(.0784314f, .0313726f, .0235294f, 1))),
        r.RegisterStyle("barback", new() { Skin = "Kenshi_ProgressBarEmptySkin" }),
        r.RegisterStyle("barfill", new() { Skin = "Kenshi_ProgressBarFilledSkin" }),
        r.RegisterStyle("bartext", Ink(new(.90f, .86f, .76f, 1))),
        r.RegisterStyle("button", Button(new(.4f, .38f, .357f, 1))),
        r.RegisterStyle("chosen", Button(new(.69f, .678f, .596f, 1))),
        r.RegisterAction("close", c => Close(c.Argument)),
        r.RegisterAction("drag", c => _moved += c.Kind == UiEventKind.Drag ? c.Delta : Vector2.Zero),
        r.RegisterAction("tab", c => Tab(c.Argument)),
        r.RegisterAction("row", c => Choose(c.Argument)));

    /// <summary>Text in the original's painted font on the empty text skin (its text template), in <paramref name="colour"/>.</summary>
    static UiStyle Ink(Vector4 colour) => new() { Skin = "Kenshi_TextBoxEmptySkin", FontName = "Kenshi_PaintedTextFont_Medium", Text = colour };

    /// <summary>The game's button skin, its text in <paramref name="colour"/> (the skin's own normal or checked colour).</summary>
    static UiStyle Button(Vector4 colour) =>
        new() { Skin = "Kenshi_Button1Skin", FontName = "Kenshi_PaintedTextFont_Medium", TextAlign = "Center", Text = colour };

    /// <summary>The ENCHANTMENT button inside the stats window, for one of your characters the system knows.</summary>
    UiNode? EnchantButton(UiScreenContext screen)
    {
        if (!settings.Enabled || Shown(screen) is not ({ } id, _)) return null;

        var (x, y, w, h) = ButtonPlace(screen.Anchor.Width, screen.Anchor.Height);
        return new UiNode("ee-enchant", UiNodeKind.Button)
        {
            Placement = new(w, h, Left: x, Top: y), Text = Translations.T("ENCHANTMENT"), Action = _enchantAction, Style = _enchant,
            TextScale = Math.Min(1, w / 170),
        };
    }

    /// <summary>
    /// The button's place in a stats window of <paramref name="width"/> by <paramref name="height"/>: (15, 260), 170 by 26, shrunk with a
    /// window under 460 by 380 (to 65 % at most) and kept 8 pixels inside its bottom.
    /// </summary>
    static (float X, float Y, float W, float H) ButtonPlace(float width, float height)
    {
        float f = Math.Max(65, Math.Min(100, Math.Min(width < 460 ? width * 100 / 460 : 100, height < 380 ? height * 100 / 380 : 100)));
        float h = f * 26 / 100, y = f * 260 / 100;
        if (y + h > height - 8) y = height - h - 8;

        return (f * 15 / 100, Math.Max(8, y), f * 170 / 100, h);
    }

    /// <summary>
    /// The panel beside the stats window, while shown: 12 pixels right of it and 10 down (plus the drag), moved left as far as it must to
    /// stay on the screen (Meitou centres the stats window, so the original's place would run off a 16:9 screen).
    /// </summary>
    UiNode? BuildBeside(UiScreenContext screen)
    {
        if (!settings.Enabled || !_shown || _panel is null || Shown(screen) is not ({ } id, { } view)) return null;

        float s = _panel.Scale, right = screen.Anchor.X + screen.Anchor.Width;
        if (!_explicit && right + (12 + EnchantPanel.Width) * s > screen.Frame.Viewport.Width)
        {
            _shown = false;
            return null;
        }
        (_besideFor, _besideAt) = (id, Environment.TickCount64);
        float left = Math.Min(12 * s + _moved.X, screen.Frame.Viewport.Width - right - EnchantPanel.Width * s);
        return _panel.Build(id, view, _subView, left, 10 * s + _moved.Y, Beside);
    }

    /// <summary>The panel opened alone, centred, unless the stats window shows it for the same character.</summary>
    UiNode BuildAlone(UiFrameContext frame)
    {
        bool besideIt = _besideFor == _open && Environment.TickCount64 - _besideAt < 500;
        if (_open.IsNone || besideIt || !settings.Enabled || _panel is null || View(_open) is not { } view)
            return new UiNode("ee-hidden") { Visible = false };

        float s = _panel.Scale;
        var root = new UiNode("ee") { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(_panel.Build(_open, view, _subView, (frame.Viewport.Width - EnchantPanel.Width * s) / 2 + _moved.X,
            (frame.Viewport.Height - EnchantPanel.Height * s) / 2 + _moved.Y, Alone));
        return root;
    }

    /// <summary>The close button: the panel beside the stats window hides (as the ENCHANTMENT button would), the lone one closes.</summary>
    void Close(string place)
    {
        if (place == Beside) _shown = false;
        else _open = CharacterId.None;
    }

    /// <summary>A tab: the main's effect, or the secondary's from level 50.</summary>
    void Tab(string argument)
    {
        if (EnchantPanel.Parse(argument) is not (var id, var sub, _)) return;

        _subView = sub && View(id) is { Level: >= Elements.SecondaryLevel };
    }

    /// <summary>
    /// An element button: the main row views and sets the main element, the SUB row (from level 50) the secondary; nothing for a character
    /// without elemental ability.
    /// </summary>
    void Choose(string argument)
    {
        if (EnchantPanel.Parse(argument) is not (var id, var sub, Element element) || View(id) is not { Able: true } view) return;
        if (sub && view.Level < Elements.SecondaryLevel) return;

        _subView = sub;
        context.Enqueue(new ChooseElementOrder(id, sub, (byte)element) { Tick = context.Tick });
    }

    /// <summary>The stats window's character and its view, when it is one of yours the system knows.</summary>
    static (CharacterId?, EnchantView?) Shown(UiScreenContext screen)
    {
        if (screen.Character is not { IsPlayer: true } character || View(character.Id) is not { Player: true } view) return (null, null);

        return (character.Id, view);
    }

    static EnchantView? View(CharacterId id) =>
        ElementalEnchantmentMod.Running?.View.TryGetValue(id, out var view) == true ? view : null;
}
