using System.Diagnostics;
using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.QueenBirthing;

/// <summary>
/// The original's GIVE BIRTH button in a living player queen's inventory window (TOO HUNGRY below the worker's cost) at the original's place,
/// window-relative x 0.52, left of ARRANGE (<c>UiRegistration.AddScreenControls("inventory", "ArrangeButton", Left, ...)</c>), with ARRANGE
/// moved right from 0.6615 to 0.7615 for her (<c>AddScreenOverrides</c>, Bounds), as the original does; and its popup at the pointer: WORKER
/// DRONE (130), SOLDIER DRONE (230), HIVE PRINCE (230), each enabled while her hunger covers it. The popup hides once the pointer has been off it
/// for more than 10 frames (the original's rule, kept by a frame callback) or when its window closes (not arranged for
/// <see cref="WindowGoneSeconds"/>: the game reuses a screen's arrangement between input changes, so a frame without a build is no close).
/// </summary>
sealed class BirthButton(IReadOnlyList<BirthKind> kinds) : IUiExtension
{
    /// <summary>
    /// The original's popup size, its buttons' height and step, and their top margin and side margins.
    /// </summary>
    const float MenuWidth = 176, MenuHeight = 100, ButtonHeight = 24, ButtonStep = 30, ButtonTop = 8, ButtonInset = 12;

    /// <summary>
    /// The original's window-relative layout: ARRANGE's width, its x for a queen and otherwise (the vanilla place), and the button's x and width.
    /// </summary>
    const float ArrangeWidth = 0.22179f, ArrangeQueenX = 0.761479f, ArrangeVanillaX = 0.661479f, ButtonX = 0.52f, ButtonWidth = 0.22f;

    /// <summary>
    /// The button's width against ARRANGE's, and the gap between them against ARRANGE's width (ARRANGE moved).
    /// </summary>
    const float WidthShare = ButtonWidth / ArrangeWidth, GapShare = (ArrangeQueenX - ButtonX - ButtonWidth) / ArrangeWidth;

    /// <summary>
    /// ARRANGE's move for a queen against its width.
    /// </summary>
    const float MoveShare = (ArrangeQueenX - ArrangeVanillaX) / ArrangeWidth;

    /// <summary>
    /// The original's popup offset from the pointer, and how many frames the pointer may be off it before it hides.
    /// </summary>
    const float PointerLeft = 12, PointerUp = 4;

    const int OutsideFrames = 10;

    /// <summary>
    /// The least time the pointer must be off the popup before it hides: the original's 10 frames at its 60 fps. At a high frame rate 10 frames
    /// alone are a few hundredths of a second, which hid the popup while the pointer went to a row (player report).
    /// </summary>
    const double OutsideSeconds = 1.25;

    /// <summary>
    /// The button's font (ARRANGE's template font), the room its skin's edges take from the caption, and the smallest scale the caption shrinks to.
    /// </summary>
    const string ButtonFont = "Kenshi_PaintedTextFont_Medium";

    const float CaptionInset = 12, MinCaptionScale = 0.5f;

    /// <summary>
    /// How long the popup's window may go without being arranged before the popup counts as closed with it (the game remakes an open screen's
    /// arrangement at least every 50 ms).
    /// </summary>
    const double WindowGoneSeconds = 0.25;

    static readonly Stopwatch Clock = Stopwatch.StartNew();

    /// <summary>
    /// The registered styles and actions.
    /// </summary>
    string _button = "", _row = "", _panel = "", _press = "", _choose = "";

    /// <summary>
    /// The last built window's context (its queen, anchor and command queue).
    /// </summary>
    UiScreenContext? _last;

    /// <summary>
    /// The queen the popup is open for (none: closed), its top-left corner on the screen, and the frames the pointer has been off it.
    /// </summary>
    CharacterId _open = CharacterId.None;

    Vector2 _menuAt;
    UiRect _inventory;

    int _outside;

    /// <summary>
    /// When the pointer last left the popup, on <see cref="Clock"/>.
    /// </summary>
    double _leftAt;

