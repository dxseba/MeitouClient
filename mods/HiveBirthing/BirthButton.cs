using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.HiveBirthing;

/// <summary>
/// The originals' GIVE BIRTH button in a living player queen's inventory window (her plan's low caption below its ready amount) at window-relative
/// x 0.52, left of ARRANGE (<c>UiRegistration.AddScreenControls("inventory", "ArrangeButton", Left, ...)</c>), with ARRANGE moved right from
/// 0.6615 to 0.7615 for her (<c>AddScreenOverrides</c>, Bounds); and its popup at the pointer (below her window, <see cref="Press"/>) with her
/// plan's rows, each enabled while she has its cost. The popup hides once the pointer has been off it for the variant's frames, or when its
/// window closes (not arranged for <see cref="WindowGoneSeconds"/>: the game reuses a screen's arrangement between input changes, so a frame
/// without a build is no close).
/// </summary>
sealed class BirthButton(string id, BirthVariant variant) : IUiExtension
{
    /// <summary>
    /// The originals' popup height, their buttons' height and step, and their top margin and side margins.
    /// </summary>
    const float MenuHeight = 100, ButtonHeight = 24, ButtonStep = 30, ButtonTop = 8, ButtonInset = 12;

    /// <summary>
    /// The originals' window-relative layout: ARRANGE's width, its x for a queen and otherwise (the vanilla place), and the button's x and width.
    /// </summary>
    const float ArrangeWidth = 0.22179f, ArrangeQueenX = 0.761479f, ArrangeVanillaX = 0.661479f, ButtonX = 0.52f, ButtonWidth = 0.22f;

    /// <summary>
    /// The button's width against ARRANGE's, the gap between them against ARRANGE's width (ARRANGE moved), and ARRANGE's move against its width.
    /// </summary>
    const float WidthShare = ButtonWidth / ArrangeWidth, GapShare = (ArrangeQueenX - ButtonX - ButtonWidth) / ArrangeWidth;

    const float MoveShare = (ArrangeQueenX - ArrangeVanillaX) / ArrangeWidth;

    /// <summary>
    /// The originals' popup offset from the pointer.
    /// </summary>
    const float PointerLeft = 12, PointerUp = 4;

    /// <summary>
    /// The frame rate the originals' frame counts are taken at: the pointer must also be off the popup for that many 60ths of a second, or at a
    /// high frame rate the popup hides while the pointer goes to a row (player report on the Queen Birthing port).
    /// </summary>
    const double OriginalFps = 60;

    /// <summary>
    /// The button's font (ARRANGE's template font), the room its skin's edges take from the caption, and the smallest scale the caption shrinks to.
    /// </summary>
    const string ButtonFont = "Kenshi_PaintedTextFont_Medium";

    const float CaptionInset = 12, MinCaptionScale = 0.5f;

    /// <summary>
    /// How long the popup's window may go without being arranged before the popup counts as closed with it.
    /// </summary>
    const double WindowGoneSeconds = 0.25;

    static readonly Stopwatch Clock = Stopwatch.StartNew();

    /// <summary>
    /// The registered styles and actions.
    /// </summary>
    string _button = "", _row = "", _panel = "", _press = "", _choose = "";

    /// <summary>
    /// The last built window's context (its queen, anchor and command queue), and her state at that build.
    /// </summary>
    UiScreenContext? _last;

    QueenState? _state;

    /// <summary>
    /// The queen the popup is open for (none: closed), its top-left corner, the top of the area that counts as on it (the pointer where it
    /// opened, when that is above it), whether the pointer has been on it, and the frames it has been off.
    /// </summary>
    CharacterId _open = CharacterId.None;

    Vector2 _menuAt;

    float _reachTop;

    bool _hovered;

    int _outside;

    /// <summary>
    /// When the pointer last left the popup, and when the popup's window last built its button, on <see cref="Clock"/>.
    /// </summary>
    double _leftAt, _builtAt;

