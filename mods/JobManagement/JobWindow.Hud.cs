using Meitou.Game.Ui;

namespace Meitou.JobManagement;

/// <summary>
/// The JM button on the HUD (README "Window"): a screen control just above the time panel (<c>TimeMoneyPanel</c>), at its right end, sized
/// from the panel's height so it follows the HUD's place and scale on any screen. Without that widget (an interface mod's layout) there is no
/// button; the key still opens the window.
/// </summary>
public sealed partial class JobWindow
{
    /// <summary>The HUD widget the button sits on.</summary>
    const string HudAnchor = "TimeMoneyPanel";

    /// <summary>The button's height as a share of the panel's, its width per unit of height (the original's 40 x 26), and the gap below it.</summary>
    const float HeightShare = 0.6f, Aspect = 40f / 26, Gap = 2;

    void RegisterHudButton(UiRegistration registration) =>
        registration.AddScreenControls(UiScreens.Hud, HudAnchor, UiAnchorPlacement.Above, HudButton);

    /// <summary>The button, laid out in a rectangle of the panel's size just above it; null while the mod or the button is off.</summary>
    UiNode? HudButton(UiScreenContext context)
    {
        if (!settings.Enabled || !settings.ShowButton) return null;

        float height = MathF.Max(18, MathF.Round(context.Anchor.Height * HeightShare)), width = MathF.Round(height * Aspect);
        var toggle = new UiNode("jm-toggle", UiNodeKind.Button)
        {
            Placement = new(width, height, Right: 0, Bottom: Gap), Text = icons.Hud is null ? "JM" : "",
            Style = _open ? _styles!.Selected : _styles!.Button, Action = _clickAction, Argument = ToggleKey,
        };
        if (icons.Hud is { } hud)
        {
            float side = MathF.Round(height * 0.85f);
            var placement = new UiPlacement(side, side, Left: (width - side) / 2, Top: (height - side) / 2);
            toggle.Children.Add(new UiNode("jm-toggleicon", UiNodeKind.Image) { Placement = placement, Image = hud, Pickable = false });
        }

        var root = new UiNode("jm-hud") { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(toggle);
        return root;
    }
}
