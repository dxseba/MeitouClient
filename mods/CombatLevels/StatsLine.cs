using Meitou.Game.Ui;

namespace Meitou.CombatLevels;

/// <summary>
/// The line under the character's stats in the HUD's character panel (<b>Verified</b>, the original's <c>panelLine</c>): "Combat Lvl." (in
/// capitals as Stats line in capitals says), the shown true level with two decimals and, when it differs in hundredths, the level now in
/// brackets; label and value in the colour of the true level's gap to yours (yellow for the selected character); the tooltip "True Combat Lvl."
/// with the true level. Host thread, from the levels the scan published.
/// </summary>
sealed class StatsLine(LevelBoard board, LevelOverlay overlay, LevelSettings settings)
{
    /// <summary>
    /// Whether the stats were last seen written in capitals (before any is seen: yes, as the original assumes).
    /// </summary>
    bool _capitals = true;

    /// <summary>
    /// The line for the character the panel shows; none without its levels or with the setting off.
    /// </summary>
    public IEnumerable<UiCharacterLine> Lines(UiCharacterContext context)
    {
        if (settings.HoverOnly || !settings.StatsLine || !board.Levels.TryGetValue(context.Id, out var levels)) return [];

        bool mine = context.Character.IsPlayer;
        float shown = overlay.Shown(levels.True, mine);
        string value = CombatMath.TwoDecimals(shown);
        if (levels.Now is { } now && CombatMath.Hundredths(overlay.Shown(now, mine)) != CombatMath.Hundredths(shown))
        {
            value += " (" + CombatMath.TwoDecimals(overlay.Shown(now, mine)) + ")";
        }

        var colour = overlay.ColourOf(context.Id, levels.True, mine, overlay.Mine?.True);
        string label = Capitals(context) ? "COMBAT LVL." : "Combat Lvl.";
        var line = new UiCharacterLine(label, value, Tooltip: settings.TooltipTotal ? "True Combat Lvl. " + CombatMath.TwoDecimals(levels.True) : null)
        {
            Style = new UiLineStyle(colour, colour),
        };
        return [line];
    }

    /// <summary>
    /// Whether the label is written in capitals.
    /// </summary>
    bool Capitals(UiCharacterContext context) => settings.StatsCaps switch
    {
        LevelSettings.CapsNever => false,
        LevelSettings.CapsAlways => true,
        _ => SeenInCapitals(context),
    };

    /// <summary>
    /// Whether the character's stat labels are written in capitals (none with a small letter); the last answer when it has none.
    /// </summary>
    bool SeenInCapitals(UiCharacterContext context)
    {
        if (context.Character.Hud?.Stats is not { Count: > 0 } stats) return _capitals;

        bool letters = false, small = false;
        foreach (var stat in stats)
        {
            letters |= stat.Label.Any(char.IsLetter);
            small |= stat.Label.Any(char.IsLower);
        }

        if (letters) _capitals = !small;

        return _capitals;
    }
}
