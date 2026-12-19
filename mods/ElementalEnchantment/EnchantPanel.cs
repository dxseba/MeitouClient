using System.Globalization;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Meitou.ElementalEnchantment;

/// <summary>The registered styles and actions the panel's nodes use.</summary>
sealed record PanelKeys(
    string Header, string Title, string Close, string Body, string Inner, string Ink, string BarBack, string BarFill, string BarText,
    string Button, string Chosen, string CloseAction, string DragAction, string TabAction, string RowAction);

/// <summary>
/// The original's ENCHANTMENT panel (README "Window"), 530 by 494 at panel scale 1, every part at the original's place: the header with
/// its title and close button, the next unlocks, the level and its bar, the figure, the ward's name, the aptitude pentagon with each
/// vertex's percentage, the resonance, the MAIN and SUB tabs and element rows, the summary, the viewed slot's two effect lines, the
/// resonance hint and its bonus lines. Font sizes follow the original's kinds: small text 0.85, buttons 0.75 and labels 0.7 of the font.
/// </summary>
sealed class EnchantPanel(EnchantSettings settings, OriginalArt art, PanelKeys keys)
{
    public const float Width = 530, Height = 494;

    const float Small = 0.85f, Tab = 0.75f, Label = 0.7f;

    /// <summary>Where each vertex's percentage sits, in <see cref="RadarArt.Order"/>.</summary>
    static readonly (float X, float Y)[] RadarLabels = [(372, 56), (430, 77), (430, 208), (285, 208), (260, 77)];

    /// <summary>The element rows' order, left to right.</summary>
    static readonly Element[] RowOrder = [Element.Fire, Element.Lightning, Element.Wind, Element.Water, Element.Ice, Element.None];

    float _s = 1;

    /// <summary>The panel scale setting (0.8 to 2).</summary>
    public float Scale => Math.Clamp(settings.UiScale, 0.8f, 2);

    /// <summary>
    /// The panel of <paramref name="id"/> placed at <paramref name="left"/>, <paramref name="top"/>; <paramref name="place"/> names it in
    /// the close action. <paramref name="subView"/> shows the secondary's effect (from level 50).
    /// </summary>
    public UiNode Build(CharacterId id, EnchantView view, bool subView, float left, float top, string place)
    {
        _s = Scale;
        bool sub = subView && view.Level >= Elements.SecondaryLevel;
        var root = new UiNode("ee-" + place) { Placement = new(Width * _s, Height * _s, Left: left, Top: top) };
        root.Children.Add(Header(place));

        var body = Box("ee-body", 0, 38, Width, 456, keys.Body);
        body.Children.Add(Box("ee-inner", 8, 4, 514, 446, keys.Inner));
        Progress(body, view);
        Pictures(body, view);
        Choices(body, id, view, sub);
        Effects(body, view, sub);
        root.Children.Add(body);
        return root;
    }

    /// <summary>The header: dragging it moves the panel; its close button.</summary>
    UiNode Header(string place)
    {
        var header = new UiNode("ee-header")
        {
            Placement = At(0, 0, Width, 38), Style = keys.Header, Pointer = UiPointerEvents.Drag, Action = keys.DragAction,
        };
        header.Children.Add(Text("ee-title", "ELEMENTAL ENCHANTMENT", 18, 5, 440, 28, keys.Title, 1));
        header.Children.Add(new UiNode("ee-close", UiNodeKind.Button)
        {
            Placement = At(488, 4, 31, 32), Style = keys.Close, Action = keys.CloseAction, Argument = place,
        });
        return header;
    }

    /// <summary>The next unlocks, the level, its bar with the label and percent.</summary>
    void Progress(UiNode body, EnchantView view)
    {
        body.Children.Add(Text("ee-rank", view.Able ? EnchantTexts.Rank(view.Level) : "", 20, 12, 490, 18, keys.Ink, Label));
        body.Children.Add(Text("ee-level", view.Able ? EnchantTexts.Level(view.Level) : "", 20, 36, 175, 20, keys.Ink, 1));

        int p = EnchantTexts.Bar(view.Main, view.Level, view.Xp);
        var back = Box("ee-bar", 200, 40, 300, 14, keys.BarBack);
        if (p > 0) back.Children.Add(Box("ee-fill", 0, 0, 300 * p / 100f, 14, keys.BarFill));
        body.Children.Add(back);
        body.Children.Add(Text("ee-bar-label", EnchantTexts.BarLabel(view.Level), 206, 38, 180, 18, keys.BarText, 1));
        body.Children.Add(Text("ee-bar-pct", $"{p}%", 450, 38, 50, 18, keys.BarText, 1));
    }

    /// <summary>The figure with the ward's name under it, the pentagon with each vertex's percentage, and the resonance status.</summary>
    void Pictures(UiNode body, EnchantView view)
    {
        var e = view.Enchant;
        body.Children.Add(Picture("ee-figure", art.Figure(view.Main, e.Second, view.Ward), 32, 56, 185));
        body.Children.Add(Text("ee-ward", view.Ward == Element.None ? "" : EnchantTexts.Name(view.Ward), 20, 202, 220, 18, keys.Ink, Small));

        int[] aptitudes = Aptitudes(view);
        body.Children.Add(Picture("ee-radar", art.Radar(aptitudes, view.Main), 310, 58, 155));
        for (int v = 0; v < aptitudes.Length; v++)
        {
            string name = art.Icons is null ? EnchantTexts.Name(RadarArt.Order[v]) + " " : "";
            var (x, y) = RadarLabels[v];
            body.Children.Add(Text($"ee-apt{v}", $"{name}{aptitudes[v]}%", x, y, 90, 22, keys.Ink, Label));
        }

        body.Children.Add(Text("ee-resonance", view.Able ? Status(e) : "", 215, 225, 305, 19, keys.Ink, Small));
    }

