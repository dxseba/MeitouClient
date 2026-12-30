using System.Numerics;
using Meitou.Game.Ui;

namespace Meitou.Mercenarie;

/// <summary>The window's frame (README "Contract board"): its skin, the header with the emblem, the titles, the page tabs and the close button.</summary>
sealed partial class GuildWindow
{
    /// <summary>The emblem's region in the plate texture (the design's header image).</summary>
    static readonly Vector4 Emblem = new(48, 52, 76, 94);

    const string Plate = "MercenarieNegotiationPlate74.png";

    UiNode Build(UiFrameContext frame, Styles st, Actions act)
    {
        if (!s_open || s_page != 0 || !settings.ConfirmAccept) _pendingOffer = null;
        if (!s_open) return new UiNode("merc-hidden") { Visible = false };

        var d = Design.For(frame.Viewport);
        float w = d.Px(Design.Width), h = d.Px(Design.Height);
        var window = new UiNode("merc-guild")
        {
            Placement = new(w, h, Left: frame.Viewport.X + (frame.Viewport.Width - w) / 2, Top: frame.Viewport.Y + (frame.Viewport.Height - h) / 2),
            Style = _art is null ? st.Plain : "",
        };
        _art?.Paint(window, "Board77Frame", w, h);
        Header(window, d, st, act);
        Page(window, GuildSystem.Current, d, st, act);

        var root = new UiNode("merc-root") { Placement = UiPlacement.Fill, Pickable = false, Layer = UiOverlayLayer.Popup };
        root.Children.Add(window);
        return root;
    }

    void Header(UiNode window, Design d, Styles st, Actions act)
    {
        window.Children.Add(Panel("merc-head", d, 8, 8, 1520, 82, "Board77Panel", st));
        window.Children.Add(Rule("merc-head-rule", d, 8, 89, 1520, 1, st));
        window.Children.Add(Rule("merc-head-bar", d, 424, 16, 1, 62, st));
        if (_art is not null)
        {
            window.Children.Add(new UiNode("merc-emblem", UiNodeKind.Image)
            {
                Placement = d.At(14, 5, 62, 77), Image = _art.Path(Plate), ImageCrop = UiImageCrop.Pixels(Emblem.X, Emblem.Y, Emblem.Z, Emblem.W),
            });
        }

        window.Children.Add(Capitals("merc-brand", "T H E   M E R C E N A R I E", d, 92, 26, 316, 32, 20, st));
        window.Children.Add(Capitals("merc-title", PageTitle(), d, 460, 7, 720, 60, 44, st));
        window.Children.Add(Text("merc-sub", _texts["board.design.subtitle", "COMMAND POST"], d, 464, 61, 900, 28, 17, Gold, st.Left));
        for (int i = 0; i < Pages.Length; i++)
        {
            string caption = context.Tr(Pages[i]);
            var colour = i == s_page ? Gold : Dim;
            window.Children.Add(Press($"merc-page{i}", d, 950 + 126 * i, 26, 120, 40, caption, 15, colour, act.Page, i.ToString(), true, st));
        }

        window.Children.Add(Press("merc-close", d, 1460, 14, 44, 46, "X", 22, Gold, act.Close, "", true, st));
    }

    string PageTitle() => s_page == 0 ? _texts["board.design.title", "Contract board"] : context.Tr(Pages[s_page]);

    void Page(UiNode window, GuildView? view, Design d, Styles st, Actions act)
    {
        if (view is null) return;

        switch (s_page)
        {
            case 0: Board(window, view, d, st, act); break;
            case 1: ActivePage(window, view, d, st, act); break;
            case 2: HistoryPage(window, view, d, st); break;
            default: GuildPage(window, view, d, st, act); break;
        }
    }

    #region Drawing helpers

    /// <summary>A panel in the original's skin <paramref name="skin"/> (plain without the original's art), in design units.</summary>
    UiNode Panel(string id, Design d, float x, float y, float w, float h, string skin, Styles st, bool pickable = false)
    {
        var node = new UiNode(id) { Placement = d.At(x, y, w, h), Style = _art is null ? st.Plain : "", Pickable = pickable };
        _art?.Paint(node, skin, d.Px(w), d.Px(h));
        return node;
    }

    static UiNode Text(string id, string text, Design d, float x, float y, float w, float h, float font, Vector4 colour, string style) =>
        new(id, UiNodeKind.Label) { Placement = d.At(x, y, w, h), Text = text, Style = style, TextScale = d.Text(font), TextColour = colour };

    /// <summary>A text in the game's painted capitals (the brand and the title).</summary>
    static UiNode Capitals(string id, string text, Design d, float x, float y, float w, float h, float font, Styles st) =>
        new(id, UiNodeKind.Label) { Placement = d.At(x, y, w, h), Text = text, Style = st.Title, TextScale = d.Capital(font), TextColour = Cream };

    static UiNode Rule(string id, Design d, float x, float y, float w, float h, Styles st) =>
        new(id) { Placement = new(Math.Max(1, d.Px(w)), Math.Max(1, d.Px(h)), Left: d.Px(x), Top: d.Px(y)), Style = st.Rule, Pickable = false };

    /// <summary>A button in the original's <c>Board77Card</c> skin with a centred caption.</summary>
    UiNode Press(string id, Design d, float x, float y, float w, float h, string caption, float font, Vector4 colour, string action,
        string argument, bool enabled, Styles st, string skin = "Board77Card")
    {
        var button = new UiNode(id, UiNodeKind.Button)
        {
            Placement = d.At(x, y, w, h), Style = st.Press, Action = action, Argument = argument, Enabled = enabled,
        };
        _art?.Paint(button, skin, d.Px(w), d.Px(h));
        button.Children.Add(new UiNode(id + "-t", UiNodeKind.Label)
        {
            Placement = UiPlacement.Fill, Text = caption, Style = st.Centre, TextScale = d.Text(font), TextColour = enabled ? colour : Dim,
        });
        return button;
    }

    /// <summary>The four rules round a box of <paramref name="w"/> by <paramref name="h"/> design units, <paramref name="t"/> thick.</summary>
    static void Outline(UiNode node, string id, Design d, float w, float h, float t, string style)
    {
        (float X, float Y, float W, float H)[] sides = [(0, 0, w, t), (0, h - t, w, t), (0, 0, t, h), (w - t, 0, t, h)];
        for (int i = 0; i < sides.Length; i++)
        {
            var (x, y, sw, sh) = sides[i];
            node.Children.Add(new UiNode($"{id}-o{i}")
            {
                Placement = new(Math.Max(1, d.Px(sw)), Math.Max(1, d.Px(sh)), Left: d.Px(x), Top: d.Px(y)), Style = style, Pickable = false,
            });
        }
    }

    #endregion
}
