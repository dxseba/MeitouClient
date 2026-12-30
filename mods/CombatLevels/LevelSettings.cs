using Meitou.Modding;

namespace Meitou.CombatLevels;

/// <summary>
/// The original's <c>[CombatLevel]</c> ini keys that the port carries out, with its defaults and ranges (<c>source/cl_defaults.h</c> and its ini
/// reader). The original's page labels are not used: these are the port's own words.
/// </summary>
public sealed class LevelSettings
{
    /// <summary>
    /// The settings' groups.
    /// </summary>
    const string Where = "Where", Look = "Look", Background = "Background";

    /// <summary>
    /// The <see cref="StatsCaps"/> choices.
    /// </summary>
    public const string CapsNever = "Never", CapsAlways = "Always", CapsAsGame = "As the stats";

    /// <summary>
    /// The <see cref="BackgroundStyle"/> choices: the original's framed brown box, or the game's label box.
    /// </summary>
    public const string StyleFramed = "Framed", StyleGame = "Game";

    /// <summary>
    /// <c>StatsLine</c>.
    /// </summary>
    [Setting("Stats line", Hint = "The level on a line of its own under the character's stats, the level now in brackets when it differs.",
        SubGroup = Where)]
    public bool StatsLine { get; set; } = true;

    [Setting("Show true level tooltip", SubGroup = Where)]
    public bool TooltipTotal { get; set; } = true;

    [Setting("Health adds to level", SubGroup = "Health")]
    public bool HealthBonus { get; set; } = true;

    [Setting("Levels per health doubling", Min = 0, Max = 50, Step = 0.5f, SubGroup = "Health")]
    public float HealthPerDoubling { get; set; } = 17.5f;

    [Setting("Normal health", Min = 10, Max = 1000, SubGroup = "Health")]
    public int HealthNormal { get; set; } = 100;

    /// <summary>
    /// <c>NameTags</c> ("Player"): your own characters' levels over their heads.
    /// </summary>
    [Setting("Your characters", Hint = "Levels over your own characters within the radius.", SubGroup = Where)]
    public bool NameTags { get; set; } = true;

    /// <summary>
    /// <c>Nearby</c> ("Everyone"): everyone else's; the toggle key switches it.
    /// </summary>
    [Setting("Everyone else", Hint = "Levels over everyone else within the radius. The toggle key switches it.", SubGroup = Where)]
    public bool Nearby { get; set; } = true;

    /// <summary>
    /// <c>Radius</c> (10 to 200, 100), metres round the selected character.
    /// </summary>
    [Setting("Radius (m)", Hint = "How far from the selected character levels show over heads.", Min = 10, Max = 200, SubGroup = Where)]
    public int Radius { get; set; } = 100;

    /// <summary>
    /// <c>Hover</c>.
    /// </summary>
    [Setting("Level by the pointer", Hint = "\"level-N\" beside the pointer while it is over a character.", SubGroup = Where)]
    public bool Hover { get; set; } = true;

    [Setting("Only show on hover", Hint = "Hide persistent levels and show the level at the pointer.", SubGroup = Where)]
    public bool HoverOnly { get; set; }

    /// <summary>
    /// <c>HoverName</c>.
    /// </summary>
    [Setting("Name by the pointer", Hint = "The character's name in yellow before that level.", SubGroup = Where)]
    public bool HoverName { get; set; } = true;

    /// <summary>
    /// <c>OverheadDecimals</c>.
    /// </summary>
    [Setting("Decimals over heads", Hint = "Levels over heads with two decimals instead of whole.", SubGroup = Look)]
    public bool OverheadDecimals { get; set; }

    /// <summary>
    /// <c>OverheadSize</c> (50 to 400, 100), per cent.
    /// </summary>
    [Setting("Size over heads (%)", Hint = "Text size of everyone else's levels.", Min = 50, Max = 400, SubGroup = Look)]
    public int OverheadSize { get; set; } = 100;

    /// <summary>
    /// <c>SquadSize</c> (50 to 400, 100), per cent.
    /// </summary>
    [Setting("Size over your characters (%)", Hint = "Text size of your own characters' levels.", Min = 50, Max = 400, SubGroup = Look)]
    public int SquadSize { get; set; } = 100;

    /// <summary>
    /// <c>HoverSize</c> (50 to 400, 110), per cent.
    /// </summary>
    [Setting("Size by the pointer (%)", Hint = "Text size of the level by the pointer.", Min = 50, Max = 400, SubGroup = Look)]
    public int HoverSize { get; set; } = 110;

    /// <summary>
    /// <c>HoverBold</c>.
    /// </summary>
    [Setting("Bold by the pointer", Hint = "The level by the pointer with heavier strokes.", SubGroup = Look)]
    public bool HoverBold { get; set; }

    /// <summary>
    /// <c>StatsCaps</c> (0 never, 1 always, 2 as the stats are written; 2).
    /// </summary>
    [Setting("Stats line in capitals", Hint = "\"COMBAT LVL.\" or \"Combat Lvl.\".", Options = [CapsNever, CapsAlways, CapsAsGame], SubGroup = Look)]
    public string StatsCaps { get; set; } = CapsAsGame;

    /// <summary>
    /// <c>ColourRange</c> (5 to 100, 100): the levels over which the colour goes from yellow to full green or red.
    /// </summary>
    [Setting("Colour range", Hint = "Levels of difference from yours at which the colour is full green or full red.", Min = 5, Max = 100,
        SubGroup = Look)]
    public int ColourRange { get; set; } = 100;

    /// <summary>
    /// <c>MaxCombatLevel127</c>: your characters' levels, and yours for the colours, shown at 127.50 at most.
    /// </summary>
    [Setting("Max Combat Lvl. 127", Hint = "Your characters' levels are shown at 127.50 at most.", SubGroup = Look)]
    public bool MaxCombatLevel127 { get; set; }

    /// <summary>
    /// <c>SquadBackground</c>.
    /// </summary>
    [Setting("Box behind your characters' levels", SubGroup = Background)]
    public bool SquadBackground { get; set; } = true;

    /// <summary>
    /// <c>NpcBackground</c>.
    /// </summary>
    [Setting("Box behind everyone else's levels", SubGroup = Background)]
    public bool NpcBackground { get; set; } = true;

    /// <summary>
    /// <c>HoverBackground</c>.
    /// </summary>
    [Setting("Box behind the level by the pointer", SubGroup = Background)]
    public bool HoverBackground { get; set; } = true;

    /// <summary>
    /// <c>BackgroundAlpha</c> (1 to 100, 60), per cent.
    /// </summary>
    [Setting("Box opacity (%)", Min = 1, Max = 100, SubGroup = Background)]
    public int BackgroundAlpha { get; set; } = 60;

    /// <summary>
    /// <c>BackgroundStyle</c> (1 the framed box, from the original's folder; 0 the game's label box).
    /// </summary>
    [Setting("Box style", Hint = "Framed: the original's brown box (needs the original installed). Game: the game's label box.",
        Options = [StyleFramed, StyleGame], SubGroup = Background)]
    public string BackgroundStyle { get; set; } = StyleFramed;

    /// <summary>
    /// <c>BackgroundPadding</c> (0 to 30, 6): room round the text, pixels at a 16-pixel text.
    /// </summary>
    [Setting("Box padding", Hint = "Room between the text and the box's edge.", Min = 0, Max = 30, SubGroup = Background)]
    public int BackgroundPadding { get; set; } = 6;
}