    /// <summary>
    /// The pointer at the last frame, in screen pixels. A press on a screen's extension control runs its action without the pointer
    /// (<c>UiActionContext.Position</c> is set for overlay pointer events only), so the popup opens where the pointer last was.
    /// </summary>
    Vector2 _pointer;

    /// <summary>
    /// When the popup's window last built its button, on <see cref="Clock"/> (the popup hides when its window closes).
    /// </summary>
    double _builtAt;

    /// <summary>
    /// The queen's hunger at the window's last build, for the popup's rows.
    /// </summary>
    float _hunger;

    public string Id => "dxseba.queenbirthing.ui";

    public void Register(UiRegistration registration)
    {
        // ARRANGE's template (Kenshi_Button1, kenshi_templates.xml): this skin with the painted font; the standard font cut GIVE BIRTH short.
        _button = registration.RegisterStyle("button", new()
        {
            Skin = "Kenshi_Button1Skin", FontName = ButtonFont, TextAlign = "Center",
        });
        _row = registration.RegisterStyle("row", new() { Background = new(.28f, .22f, .16f, 1), Hover = new(.46f, .36f, .24f, 1), Text = new(1, .95f, .85f, 1), TextAlign = "Center" });
        _panel = registration.RegisterStyle("panel", new() { Background = new(.10f, .08f, .06f, 1) });
        _press = registration.RegisterAction("birth", Press);
        _choose = registration.RegisterAction("kind", Choose);
        registration.AddScreenOverrides("inventory", "Root", c =>
        {
            if (Hunger(c) is not null) _inventory = c.Anchor;
            return null;
        });
        registration.AddScreenOverrides("inventory", "ArrangeButton", MoveArrange);
        registration.AddScreenControls("inventory", "ArrangeButton", UiAnchorPlacement.Left, Build);
        registration.Contribute(UiSlots.Overlay, BuildMenu, order: 50);
        registration.AddText(StartNames.Text);
    }

    /// <summary>
    /// ARRANGE moved right by 0.1 of the window's width in a window that shows the button (the original's 0.6615 to 0.7615 for a queen).
    /// </summary>
    UiWidgetOverride? MoveArrange(UiScreenContext context)
    {
        if (Hunger(context) is null) return null;

        var at = context.Anchor;
        return new UiWidgetOverride { Bounds = at with { X = at.X + MoveShare * at.Width } };
    }

    /// <summary>The hunger of the window's living player queen when the button shows for her; null otherwise.</summary>
    float? Hunger(UiScreenContext context)
    {
        if (kinds.Count == 0 || !QueenBirthingMod.Settings.Enabled) return null;

        if (context.Character is not { IsPlayer: true, Body: { Dead: false } } queen) return null;

        return BirthSystem.Queens is { } queens && queens.TryGetValue(queen.Id, out float hunger) ? hunger : null;
    }

    /// <summary>
    /// Once a frame: hides the popup when the pointer has been off it for more than <see cref="OutsideFrames"/> frames and
    /// <see cref="OutsideSeconds"/>, or its window is gone.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        _pointer = frame.Pointer;
        if (_open.IsNone) return;

