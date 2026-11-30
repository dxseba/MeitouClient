using System.Collections.Concurrent;
using System.Globalization;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Meitou.Nitoryu;

/// <summary>What a character's inventory buttons show: whether it carries a pair, its dual stance is on, and the any-weapon pair's state.</summary>
/// <param name="AnyCandidate">It carries two blunt weapons or hackers (or one with a katana or sabre) that the second button pairs.</param>
readonly record struct ButtonState(bool Pair, bool On, bool AnyCandidate, bool AnyOn);

/// <summary>
/// The original's two buttons on the back weapon slot of the inventory (its <c>InventoryGUI::refreshSection</c> hook, README "How to use it"),
/// player characters only, in the <c>back</c> cell's top right corner, B x B pixels (<c>[UI] button_size</c>, 12 to 64, else 22), each with
/// the original's picture inset 2 px. The toggle (at the right edge) shows while the character carries a pair or has its dual stance off:
/// <c>Nitoryu_two_blades.png</c> on, <c>Nitoryu_one_blade.png</c> off. The any-weapon button (<c>[UI] any_weapon_button</c>, 2 px left of it)
/// shows while its flag is on or the character carries a blunt or hacker pair: <c>Nitoryu_any_weapon.png</c> / <c>_any_weapon_off.png</c>.
/// <c>[UI] toggle_button=0</c> hides both; <c>[UI] button_tips</c> gives each its hint. A click queues the order (the picture swaps at once);
/// the serial update says the speech line. Display and input only.
/// </summary>
sealed class InventoryButtons(NitoryuSession session, string folder) : IUiExtension
{
    static readonly string[] Screens = ["inventory"];

    public static readonly ConcurrentDictionary<CharacterId, ButtonState> States = new();

    /// <summary>The state a click asked for, shown until the serial update reports it.</summary>
    readonly ConcurrentDictionary<CharacterId, ButtonState> _asked = new();

    readonly Dictionary<string, string> _images = [];
    string _button = "", _press = "", _pressAny = "";
    UiScreenContext? _last;

    public string Id => "dxseba.nitoryu.buttons";

    public void Register(UiRegistration registration)
    {
        _button = registration.RegisterStyle("button", new() { Skin = "Kenshi_Button1Skin", TextAlign = "Center" });
        _press = registration.RegisterAction("toggle", a => Press(a, any: false));
        _pressAny = registration.RegisterAction("any", a => Press(a, any: true));
        foreach (string screen in Screens) registration.AddScreenControls(screen, UiScreens.ItemCells, UiAnchorPlacement.Inside, Build);
    }

    UiNode? Build(UiScreenContext context)
    {
        var config = session.Config;
        if (!config.ToggleButton || context.Item is not { Item.Section: "back" } || context.Character is not { IsPlayer: true } c) return null;
        if (Shown(c.Id) is not { } state) return null;

        _last = context;
        int b = config.ButtonSize is >= 12 and <= 64 ? config.ButtonSize : 22;
        float w = context.Anchor.Width;
        string who = c.Id.Slot.ToString(CultureInfo.InvariantCulture) + "." + c.Id.Generation.ToString(CultureInfo.InvariantCulture);
        var root = new UiNode("nitoryu-buttons") { Pickable = false };
        if (state.Pair || !state.On)
        {
            string tip = session.Text["tip.stance_button", StanceTip];
            root.Children.Add(Button("nitoryu-dual", _press, who, state.On ? "Nitoryu_two_blades.png" : "Nitoryu_one_blade.png", tip, b, w - b));
        }

        if (config.AnyWeaponButton && (state.AnyOn || state.AnyCandidate))
        {
            string image = state.AnyOn ? "Nitoryu_any_weapon.png" : "Nitoryu_any_weapon_off.png";
            string tip = session.Text["tip.any_weapon_button", AnyTip];
            root.Children.Add(Button("nitoryu-any", _pressAny, who, image, tip, b, w - 2 - 2 * b));
        }

        return root;
    }

    const string StanceTip = "Two blades\nOn: the character fights with both carried weapons."
        + "\nOff: with one, as in vanilla. Saved with the character.";

    const string AnyTip = "Any weapon\nLets this character pair blunt weapons and hackers."
        + "\nThey have no moves of their own. Saved with the character."
        + "\nOther weapon types are not supported:\nheavy weapons, polearms and bows are two-handed.";

    /// <summary>The character's state, a click's asked state first until the serial update shows it.</summary>
    ButtonState? Shown(CharacterId id)
    {
        if (!States.TryGetValue(id, out var state)) return null;
        if (!_asked.TryGetValue(id, out var asked)) return state;
        if (asked.On != state.On || asked.AnyOn != state.AnyOn) return asked;

        _asked.TryRemove(id, out _);
        return state;
    }

    UiNode Button(string id, string action, string who, string image, string tip, float b, float left)
    {
        bool tips = session.Config.ButtonTips;
        var button = new UiNode(id, UiNodeKind.Button)
        {
            Placement = new UiPlacement(b, b, Left: left, Top: 0),
            Style = _button,
            Action = action,
            Argument = who,
            Tooltip = tips ? tip : "",
        };
        if (Image(image) is { } path)
        {
            var place = new UiPlacement(b - 4, b - 4, Left: 2, Top: 2);
            var icon = new UiNode(id + "-icon", UiNodeKind.Image) { Placement = place, Image = path, Pickable = false, Tooltip = button.Tooltip };
            button.Children.Add(icon);
        }

        return button;
    }

    /// <summary>The full path of one of the original's pictures (looked up once); null when it is not found.</summary>
    string? Image(string name)
    {
        if (_images.TryGetValue(name, out var path)) return path.Length > 0 ? path : null;

        path = OriginalFiles.Find(folder, name, session.Log) ?? "";
        _images[name] = path;
        return path.Length > 0 ? path : null;
    }

    void Press(UiActionContext action, bool any)
    {
        if (_last is not { } context || Who(action.Argument) is not { } id || !States.TryGetValue(id, out var state)) return;

        long tick = context.Tick;
        var shown = Shown(id) ?? state;
        _asked[id] = any ? shown with { AnyOn = !shown.AnyOn } : shown with { On = !shown.On };
        SimCommand order = any ? new ToggleAnyWeaponOrder(id) { Tick = tick } : new ToggleDualOrder([id]) { Tick = tick };
        context.Enqueue(order);
    }

    static CharacterId? Who(string argument)
    {
        string[] parts = argument.Split('.');
        if (parts.Length != 2) return null;
        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot)) return null;
        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int generation)) return null;

        return new CharacterId(slot, generation);
    }
}

/// <summary>The character fights with its blunt weapons or hackers as a pair, or stops (the original's second button).</summary>
public sealed record ToggleAnyWeaponOrder(CharacterId Character) : SimCommand;
