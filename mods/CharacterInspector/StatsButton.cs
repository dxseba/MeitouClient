using System.Globalization;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Meitou.CharacterInspector;

sealed class StatsButton(CiSettings settings, InspectorWindow window, Func<string, string> tr) : IUiExtension
{
    const string Font = "Kenshi_PaintedTextFont_Medium";
    string _style = "", _press = "";

    /// <summary>
    /// The extension's id.
    /// </summary>
    public string Id => "dxseba.characterinspector.stats";
    public void Register(UiRegistration registration)
    {
        _style = registration.RegisterStyle("stats", new() { Skin = "Kenshi_Button1Skin", FontName = Font, TextAlign = "Center" });
        _press = registration.RegisterAction("stats", Press);
        registration.AddScreenControls("inventory", "Root", UiAnchorPlacement.Below, Build);
    }

    bool Shows(UiScreenContext context) => settings.Enabled && settings.InventoryButton && context.Character is not null;
    UiNode? Build(UiScreenContext context)
    {
        if (!Shows(context))
        {
            return null;
        }

        var character = context.Character!.Id;
        float top = context.Anchor.Y + context.Anchor.Height + 26 > context.Frame.Viewport.Height
            ? -context.Anchor.Height - 26 : 2;
        string caption = tr("STATS");
        var root = new UiNode("ci-stats-root") { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(new UiNode("ci-stats", UiNodeKind.Button)
        {
            Placement = new(64, 24, Top: top, Right: 92), Text = caption, Style = _style, Action = _press,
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

        return Math.Clamp(24 / size.Y, 0.5f, 1);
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
