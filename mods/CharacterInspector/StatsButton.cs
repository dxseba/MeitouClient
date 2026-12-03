using System.Globalization;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Meitou.CharacterInspector;

/// <summary>
/// The STATS button under LIMBS in a character's inventory window (the original's <c>InventoryStatsButton.cpp</c>): 4 px below LIMBS, as wide
/// and as high. When STATS at LIMBS's height would not fit above the next widget below (<c>lbWeapon1</c>), or LIMBS is taller than the short
/// height or than OPEN BAG, LIMBS is packed: moved to 4 px under OPEN BAG with its left and width, at the short height (LIMBS's, at most OPEN
/// BAG's and 28 px, at most half the room left down to the next widget, at least 12 px), and STATS under it.
/// </summary>
sealed class StatsButton(CiSettings settings, InspectorWindow window, Func<string, string> tr) : IUiExtension
{
    /// <summary>
    /// The gap between the buttons, the tallest short height and the least, pixels.
    /// </summary>
    const float Gap = 4, MaxShortHeight = 28, MinShortHeight = 12;

    /// <summary>
    /// The button's font (LIMBS's template's).
    /// </summary>
    const string Font = "Kenshi_PaintedTextFont_Medium";

    /// <summary>
    /// The frame and window (its character) the widgets below were seen for: they count only for the same arrangement.
    /// </summary>
    (UiFrameContext? Frame, CharacterId Character) _seenFor;

    /// <summary>
    /// OPEN BAG's and the next widget's rectangles in that arrangement, if seen.
    /// </summary>
    UiRect? _bag, _below;

    /// <summary>
    /// The registered style and action.
    /// </summary>
    string _style = "", _press = "";

    /// <summary>
    /// The extension's id.
    /// </summary>
    public string Id => "dxseba.characterinspector.stats";

    /// <summary>
    /// Registers the button, LIMBS's packing and the two widgets it is measured against (overrides run in registration order, so OPEN BAG and
    /// the next widget are seen before LIMBS in each arrangement).
    /// </summary>
    public void Register(UiRegistration registration)
    {
        _style = registration.RegisterStyle("stats", new() { Skin = "Kenshi_Button1Skin", FontName = Font, TextAlign = "Center" });
        _press = registration.RegisterAction("stats", Press);
        registration.AddScreenOverrides("inventory", "OpenBagButton", c => See(c, bag: true));
        registration.AddScreenOverrides("inventory", "lbWeapon1", c => See(c, bag: false));
        registration.AddScreenOverrides("inventory", "LimbsButton", Pack);
        registration.AddScreenControls("inventory", "LimbsButton", UiAnchorPlacement.Below, Build);
    }

    /// <summary>
    /// Whether the button shows in this window: enabled, the inventory button on, and a character's window.
    /// </summary>
    bool Shows(UiScreenContext context) => settings.Enabled && settings.InventoryButton && context.Character is not null;

    /// <summary>
    /// Keeps OPEN BAG's or the next widget's rectangle for this arrangement; changes nothing.
    /// </summary>
    UiWidgetOverride? See(UiScreenContext context, bool bag)
    {
        if (!Shows(context))
        {
            return null;
        }

        var key = (context.Frame, context.Character!.Id);
        if (_seenFor != key)
        {
            _seenFor = key;
            _bag = null;
            _below = null;
        }

        if (bag)
        {
            _bag = context.Anchor;
        }
        else
        {
            _below = context.Anchor;
        }

        return null;
    }

    /// <summary>
    /// LIMBS packed when STATS would not fit, else left as it is.
    /// </summary>
    UiWidgetOverride? Pack(UiScreenContext context)
    {
        if (!Shows(context))
        {
            return null;
        }

        bool same = _seenFor == (context.Frame, context.Character!.Id);
        UiRect? bag = same ? _bag : null, below = same ? _below : null;
        var limbs = context.Anchor;
        float shortHeight = ShortHeight(limbs, bag, below);
        if (!NeedsPacking(limbs, bag, below, shortHeight))
        {
            return null;
        }

        var packed = bag is { } b
            ? new UiRect(b.X, b.Y + b.Height + Gap, b.Width, shortHeight)
            : limbs with { Height = shortHeight };
        return new UiWidgetOverride { Bounds = packed };
    }

    /// <summary>
    /// The short height: LIMBS's, no taller than OPEN BAG or <see cref="MaxShortHeight"/>, at most half the room from OPEN BAG (or LIMBS) down
    /// to the next widget less the gaps, at least <see cref="MinShortHeight"/>.
    /// </summary>
    static float ShortHeight(UiRect limbs, UiRect? bag, UiRect? below)
    {
        float height = limbs.Height;
        if (bag is { Height: > 0 } b && b.Height < height)
        {
            height = b.Height;
        }

        height = Math.Min(height, MaxShortHeight);
        if (below is { } next)
        {
            float top = bag is { } open ? open.Y + open.Height + Gap : limbs.Y;
            float room = next.Y - top - Gap;
            height = Math.Min(height, MathF.Floor((room - Gap) / 2));
        }

        return Math.Max(height, MinShortHeight);
    }

    /// <summary>
    /// Whether LIMBS must be packed: taller than the short height or than OPEN BAG (by over 2 px), or STATS at its height would reach the
    /// next widget.
    /// </summary>
    static bool NeedsPacking(UiRect limbs, UiRect? bag, UiRect? below, float shortHeight)
    {
        if (limbs.Height > shortHeight + 2 || bag is { } b && limbs.Height > b.Height + 2)
        {
            return true;
        }

        return below is { } next && limbs.Y + limbs.Height + Gap + limbs.Height > next.Y;
    }

    /// <summary>
    /// The button, <see cref="Gap"/> under LIMBS (as packed) and of its size.
    /// </summary>
    UiNode? Build(UiScreenContext context)
    {
        if (!Shows(context))
        {
            return null;
        }

        var character = context.Character!.Id;
        string caption = tr("STATS");
        var root = new UiNode("ci-stats-root") { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(new UiNode("ci-stats", UiNodeKind.Button)
        {
            Placement = new(UiLength.Fill, context.Anchor.Height, Top: Gap), Text = caption, Style = _style, Action = _press,
            Argument = string.Create(CultureInfo.InvariantCulture, $"{character.Slot}:{character.Generation}"),
            TextScale = CaptionScale(context, caption),
        });
        return root;
    }

    /// <summary>
    /// The caption's scale so it fits the button's height (1 at most, 0.5 at least; null when the host measures no text).
    /// </summary>
    static float? CaptionScale(UiScreenContext context, string caption)
    {
        var size = context.Frame.Measure(caption, Font);
        if (size.Y <= 0)
        {
            return null;
        }

        return Math.Clamp(context.Anchor.Height / size.Y, 0.5f, 1);
    }

    /// <summary>
    /// STATS pressed: opens or shuts the inspector on the window's character.
    /// </summary>
    void Press(UiActionContext press)
    {
        string[] parts = press.Argument.Split(':');
        if (parts.Length == 2
            && int.TryParse(parts[0], CultureInfo.InvariantCulture, out int slot)
            && int.TryParse(parts[1], CultureInfo.InvariantCulture, out int generation))
        {
            window.Toggle(new CharacterId(slot, generation));
        }
    }
}