        var menu = new UiRect(_menuAt.X, _menuAt.Y, MenuWidth, MenuHeight);
        double now = Clock.Elapsed.TotalSeconds;
        if (menu.Contains(frame.Pointer.X, frame.Pointer.Y)) (_outside, _leftAt) = (0, now);
        else _outside++;
        bool windowGone = Clock.Elapsed.TotalSeconds - _builtAt > WindowGoneSeconds;
        if (windowGone || _outside > OutsideFrames && now - _leftAt > OutsideSeconds) _open = CharacterId.None;
    }

    /// <summary>
    /// The button in a living player queen's window; nothing in anyone else's. Each build marks her window as still open for the popup.
    /// </summary>
    UiNode? Build(UiScreenContext context)
    {
        if (Hunger(context) is not { } hunger || context.Character is not { } queen) return null;

        _last = context;
        _hunger = hunger;
        if (_open == queen.Id) _builtAt = Clock.Elapsed.TotalSeconds;
        string caption = hunger >= kinds[0].Cost ? "GIVE BIRTH" : "TOO HUNGRY";
        var root = new UiNode("queenbirth") { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(new("queenbirth-button", UiNodeKind.Button)
        {
            Placement = new(new UiLength(0, WidthShare), UiLength.Fill, Right: GapShare * context.Anchor.Width),
            Text = caption, TextScale = CaptionScale(context, caption),
            Style = _button, Action = _press,
        });
        return root;
    }

    /// <summary>
    /// The text scale that fits <paramref name="caption"/> in the button at this window size (the button is a share of ARRANGE's width, so a
    /// small screen cut it to "TOO HU..."): 1 when it fits, smaller down to <see cref="MinCaptionScale"/>; null when the host measures no text.
    /// </summary>
    static float? CaptionScale(UiScreenContext context, string caption)
    {
        var size = context.Frame.Measure(caption, ButtonFont);
        float room = WidthShare * context.Anchor.Width - CaptionInset;
        if (size.X <= 0 || room <= 0) return null;

        float fitWidth = room / size.X, fitHeight = size.Y > 0 ? context.Anchor.Height / size.Y : 1;
        return Math.Clamp(Math.Min(fitWidth, fitHeight), MinCaptionScale, 1);
    }

    /// <summary>
    /// The popup in the overlay while open: one button per kind the data offers, enabled while her hunger covers its cost. A screen control is
    /// clipped to the rectangle beside its anchor, which cut the popup down to the strip left of ARRANGE (it seemed not to open).
    /// </summary>
    UiNode BuildMenu(UiFrameContext frame)
    {
        var root = new UiNode("queenbirth-overlay") { Placement = UiPlacement.Fill, Pickable = false, Layer = UiOverlayLayer.Popup };
        if (_open.IsNone) return root;

        var menu = new UiNode("queenbirth-menu")
        {
            Placement = new(MenuWidth, MenuHeight, Left: _menuAt.X, Top: _menuAt.Y), Style = _panel,
        };
        root.Children.Add(menu);
        foreach (var (kind, row) in kinds.Select((k, i) => (k, i)))
        {
            menu.Children.Add(new($"queenbirth-kind-{kind.Index}", UiNodeKind.Button)
            {
                Placement = new(MenuWidth - 2 * ButtonInset, ButtonHeight, Left: ButtonInset, Top: ButtonTop + row * ButtonStep),
                Text = $"{kind.Label.ToUpperInvariant()} ({kind.ShownCost})", Style = _row, Action = _choose,
                Argument = kind.Index.ToString(System.Globalization.CultureInfo.InvariantCulture), Enabled = _hunger >= kind.Cost,
            });
        }

        return root;
    }

    /// <summary>
    /// GIVE BIRTH (or TOO HUNGRY): opens the popup at the pointer, kept on the screen, as the original's <c>ShowBirthMenu</c>.
    /// </summary>
    void Press(UiActionContext action)
    {
        if (_last?.Character is not { } queen) return;

        var view = action.Frame.Viewport;
        var at = action.Position != Vector2.Zero ? action.Position : _pointer;
        float x = Math.Clamp(at.X - PointerLeft, view.X, Math.Max(view.X, view.X + view.Width - MenuWidth));
        if (_inventory.Width > 0 && _inventory.Contains(at.X, at.Y))
        {
            float right = _inventory.X + _inventory.Width + 4;
            if (right + MenuWidth <= view.X + view.Width) x = right;
            else if (_inventory.X >= view.X + MenuWidth + 4) x = _inventory.X - MenuWidth - 4;
        }
        float y = Math.Clamp(at.Y - PointerUp, view.Y, Math.Max(view.Y, view.Y + view.Height - MenuHeight));
        (_open, _menuAt, _outside, _builtAt, _leftAt) = (queen.Id, new(x, y), 0, Clock.Elapsed.TotalSeconds, Clock.Elapsed.TotalSeconds);
    }

    /// <summary>
    /// A kind's button: the birth order for the queen the popup is open for; the popup closes.
    /// </summary>
    void Choose(UiActionContext action)
    {
        var queen = _open;
        _open = CharacterId.None;
        if (queen.IsNone || _last is not { } context || !int.TryParse(action.Argument, out int kind)) return;

        context.Enqueue(new GiveBirthOrder(queen, kind) { Tick = context.Tick });
    }
}
