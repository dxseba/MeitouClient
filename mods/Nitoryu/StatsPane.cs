using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Meitou.Nitoryu;

/// <summary>
/// The Dual Wielding line of the stats window as the original draws it (its <c>CharacterStatsWindow::update</c> hook, README "Where you see it
/// in game"), on the engine's mod skill row through screen overrides: <c>[Stats] show=0</c> hides the line; its value is the stored level with
/// the fight's lower value in red (<c>62 (-3)</c>); <c>[Stats] group 2</c> moves it from the end of the Combat column to the end of its first
/// block (before Ranged, those rows one lower). While it is the selected stat the engine's description rows are left out but for the
/// next-level bar (its percent grey), and <see cref="StatsPanels"/> draws the original's panels. Display only.
/// </summary>
sealed class StatsPane(NitoryuSession session, ModSkill skill) : IUiExtension
{
    /// <summary>The panes' values of each character, written by the serial update.</summary>
    public static readonly ConcurrentDictionary<CharacterId, PaneInfo> Info = new();

    /// <summary>The same by the character's cold state, for the character panel's Attack and Defense (<see cref="PanelBonus"/>).</summary>
    public static readonly ConditionalWeakTable<CharacterCold, PaneInfo> ByCold = [];

    static readonly Vector4 Grey = new(0x76 / 255f, 0x76 / 255f, 0x76 / 255f, 1);

    readonly StatsPanels _panels = new(session);

    /// <summary>The Combat column's row height, the Ranged heading's row top and the line's own top there (the last layout's).</summary>
    float _row, _rangedTop = float.NaN, _ourTop = float.NaN;

    public string Id => "dxseba.nitoryu.stats";

    public void Register(UiRegistration registration)
    {
        _panels.Register(registration, this);
        registration.AddScreenOverrides("stats", "Skills*Panel-*", Row);
        registration.AddScreenOverrides("stats", "stat-*", Description);
    }

    /// <summary>The skill's index among the code mods' skills (the stats window's <c>mod:N</c>); -1 before it is registered.</summary>
    public int Index()
    {
        var all = ModSkills.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (ReferenceEquals(all[i], skill)) return i;
        }

        return -1;
    }

    /// <summary>Whether the stats window's description shows the Dual Wielding line.</summary>
    public bool Selected(UiScreenContext context) =>
        context.State.GetValueOrDefault("selected") is { } selected && selected == "mod:" + Index().ToString(CultureInfo.InvariantCulture);

    #region The line

    UiWidgetOverride? Row(UiScreenContext context)
    {
        if (context.Widget is not { } widget) return null;

        string suffix = "-" + Index().ToString(CultureInfo.InvariantCulture);
        bool label = widget.Name.EndsWith("-mod-label" + suffix, StringComparison.Ordinal);
        bool value = widget.Name.EndsWith("-mod-value" + suffix, StringComparison.Ordinal);
        if ((label || value) && !session.Config.StatsShow) return new UiWidgetOverride { Visible = false };

        var bounds = session.Config.StatsLineGroup == 2 && widget.Name.StartsWith("Skills2Panel-", StringComparison.Ordinal)
            ? Combat(widget, label || value)
            : null;
        if (!value) return bounds is { } b ? new UiWidgetOverride { Bounds = b } : null;

        return Value(context, widget, bounds ?? widget.Bounds);
    }

    /// <summary>
    /// The value: the stored level, then <c>#FF5040(-N)</c> when the fight's value is lower (N the difference); its box widened to the left for it.
    /// </summary>
    UiWidgetOverride? Value(UiScreenContext context, UiScreenWidget widget, UiRect bounds)
    {
        if (context.Character is not { } c || !Info.TryGetValue(c.Id, out var info)) return null;

        int stored = StatsLines.Whole(c.ModSkills.ElementAtOrDefault(Index()));
        int fight = StatsLines.Whole(info.Effective);
        string text = stored.ToString(CultureInfo.InvariantCulture);
        if (fight < stored) text += " " + UiColours.Lower + "(-" + (stored - fight).ToString(CultureInfo.InvariantCulture) + ")";

        var wide = bounds with { X = bounds.X - bounds.Width * 1.5f, Width = bounds.Width * 2.5f };
        return new UiWidgetOverride { Caption = text, Bounds = wide == widget.Bounds ? null : wide };
    }

    /// <summary>
    /// <c>group 2</c>: the line at the Ranged heading's row, the heading and the rows from it to the line's old place one row lower; taken from the
    /// rows as laid out (the first Combat row's height, the heading's top), the last frame's until seen.
    /// </summary>
    UiRect? Combat(UiScreenWidget widget, bool ours)
    {
        var b = widget.Bounds;

        // The engine lays a heading 2 px (at the UI scale) above its row, 24 px high.
        if (widget.Name == "Skills2Panel-label-0") _row = b.Height;
        if (widget.Name == "Skills2Panel-heading-4") _rangedTop = b.Y + b.Height / 12;
        if (ours)
        {
            _ourTop = b.Y;
            return float.IsNaN(_rangedTop) ? null : b with { Y = _rangedTop };
        }

        bool between = b.Y > _rangedTop - _row / 2 && b.Y < _ourTop;
        return between && _row > 0 ? b with { Y = b.Y + _row } : null;
    }

    #endregion

    #region The description

    /// <summary>While the line is selected: the engine's description rows left out, the next-level bar kept with its percent grey.</summary>
    UiWidgetOverride? Description(UiScreenContext context)
    {
        if (context.Widget is not { } widget || !Selected(context)) return null;
        if (widget.Name == "stat-next-level-percent") return new UiWidgetOverride { TextColour = Grey };
        if (widget.Name.StartsWith("stat-next-level-", StringComparison.Ordinal)) return null;

        return new UiWidgetOverride { Visible = false };
    }

    #endregion
}