    /// <summary>
    /// The pointer at the last frame, in screen pixels: a press on a screen's extension control runs its action without the pointer, so the popup
    /// opens where the pointer last was.
    /// </summary>
    Vector2 _pointer;

    /// <summary>
    /// The inventory window last arranged for a queen, and whose it is (the popup opens below it).
    /// </summary>
    UiRect _window;

    CharacterId _windowOf = CharacterId.None;

    public string Id => id;

    public void Register(UiRegistration registration)
    {
        // ARRANGE's template (Kenshi_Button1, kenshi_templates.xml): this skin with the painted font.
        _button = registration.RegisterStyle("button", new() { Skin = "Kenshi_Button1Skin", FontName = ButtonFont, TextAlign = "Center" });
        _row = registration.RegisterStyle("row", new() { Skin = "Kenshi_Button1Skin", TextAlign = "Center" });
        _panel = registration.RegisterStyle("panel", new() { Skin = "Kenshi_FloatingPanelSkin" });
        _press = registration.RegisterAction("birth", Press);
        _choose = registration.RegisterAction("kind", Choose);
        registration.AddScreenOverrides("inventory", "ArrangeButton", MoveArrange);
        registration.AddScreenOverrides("inventory", "Root", NoteWindow);
        registration.AddScreenControls("inventory", "ArrangeButton", UiAnchorPlacement.Left, Build);
        registration.Contribute(UiSlots.Overlay, BuildMenu, order: 50);
    }

    /// <summary>
    /// Notes a queen's inventory window (its <c>Root</c> widget); changes nothing.
    /// </summary>
    UiWidgetOverride? NoteWindow(UiScreenContext context)
    {
        if (State(context) is not null && context.Character is { } queen) (_window, _windowOf) = (context.Anchor, queen.Id);

        return null;
    }

    /// <summary>
    /// ARRANGE moved right by 0.1 of the window's width in a window that shows the button.
    /// </summary>
    UiWidgetOverride? MoveArrange(UiScreenContext context)
    {
        if (State(context) is null) return null;

        var at = context.Anchor;
        return new UiWidgetOverride { Bounds = at with { X = at.X + MoveShare * at.Width } };
    }

    /// <summary>
    /// The state of the window's living player queen when the button shows for her; null otherwise.
    /// </summary>
    static QueenState? State(UiScreenContext context)
    {
        if (!HiveBirthingMod.Settings.Enabled) return null;
        if (context.Character is not { IsPlayer: true, Body: { Dead: false } } queen) return null;

        if (BirthSystem.Replica)
            return BirthSystem.Remote?.Queens.FirstOrDefault(q => q.Slot == queen.Id.Slot && q.Generation == queen.Id.Generation)?.State;
        return BirthSystem.Queens is { } queens && queens.TryGetValue(queen.Id, out var state) ? state : null;
    }

    /// <summary>
    /// Once a frame: hides the popup when the pointer has been off it for more than the variant's frames (and as many 60ths of a second), or its
    /// window is gone. The strip from where it opened down to it counts as on it: the originals open it round the pointer, so it starts there.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        _pointer = frame.Pointer;
        if (_open.IsNone) return;

        var reach = new UiRect(_menuAt.X, _reachTop, variant.MenuWidth, _menuAt.Y + MenuHeight - _reachTop);
        double now = Clock.Elapsed.TotalSeconds;
        if (reach.Contains(frame.Pointer.X, frame.Pointer.Y)) (_hovered, _outside, _leftAt) = (true, 0, now);
        else _outside++;

