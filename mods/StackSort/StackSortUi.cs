using System.Globalization;
using Meitou.Game.Host.Input;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Meitou.StackSort;

/// <summary>
/// Keep the sort strip below the window, clear of ARRANGE and adjacent mod buttons.
/// </summary>
sealed class StackSortUi(StripGeometry strip) : IUiExtension
{
    /// <summary>
    /// The window kinds with an ARRANGE for a character's grid: the inventory (the main grid) and the worn bag's window.
    /// </summary>
    const string Inventory = "inventory", Bag = "bag";

    /// <summary>
    /// The registered style and press action.
    /// </summary>
    string _button = "", _press = "";

    /// <summary>
    /// The command queue of the last built window (the same queue for every window).
    /// </summary>
    Action<SimCommand>? _enqueue;

    /// <summary>
    /// The tick of the last built window, for the command.
    /// </summary>
    Func<long>? _tick;

    public string Id => "dxseba.stacksort.ui";

    public void Register(UiRegistration registration)
    {
        _button = registration.RegisterStyle("button", new() { Skin = "Kenshi_Button1Skin", TextAlign = "Center" });
        _press = registration.RegisterAction("press", Press);
        registration.AddScreenControls(Inventory, "Root", UiAnchorPlacement.Below, c => Build(c, bag: false));
        registration.AddScreenControls(Bag, "Root", UiAnchorPlacement.Below, c => Build(c, bag: true));
    }

    /// <summary>
    /// The strip for the window's character; nothing for a window of no player character or with StackSort off.
    /// </summary>
    UiNode? Build(UiScreenContext context, bool bag)
    {
        if (!StackSortMod.Settings.Enabled || context.Character is not { IsPlayer: true } owner) return null;

        long now = Environment.TickCount64;
        Precompute.Open[(owner.Id, bag)] = now;
        _enqueue = context.Enqueue;
        _tick = () => context.Tick;
        if (Precompute.WantsStep((owner.Id, bag), context.Tick, now)) context.Enqueue(new StackSortWatch { Tick = context.Tick });

        // Leave the right end of the inventory footer free for Character Inspector and Transmog.
        float available = bag ? context.Anchor.Width : Math.Max(1, context.Anchor.Width - 160);
        float ratio = Math.Min(1, available / strip.Width);
        float margin = (available - strip.Width * ratio) / 2;
        float top = context.Anchor.Y + context.Anchor.Height + 26 > context.Frame.Viewport.Height ? -context.Anchor.Height - 26 : 2;
        float offset = bag ? 0 : Math.Clamp(strip.BodyOffset, -margin, margin);
        var root = new UiNode("stacksort")
        {
            Placement = new(strip.Width * ratio, 24, Left: margin + offset, Top: top),
            Flow = UiFlow.Row, Gap = strip.Gap * ratio,
        };
        var original = StackSortMod.Original;
        int shown = LayoutCycle.Shown.TryGetValue((owner.Id, bag), out int n) ? n : 1;
        root.Children.Add(Button("back", "<", strip.Arrow * ratio, Argument(ArrangeMode.Previous, owner.Id, bag)));
        root.Children.Add(Button("sort", original.SortCaption(shown), strip.Sort * ratio, Argument(ArrangeMode.Next, owner.Id, bag, sort: true),
            UiPointerEvents.Buttons));
        root.Children.Add(Button("dim", original.GoalCaption(LayoutCycle.Current), strip.Dim * ratio, Argument(ArrangeMode.SwitchGoal, owner.Id, bag)));
        root.Children.Add(Button("next", ">", strip.Arrow * ratio, Argument(ArrangeMode.Next, owner.Id, bag)));
        return root;
    }

    /// <summary>
    /// One strip button.
    /// </summary>
    UiNode Button(string id, string text, float width, string argument, UiPointerEvents pointer = UiPointerEvents.None) =>
        new("stacksort-" + id, UiNodeKind.Button)
        {
            Placement = new(width, UiLength.Fill), Text = text, Style = _button, Action = _press, Argument = argument, Pointer = pointer,
        };

    /// <summary>
    /// A button's argument: what it asks, whether it is the sort button (a right click undoes), the grid and the character.
    /// </summary>
    static string Argument(ArrangeMode mode, CharacterId character, bool bag, bool sort = false) =>
        string.Join(':', (int)mode, sort ? 1 : 0, bag ? 1 : 0, character.Slot, character.Generation);

    /// <summary>
    /// A press: StackSort's arrange command with what the button asks (a right click on the sort button: undo; other buttons: nothing).
    /// </summary>
    void Press(UiActionContext action)
    {
        var parts = action.Argument.Split(':');
        if (parts.Length != 5 || _enqueue is not { } enqueue || _tick is not { } tick) return;

        var numbers = parts.Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        bool undo = numbers[1] == 1 && action.Button == MouseButton.Right;
        if (action.Button != MouseButton.Left && !undo) return;

        var mode = undo ? ArrangeMode.Undo : (ArrangeMode)numbers[0];
        var character = new CharacterId(numbers[3], numbers[4]);
        enqueue(new StackSortArrange(character, numbers[2] == 1, mode) { Tick = tick() });
    }
}