    /// <summary>The MAIN and SUB tabs and their element rows (the SUB ones from level 50), the chosen ones marked.</summary>
    void Choices(UiNode body, CharacterId id, EnchantView view, bool subView)
    {
        bool open = view.Level >= Elements.SecondaryLevel;
        body.Children.Add(TabButton("ee-tab-main", Translations.T("MAIN"), 20, 250, !subView, Arg(id, "main", "")));
        body.Children.Add(TabButton("ee-tab-sub", EnchantTexts.SubTab(view.Level), 20, 278, subView, Arg(id, "sub", "")));
        for (int i = 0; i < RowOrder.Length; i++)
        {
            var e = RowOrder[i];
            float x = 105 + 68 * i;
            body.Children.Add(Choice($"ee-main-{e}", e, x, 250, view.Main == e, Arg(id, "main", Number(e))));
            body.Children.Add(Choice($"ee-sub-{e}", e, x, 278, open && view.Second == e, Arg(id, "sub", Number(e))));
        }
    }

    /// <summary>The summary, the viewed slot's two effect lines, the resonance hint and the bonus lines.</summary>
    void Effects(UiNode body, EnchantView view, bool subView)
    {
        var e = view.Enchant;
        var (first, second) = view.Able
            ? EnchantTexts.Effect(subView ? e.Second : view.Main, view.Main, e.Second, view.Level, subView, settings.Strength)
            : (Translations.T("No elemental ability"), "");
        body.Children.Add(Text("ee-summary", EnchantTexts.Summary(view.Main, e.Second, view.Level), 20, 309, 490, 20, keys.Ink, 1));
        body.Children.Add(Text("ee-effect1", first, 20, 329, 490, 20, keys.Ink, 1));
        body.Children.Add(Text("ee-effect2", second, 20, 349, 490, 20, keys.Ink, 1));

        string hint = view.Able ? Translations.T("Resonance: use different elements in all three slots") : "";
        body.Children.Add(Text("ee-hint", hint, 20, 371, 490, 19, keys.Ink, Small));

        float r = settings.Strength * settings.Resonance;
        string[] bonuses = view.Able && e.Resonant ? [.. EnchantTexts.Bonuses(view.Main, e.Second, view.Ward, r)] : [];
        for (int j = 0; j < 3; j++)
        {
            body.Children.Add(Text($"ee-bonus{j}", j < bonuses.Length ? bonuses[j] : "", 20, 394 + 17 * j, 490, 17, keys.Ink, Small));
        }
    }

    /// <summary>"3-Element Resonance" with three different elements, "off" with the setting at 0, else nothing.</summary>
    string Status(Enchant e)
    {
        if (!e.Resonant) return "";

        return Translations.T(settings.Strength * settings.Resonance > 0 ? "3-Element Resonance" : "Resonance: off (MCM setting)");
    }

    int[] Aptitudes(EnchantView view)
    {
        var profile = new Profile { Favoured = view.Favoured, Rare = view.Rare };
        return [.. RadarArt.Order.Select(e => settings.FlatAptitude ? 100 : profile.Aptitude(e))];
    }

    UiNode TabButton(string id, string text, float x, float y, bool chosen, string argument) =>
        new(id, UiNodeKind.Button)
        {
            Placement = At(x, y, 80, 24), Text = text, Style = chosen ? keys.Chosen : keys.Button, Action = keys.TabAction, Argument = argument,
            TextScale = _s * Tab,
        };

    UiNode Choice(string id, Element e, float x, float y, bool chosen, string argument) =>
        new(id, UiNodeKind.Button)
        {
            Placement = At(x, y, 62, 24), Text = EnchantTexts.Name(e), Style = chosen ? keys.Chosen : keys.Button, Action = keys.RowAction,
            Argument = argument, TextScale = _s * Tab,
        };

    UiNode Text(string id, string text, float x, float y, float w, float h, string style, float size) =>
        new(id, UiNodeKind.Label) { Placement = At(x, y, w, h), Text = text, Style = style, TextScale = _s * size };

    UiNode Box(string id, float x, float y, float w, float h, string style) => new(id) { Placement = At(x, y, w, h), Style = style, Pickable = false };

    UiNode Picture(string id, string file, float x, float y, float size) =>
        new(id, UiNodeKind.Image) { Placement = At(x, y, size, size), Image = file, Pickable = false };

    UiPlacement At(float x, float y, float w, float h) => new(w * _s, h * _s, Left: x * _s, Top: y * _s);

    /// <summary>An action's argument: the character, the slot and the element (empty for a tab).</summary>
    public static string Arg(CharacterId id, string slot, string element) => $"{id.Slot}.{id.Generation}.{slot}.{element}";

    /// <summary>The character, the slot and the element of an argument (element null for a tab).</summary>
    public static (CharacterId Id, bool Sub, Element? Element)? Parse(string argument)
    {
        string[] parts = argument.Split('.');
        if (parts.Length != 4 || !int.TryParse(parts[0], CultureInfo.InvariantCulture, out int slot)
            || !int.TryParse(parts[1], CultureInfo.InvariantCulture, out int generation)) return null;

        Element? element = byte.TryParse(parts[3], CultureInfo.InvariantCulture, out byte e) && e <= (byte)Element.Ice ? (Element)e : null;
        return (new CharacterId(slot, generation), parts[2] == "sub", element);
    }

    static string Number(Element e) => ((byte)e).ToString(CultureInfo.InvariantCulture);
}
