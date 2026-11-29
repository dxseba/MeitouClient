using System.Numerics;
using Meitou.Game.Ui;

namespace Meitou.Nitoryu;

/// <summary>
/// Where the original puts its mark pictures (S = <c>[Marks] size</c>). Above a head at the projected point (x, y): the icons (flow first, then
/// Mugen) in a row centred on x, S apart by S + 2, their top at y - S - 5, the flow bar (<c>Nitoryu_mark_bar.png</c>, round(S x the flow left)
/// by 3) 2 px under the flow icon; the pips (S / 2 square, at most 10, p + 2 apart, centred) with their bottom at y, or at y - S - 7 over icons.
/// On a portrait W wide: s = max(W / 3, 12), flow at (2, 2) with its bar at (2, s + 2), Mugen at (W - s - 2, 2), the pips (p = max(W / 7, 6), at
/// most 5, p + 1 apart, from (W - (p + 1) n + 1) / 2) at y = s + 7. With <c>[Marks] tips</c> each picture gives its hint.
/// </summary>
sealed class MarkLayout(NitoryuSession session, string folder)
{
    readonly Dictionary<string, string> _images = [];

    #region Above the heads

    public void Head(UiNode root, int index, Vector2 at, MarkState state, bool icons, bool pips, bool tips)
    {
        var config = session.Config;
        int s = config.MarksSize;
        bool flow = icons && config.MarksFlow && state.Flow > 0;
        bool mugen = icons && config.MarksMugen && state.Chain;
        int n = (flow ? 1 : 0) + (mugen ? 1 : 0);
        string id = "nitoryu-mark-" + index;
        if (n > 0) HeadIcons(root, id, at, s, state.Flow, flow, mugen, tips);
        if (!pips) return;

        float baseY = n > 0 ? at.Y - s - 7 : at.Y;
        int count = Math.Min(state.Pressure, 10);
        int p = s / 2;
        float row = (p + 2) * count - 2;
        float left = at.X - row / 2;
        for (int i = 0; i < count; i++)
        {
            var place = new UiPlacement(p, p, Left: left + i * (p + 2), Top: baseY - p);
            Picture(root, id + "-pip" + i, state.Full ? "Nitoryu_mark_pip_full.png" : "Nitoryu_mark_pip.png", place, Tip(tips, "pressure"));
        }
    }

    void HeadIcons(UiNode root, string id, Vector2 at, int s, float fraction, bool flow, bool mugen, bool tips)
    {
        int n = (flow ? 1 : 0) + (mugen ? 1 : 0);
        float step = s + 2;
        float left = at.X - (step * n - 2) / 2;
        float top = at.Y - s - 5;
        if (flow)
        {
            Picture(root, id + "-flow", "Nitoryu_mark_flow.png", new UiPlacement(s, s, Left: left, Top: top), Tip(tips, "flow"));
            var bar = new UiPlacement(MathF.Round(s * fraction), 3, Left: left, Top: top + s + 2);
            Picture(root, id + "-bar", "Nitoryu_mark_bar.png", bar, Tip(tips, "flow"));
            left += step;
        }

        if (mugen) Picture(root, id + "-mugen", "Nitoryu_mark_mugen.png", new UiPlacement(s, s, Left: left, Top: top), Tip(tips, "mugen"));
    }

    #endregion

    #region On the portraits

    public UiNode Portrait(int w, MarkState state, int stacks, bool full, bool tips)
    {
        var config = session.Config;
        var root = new UiNode("nitoryu-pm") { Pickable = false };
        int s = Math.Max(w / 3, 12);
        if (config.MarksFlow && state.Flow > 0)
        {
            Picture(root, "nitoryu-pm-flow", "Nitoryu_mark_flow.png", new UiPlacement(s, s, Left: 2, Top: 2), Tip(tips, "flow"));
            var bar = new UiPlacement(MathF.Round(s * state.Flow), 3, Left: 2, Top: s + 2);
            Picture(root, "nitoryu-pm-bar", "Nitoryu_mark_bar.png", bar, Tip(tips, "flow"));
        }

        if (config.MarksMugen && state.Chain)
            Picture(root, "nitoryu-pm-mugen", "Nitoryu_mark_mugen.png", new UiPlacement(s, s, Left: w - s - 2, Top: 2), Tip(tips, "mugen"));
        if (config.MarksPressure && stacks > 0) PortraitPips(root, w, s, stacks, full, tips);
        return root;
    }

    void PortraitPips(UiNode root, int w, int s, int stacks, bool full, bool tips)
    {
        int p = Math.Max(w / 7, 6);
        int n = Math.Min(stacks, 5);
        int x = (w - (p + 1) * n + 1) / 2;
        for (int i = 0; i < n; i++)
        {
            var place = new UiPlacement(p, p, Left: x + i * (p + 1), Top: s + 7);
            Picture(root, "nitoryu-pm-pip" + i, full ? "Nitoryu_mark_pip_full.png" : "Nitoryu_mark_pip.png", place, Tip(tips, "pressure"));
        }
    }

    #endregion

    /// <summary>The hint of a mark (<c>tip.flow</c>, <c>tip.mugen</c>, <c>tip.pressure</c>) when tips are on; "" otherwise.</summary>
    string Tip(bool tips, string mark) => !tips ? "" : session.Text["tip." + mark, mark switch
    {
        "flow" => "Flow\nAttacked several times in a row, the fighter concentrates:\nfaster attacks and harder cuts until the bar runs out.",
        "mugen" => "Mugen\nA twin strike landed and chains:\nthe next attack is a twin strike again.",
        _ => "Pressure\nEvery hit of yours the enemy blocks adds a stack.\nThe more stacks, the less the enemy attacks.\n"
            + "A hit the enemy lands on you breaks it.",
    }];

    void Picture(UiNode root, string id, string image, UiPlacement place, string tip)
    {
        if (Path(image) is not { } path) return;

        root.Children.Add(new UiNode(id, UiNodeKind.Image) { Placement = place, Image = path, Pickable = false, Tooltip = tip });
    }

    /// <summary>The full path of one of the original's pictures (looked up once); null when it is not found.</summary>
    string? Path(string name)
    {
        if (_images.TryGetValue(name, out var path)) return path.Length > 0 ? path : null;

        path = OriginalFiles.Find(folder, name, session.Log) ?? "";
        _images[name] = path;
        return path.Length > 0 ? path : null;
    }
}