        int frames = variant.HideFrames(_hovered);
        bool away = _outside > frames && now - _leftAt > frames / OriginalFps;
        if (away || now - _builtAt > WindowGoneSeconds) _open = CharacterId.None;
    }

    /// <summary>
    /// The button in a living player queen's window; nothing in anyone else's. Each build marks her window as still open for the popup.
    /// </summary>
    UiNode? Build(UiScreenContext context)
    {
        if (State(context) is not { } state || context.Character is not { } queen) return null;

        (_last, _state) = (context, state);
        if (_open == queen.Id) _builtAt = Clock.Elapsed.TotalSeconds;
        string caption = state.Amount >= state.Plan.ReadyAt ? "GIVE BIRTH" : state.Plan.LowCaption;
        var root = new UiNode(id) { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(new($"{id}-button", UiNodeKind.Button)
        {
            Placement = new(new UiLength(0, WidthShare), UiLength.Fill, Right: GapShare * context.Anchor.Width),
            Text = caption, TextScale = CaptionScale(context, caption),
            Style = _button, Action = _press,
        });
        return root;
    }

    /// <summary>
    /// The text scale that fits <paramref name="caption"/> in the button at this window size: 1 when it fits, smaller down to
    /// <see cref="MinCaptionScale"/>; null when the host measures no text.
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
    /// The popup in the overlay while open: one button per birth of her plan, enabled while she has its cost (a screen control would be clipped
    /// to the strip beside its anchor). The contribution is the popup's own rectangle, nothing while closed. Node ids carry the port's id: the
    /// overlay looks its controls up by name across every extension.
    /// </summary>
    UiNode BuildMenu(UiFrameContext frame)
    {
        if (_open.IsNone || _state is not { } state) return new UiNode($"{id}-overlay") { Placement = new(0, 0), Pickable = false };

        float width = variant.MenuWidth;
        var menu = new UiNode($"{id}-menu")
        {
            Placement = new(width, MenuHeight, Left: _menuAt.X, Top: _menuAt.Y), Style = _panel, Layer = UiOverlayLayer.Popup,
        };
        foreach (var (kind, row) in state.Plan.Kinds.Select((k, i) => (k, i)))
        {
            menu.Children.Add(new($"{id}-kind-{kind.Index}", UiNodeKind.Button)
            {
                Placement = new(width - 2 * ButtonInset, ButtonHeight, Left: ButtonInset, Top: ButtonTop + row * ButtonStep),
                Text = kind.Caption, Style = _row, Action = _choose,
                Argument = kind.Index.ToString(CultureInfo.InvariantCulture), Enabled = state.Amount >= kind.Cost,
            });
        }

        return menu;
    }

    /// <summary>
    /// GIVE BIRTH (or the low caption): opens the popup at the pointer, no higher than her window's bottom edge, kept on the screen. Meitou gives a
    /// press inside an open window to the window before the overlay, so a row over the window's bottom strip (the worker's, opened at the pointer
    /// as the original does) took no clicks.
    /// </summary>
    void Press(UiActionContext action)
    {
        if (_last?.Character is not { } queen) return;

        var view = action.Frame.Viewport;
        var at = action.Position != Vector2.Zero ? action.Position : _pointer;
        float below = _windowOf == queen.Id ? _window.Y + _window.Height : view.Y;
        float x = Math.Clamp(at.X - PointerLeft, view.X, Math.Max(view.X, view.X + view.Width - variant.MenuWidth));
        float y = Math.Clamp(Math.Max(at.Y - PointerUp, below), view.Y, Math.Max(view.Y, view.Y + view.Height - MenuHeight));
        double now = Clock.Elapsed.TotalSeconds;
        (_open, _menuAt, _reachTop, _hovered) = (queen.Id, new(x, y), Math.Min(at.Y, y), false);
        (_outside, _builtAt, _leftAt) = (0, now, now);
    }

    /// <summary>
    /// A row: the birth order for the queen the popup is open for; the popup closes.
    /// </summary>
    void Choose(UiActionContext action)
    {
        var queen = _open;
        _open = CharacterId.None;
        if (queen.IsNone || _last is not { } context || !int.TryParse(action.Argument, out int kind)) return;

        context.Enqueue(new GiveBirthOrder(queen, kind) { Tick = context.Tick });
    }
}
