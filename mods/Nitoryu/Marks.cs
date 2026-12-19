using Meitou.Data.Ui;
using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.Nitoryu;

/// <summary>
/// What one character's marks show: the flow left (0: none, else at least 0.02), a Mugen chain waiting, the pressure stacks on it (as an enemy)
/// and whether they are full, who presses it and whether that one is the player's, and whether it is the player's itself.
/// </summary>
readonly record struct MarkState(float Flow, bool Chain, int Pressure, bool Full, CharacterId By, bool ByPlayer, bool Player);

/// <summary>The marks of one serial update: each character's, and the most stacks each holds on any one enemy (full: at the maximum).</summary>
sealed record MarkFrame(Dictionary<CharacterId, MarkState> States, Dictionary<CharacterId, (int Stacks, bool Full)> Held)
{
    public static readonly MarkFrame Empty = new([], []);
}

/// <summary>
/// The original's marks (README "How to use it", <c>[Marks]</c>), its own pictures: a wave with a bar that runs out for flow, a loop for a
/// Mugen chain waiting, pips for pressure stacks (the full picture at the maximum). <c>marks</c> 0 none; who: 3 every fighter, 2 the player's,
/// 1 the selected; pressure pips over an enemy when <c>marks</c> 3, the enemy qualifies, or its presser does. <c>place</c> bit 1 above the heads
/// (<see cref="MarkLayout"/>), bit 0 on the squad portraits (every player character: its flow, Mugen and the most stacks it holds on one
/// enemy). The serial update publishes the state (<see cref="Publish"/>); a frame callback picks and projects the head marks. Display only.
/// </summary>
sealed class Marks(NitoryuSession session, string folder) : IUiExtension
{
    /// <summary>The most pictures above the heads (the original's pool).</summary>
    const int MaxImages = 96;

    static volatile MarkFrame s_frame = MarkFrame.Empty;

    readonly MarkLayout _layout = new(session, folder);
    IReadOnlyList<(Vector2 At, MarkState State, bool Icons, bool Pips)> _shown = [];
    bool _tips;

    public string Id => "dxseba.nitoryu.marks";

    /// <summary>The marks of the serial update that ran last.</summary>
    public static MarkFrame Current => s_frame;

    internal void NativePortrait(MeitouHudContext hud, CharacterSnapshot member, IMeitouCanvas canvas, UiRect area)
    {
        var config = session.Config;
        if (!member.IsPlayer || config.Marks <= 0 || (config.MarksPlace & 1) == 0) return;
        var marks = s_frame;
        var state = marks.States.GetValueOrDefault(member.Id);
        var (stacks, full) = marks.Held.GetValueOrDefault(member.Id);
        string label = config.MarksPressure && stacks > 0 ? $"P{stacks}" :
            config.MarksMugen && state.Chain ? "M" : config.MarksFlow && state.Flow > 0 ? "F" : "";
        if (label.Length == 0) return;
        float s = Math.Min(hud.Scale, area.Width / 55);
        var badge = new UiRect(area.X + area.Width - 24 * s, area.Y + s, 23 * s, 16 * s);
        canvas.Well(badge);
        canvas.Text(label, badge.X + 2 * s, badge.Y + s, 11 * s / hud.Scale, full ? new Vector4(1, .5f, .2f, 1) : Vector4.One);
        canvas.Tooltip(badge, $"Flow {state.Flow:0.##}   Mugen {(state.Chain ? "ready" : "off")}   Pressure {stacks}");
    }


    public static void Publish(MarkFrame frame) => s_frame = frame;

    public void Register(UiRegistration registration)
    {
        registration.Contribute(UiSlots.Overlay, _ => Build(), order: 41);
        registration.AddScreenControls(UiScreens.Hud, UiScreens.Portraits, UiAnchorPlacement.Inside, Portrait);
    }

    #region Above the heads

    public void Frame(ModFrame frame)
    {
        var config = session.Config;
        var marks = s_frame;
        _tips = config.MarksTips && frame.UiVisible;
        if (config.Marks <= 0 || (config.MarksPlace & 2) == 0 || marks.States.Count == 0)
        {
            _shown = [];
            return;
        }

        var selected = frame.Selected.ToHashSet();
        var size = frame.ScreenSize;
        var list = new List<(Vector2, MarkState, bool, bool)>();
        foreach (var c in frame.Snapshot.Characters)
        {
            if (!marks.States.TryGetValue(c.Id, out var state)) continue;

            bool own = Qualifies(config.Marks, c.Id, c.IsPlayer, selected);
            bool icons = own && (config.MarksFlow && state.Flow > 0 || config.MarksMugen && state.Chain);
            bool pips = config.MarksPressure && state.Pressure > 0 && PipsShow(config.Marks, c, state, selected);
            if (!icons && !pips) continue;

            if (frame.Project(c.Position + new Vector3(0, config.MarksHeight, 0)) is { } at && OnScreen(at, size)) list.Add((at, state, icons, pips));
        }

        _shown = list;
    }

    /// <summary>The filter of <c>marks</c>: 3 anyone, 2 the player's, 1 the selected.</summary>
    static bool Qualifies(int mode, CharacterId id, bool player, HashSet<CharacterId> selected) => mode switch
    {
        >= 3 => true,
        2 => player,
        _ => selected.Contains(id),
    };

    /// <summary>Pressure pips over an enemy: <c>marks</c> 3, the enemy qualifies, or the fighter pressing it does.</summary>
    static bool PipsShow(int mode, CharacterSnapshot c, MarkState state, HashSet<CharacterId> selected) =>
        mode >= 3 || Qualifies(mode, c.Id, c.IsPlayer, selected) || Qualifies(mode, state.By, state.ByPlayer, selected);

    /// <summary>Within the original's bounds: normalised device coordinates within 1.1 either way.</summary>
    static bool OnScreen(Vector2 at, Vector2 size) =>
        at.X >= -0.05f * size.X && at.X <= 1.05f * size.X && at.Y >= -0.05f * size.Y && at.Y <= 1.05f * size.Y;

    UiNode Build()
    {
        var shown = _shown;
        var root = new UiNode("nitoryu-marks")
        {
            Placement = UiPlacement.Fill,
            Pickable = false,
            Animated = shown.Count > 0,
            Layer = UiOverlayLayer.Back,
        };
        for (int i = 0; i < shown.Count && root.Children.Count < MaxImages; i++)
        {
            var (at, state, icons, pips) = shown[i];
            _layout.Head(root, i, at, state, icons, pips, _tips);
        }

        return root;
    }

    #endregion

    #region On the portraits

    UiNode? Portrait(UiScreenContext context)
    {
        var config = session.Config;
        if (config.Marks <= 0 || (config.MarksPlace & 1) == 0 || context.Character is not { IsPlayer: true } c) return null;

        var marks = s_frame;
        var state = marks.States.GetValueOrDefault(c.Id);
        var (stacks, full) = marks.Held.GetValueOrDefault(c.Id);
        bool any = config.MarksFlow && state.Flow > 0 || config.MarksMugen && state.Chain || config.MarksPressure && stacks > 0;
        return any ? _layout.Portrait((int)context.Anchor.Width, state, stacks, full, _tips) : null;
    }

    #endregion
}
