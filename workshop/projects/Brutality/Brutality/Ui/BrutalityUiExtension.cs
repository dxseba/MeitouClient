using Meitou.Game.Ui;
using System.Numerics;
using System.Text.Json;

namespace Meitou.Brutality.Ui;

/// <summary>Presentation-only preferences; changing them never changes combat or progression.</summary>
public sealed class BrutalityUiPreferences
{
    sealed record Saved(bool ShowPartLabels = true, bool ShowSkill = true);
    readonly string? path;
    Func<bool>? partLabelsSetting;

    /// <summary>The body-part names with Alt: the bound mod setting when there is one, else the saved preference.</summary>
    public bool ShowPartLabels { get => partLabelsSetting?.Invoke() ?? savedPartLabels; private set => savedPartLabels = value; }
    bool savedPartLabels = true;

    /// <summary>The preference saved before the mod setting existed (its default).</summary>
    public bool SavedPartLabels => savedPartLabels;

    /// <summary>Reads the body-part names from a mod setting from now on; the panel then no longer toggles them.</summary>
    public void BindPartLabels(Func<bool> setting) => partLabelsSetting = setting;

    public bool PartLabelsBound => partLabelsSetting is not null;
    public bool ShowSkill { get; private set; } = true;
    public BrutalityUiPreferences(string? folder = null)
    {
        if (folder is null) return;
        path = Path.Combine(folder, "brutality-ui.json");
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length <= 65536
                && JsonSerializer.Deserialize<Saved>(File.ReadAllText(path)) is { } saved)
                (ShowPartLabels, ShowSkill) = (saved.ShowPartLabels, saved.ShowSkill);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        { Console.Error.WriteLine($"Brutality preferences: {error.Message}"); }
    }
    public void ToggleLabels() { ShowPartLabels = !ShowPartLabels; Save(); }
    public void ToggleSkill() { ShowSkill = !ShowSkill; Save(); }
    void Save()
    {
        if (path is null) return;
        try { File.WriteAllText(path, JsonSerializer.Serialize(new Saved(savedPartLabels, ShowSkill), new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Console.Error.WriteLine($"Brutality preferences: {error.Message}"); }
    }
}

/// <summary>
/// Native UI contribution using read-only bindings supplied by the host adapter: a Kenshi-skinned button at the top right that opens a
/// floating panel. <paramref name="shown"/> hides both (the mod setting); null keeps them shown.
/// </summary>
public sealed class BrutalityUiExtension(BrutalityUiPreferences? preferences = null, Func<bool>? shown = null) : IUiExtension
{
    public const string ExtensionId = "dxseba.brutality.ui";
    public string Id => ExtensionId;

    // Kenshi's own HUD look: the skins, fonts and ink of the native buttons, floating panels and context menu.
    const string ButtonSkin = "Kenshi_Button1Skin", PanelSkin = "Kenshi_FloatingPanelSkin";
    const string PaintedFont = "Kenshi_PaintedTextFont_Medium", StandardFont = "Kenshi_StandardFont_Medium";
    static readonly Vector4 Ink = new(.86f, .82f, .71f, 1), Dim = new(.66f, .62f, .53f, 1), PanelFill = new(.10f, .09f, .08f, .94f);
    const float Margin = 8, Top = 44, Rows = 8, RowHeight = 22, ButtonGap = 4;

    readonly BrutalityUiPreferences options = preferences ?? BrutalityUiAdapter.Preferences;
    bool open;
    Styles styles = null!;
    Actions actions = null!;

    sealed record Styles(string Panel, string Title, string Text, string Note, string Button);
    sealed record Actions(string Toggle, string Labels, string Skill);

    public void Register(UiRegistration registration)
    {
        styles = RegisterStyles(registration);
        actions = new(registration.RegisterAction("toggle", _ => open = !open),
            registration.RegisterAction("labels", _ => options.ToggleLabels()),
            registration.RegisterAction("skill", _ => options.ToggleSkill()));
        registration.Contribute(UiSlots.Overlay, Build, order: 30);
    }

    static Styles RegisterStyles(UiRegistration registration) => new(
        registration.RegisterStyle("panel", new() { Skin = PanelSkin, Background = PanelFill, Text = Ink }),
        registration.RegisterStyle("title", new() { Text = Ink, FontName = PaintedFont, TextAlign = "Center" }),
        registration.RegisterStyle("text", new() { Text = Ink, FontName = StandardFont, TextPadding = new(4, 0, 4, 0) }),
        registration.RegisterStyle("note", new() { Text = Dim, FontName = StandardFont, TextPadding = new(4, 0, 4, 0) }),
        registration.RegisterStyle("button", new() { Skin = ButtonSkin, Text = Ink, FontName = PaintedFont, TextAlign = "Center" }));

    UiNode Build(UiFrameContext frame)
    {
        if (frame.Text("brutality.available") != "1" || shown?.Invoke() == false) return new("brutality-hidden") { Visible = false };

        // The native buttons' proportions: a tenth of the screen wide and 3 % high, kept readable on small windows.
        var screen = frame.Viewport;
        float buttonWidth = Math.Clamp(screen.Width * .1f, 150, 240), buttonHeight = Math.Max(26, screen.Height * .03f);
        var root = new UiNode("brutality-ui") { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(new("brutality-toggle", UiNodeKind.Button)
        {
            Placement = new(buttonWidth, buttonHeight, Right: Margin, Top: Top), Text = Caption(frame).ToUpperInvariant(), Action = actions.Toggle,
            Style = styles.Button,
        });
        if (open) root.Children.Add(Details(frame, Math.Min(360, screen.Width - 2 * Margin), Top + buttonHeight + ButtonGap, buttonHeight));
        return root;
    }

    string Caption(UiFrameContext frame) => options.ShowSkill ? frame.Text("brutality.caption", "Brutality") : "Gore";

    UiNode Details(UiFrameContext frame, float width, float top, float buttonHeight)
    {
        int toggles = options.PartLabelsBound ? 1 : 2;
        float height = 12 + 30 + Rows * (RowHeight + 2) + toggles * (buttonHeight + 4);
        var body = new UiNode("brutality-details")
        { Placement = new(width, height, Right: Margin, Top: top), Style = styles.Panel, Flow = UiFlow.Column, Padding = 6, Gap = 2 };
        body.Children.Add(new("brutality-heading", UiNodeKind.Label) { Placement = new(UiLength.Fill, 30), Text = "BRUTALITY", Style = styles.Title });
        Line(body, "brutality-level", frame.Text("brutality.progress", "Select a character to see their training."), styles.Text);
        Line(body, "brutality-unlock20", "20: Scalp wounds", styles.Text);
        Line(body, "brutality-unlock40", "40: Major head wounds and decapitation", styles.Text);
        Line(body, "brutality-unlock60", "60: Body cleaves", styles.Text);
        Line(body, "brutality-chance", frame.Text("brutality.chance"), styles.Text);
        Line(body, "brutality-training", "Train against capable enemies in melee.", styles.Note);
        Line(body, "brutality-helpless", "Helpless targets grant no experience.", styles.Note);
        Line(body, "brutality-hide", "Hide this button in Settings > Mods > Brutality.", styles.Note);
        if (!options.PartLabelsBound)
            Toggle(body, "brutality-labels", "Body-part names (Alt)", options.ShowPartLabels, actions.Labels, buttonHeight);
        Toggle(body, "brutality-skill", "Skill on the button", options.ShowSkill, actions.Skill, buttonHeight);
        return body;
    }

    static void Line(UiNode body, string id, string text, string style) =>
        body.Children.Add(new(id, UiNodeKind.Label) { Placement = new(UiLength.Fill, RowHeight), Text = text, Style = style });

    void Toggle(UiNode body, string id, string caption, bool on, string action, float height) =>
        body.Children.Add(new(id, UiNodeKind.Button)
        { Placement = new(UiLength.Fill, height + 2), Text = $"{caption}: {(on ? "On" : "Off")}", Action = action, Style = styles.Button });
}
