using Meitou.Modding;

namespace Meitou.LiveXpBars;

/// <summary>
/// The original's <c>LiveXpBars.ini</c> keys (<c>[Bars]</c>, <c>[Colours]</c>) with its defaults (<c>LiveXpBars.defaults.ini</c>) and its MCM
/// rows' labels, hints, ranges and groups (which its catalogues translate). Changes apply at once.
/// </summary>
public sealed class BarSettings
{
    /// <summary>
    /// The colours' sub-group.
    /// </summary>
    const string Colours = "Colours";

    /// <summary>
    /// The level colours' sub-group.
    /// </summary>
    const string LevelColours = "Skill level colours";

    /// <summary>
    /// The diagnostics' sub-group.
    /// </summary>
    const string Diagnostics = "Diagnostics";

    /// <summary>
    /// The longest colour text.
    /// </summary>
    const int ColourLength = 16;

    /// <summary>
    /// The level colours' hint.
    /// </summary>
    const string LevelHint = "Colour of skill values in this range, #RRGGBB. Above 100 happens only with an equipment bonus.";

    /// <summary>
    /// The name colour's hint.
    /// </summary>
    const string NameHint = "skin - as the game draws it, auto - interface theme, or #RRGGBB.";

    /// <summary>
    /// The plain colour's hint.
    /// </summary>
    const string PlainHint = "When their colouring is off. skin - as the game draws it, auto - interface theme, or #RRGGBB.";

    /// <summary>
    /// The setup hint colour's hint.
    /// </summary>
    const string HintHint = "The hint in the setup mode, SHIFT+B. skin - as the game draws it, auto - interface theme, or #RRGGBB.";

    /// <summary>
    /// The background's hint.
    /// </summary>
    const string BackgroundHint =
        "Under the bars, where the ground is light. none - no background, game - the game's panel with a frame, or #RRGGBB.";

    /// <summary>
    /// The row width's hint.
    /// </summary>
    const string WidthHint =
        "Width of a row: the skill name, level and percentage come first, the rest goes to the bar. The position is set with SHIFT+B.";

    /// <summary>
    /// The name column's hint.
    /// </summary>
    const string NameWidthHint =
        "Width of the skill name column: the level starts right after it. Smaller - the level moves closer to the name; too small cuts long names.";

    /// <summary>
    /// <c>Enabled</c> (1): 0 turns the bars off.
    /// </summary>
    [Setting("Enabled", Hint = "Bars of the skills being trained right now. SHIFT+B - move them.")]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// <c>HoldSeconds</c> (3; 0 to 30): how long a bar stays after a gain.
    /// </summary>
    [Setting("Hold, seconds", Hint = "How long a bar stays after experience is gained. Without it a bar would only blink.", Min = 0, Max = 30,
        Step = 0.1)]
    public float HoldSeconds { get; set; } = 3;

    /// <summary>
    /// <c>FadeInSeconds</c> (1; 0 to 10).
    /// </summary>
    [Setting("Fade in, seconds", Hint = "How long a bar takes to appear.", Min = 0, Max = 10, Step = 0.1)]
    public float FadeInSeconds { get; set; } = 1;

    /// <summary>
    /// <c>FadeOutSeconds</c> (5; 0 to 30).
    /// </summary>
    [Setting("Fade out, seconds", Hint = "How long a bar takes to fade after the hold time is over.", Min = 0, Max = 30, Step = 0.1)]
    public float FadeOutSeconds { get; set; } = 5;

    /// <summary>
    /// <c>AlwaysShow</c> (0).
    /// </summary>
    [Setting("Keep trained skills on screen", Hint =
        "A skill that gained experience stays on screen until another character is selected. Off - it fades after the hold time.")]
    public bool AlwaysShow { get; set; }

    /// <summary>
    /// <c>HideForSquad</c> (1).
    /// </summary>
    [Setting("Hide when several are selected", Hint = "Each character trains their own skills - with several selected the bars would be a mess.")]
    public bool HideForSquad { get; set; } = true;

    /// <summary>
    /// <c>HideWithGUI</c> (1).
    /// </summary>
    [Setting("Hide with the interface", Hint =
        "Hide the bars together with the game interface, F7. Off - the bars stay when the interface is hidden.")]
    public bool HideWithGUI { get; set; } = true;

    /// <summary>
    /// <c>RowSpacing</c> (0; -8 to 40 px).
    /// </summary>
    [Setting("Space between rows, px", Hint = "Extra space between the rows of the bars. Below zero - the rows move closer.", Min = -8, Max = 40,
        Step = 1)]
    public int RowSpacing { get; set; }

    /// <summary>
    /// <c>NameWidth</c> (150; 40 to 300 px).
    /// </summary>
    [Setting("Skill name column, px", Hint = NameWidthHint, Min = 40, Max = 300, Step = 1)]
    public int NameWidth { get; set; } = 150;

    /// <summary>
    /// <c>ColumnGap</c> (8; -30 to 40 px).
    /// </summary>
    [Setting("Space between columns, px", Hint =
        "Space between the name, the level, the percentage and the bar. Below zero - the columns move closer together.", Min = -30, Max = 40,
        Step = 1)]
    public int ColumnGap { get; set; } = 8;

    /// <summary>
    /// <c>Width</c> (460; 240 to 1200 px).
    /// </summary>
    [Setting("Row width, px", Hint = WidthHint, Min = 240, Max = 1200, Step = 1)]
    public int Width { get; set; } = 460;

    /// <summary>
    /// <c>ColourLevel</c> (1).
    /// </summary>
    [Setting("Colour the level", Hint = "Colour the skill level by its value, with the level colours below.")]
    public bool ColourLevel { get; set; } = true;

    /// <summary>
    /// <c>ColourPercent</c> (1).
    /// </summary>
    [Setting("Colour the percentage", Hint = "Colour the percentage by progress to the next level: dim at the start, bright near the level.")]
    public bool ColourPercent { get; set; } = true;

    /// <summary>
    /// <c>Left</c> (40): the bars' left edge, kept when they are dragged (not on the settings page, as in the original).
    /// </summary>
    [Setting("Left", Min = 0, Max = 10000, Step = 1, VisibleWhen = nameof(Never))]
    public int Left { get; set; } = 40;

    /// <summary>
    /// <c>Top</c> (260): the bars' top edge, kept when they are dragged.
    /// </summary>
    [Setting("Top", Min = 0, Max = 10000, Step = 1, VisibleWhen = nameof(Never))]
    public int Top { get; set; } = 260;

    /// <summary>
    /// <c>SmoothColours</c> (1).
    /// </summary>
    [Setting("Smooth colours", Hint =
        "Colours of the level, percentage and fill blend smoothly between the level steps below. Off - they change once every ten.",
        SubGroup = Colours)]
    public bool SmoothColours { get; set; } = true;

    /// <summary>
    /// <c>Name</c> (skin): the skill name's colour.
    /// </summary>
    [Setting("Skill name", Hint = NameHint, MaxLength = ColourLength, SubGroup = Colours)]
    public string Name { get; set; } = "skin";

    /// <summary>
    /// <c>Plain</c> (skin): the level's and percentage's colour while their colouring is off.
    /// </summary>
    [Setting("Level and percentage", Hint = PlainHint, MaxLength = ColourLength, SubGroup = Colours)]
    public string Plain { get; set; } = "skin";

    /// <summary>
    /// <c>Hint</c> (skin): the setup hint's colour.
    /// </summary>
    [Setting("Hint", Hint = HintHint, MaxLength = ColourLength, SubGroup = Colours)]
    public string Hint { get; set; } = "skin";

    /// <summary>
    /// <c>BarColour</c> (value).
    /// </summary>
    [Setting("Bar fill", Hint = "value - by progress, like the percentage, skin - as the game draws it, or #RRGGBB.", MaxLength = ColourLength,
        SubGroup = Colours)]
    public string BarColour { get; set; } = "value";

    /// <summary>
    /// <c>Background</c> (none).
    /// </summary>
    [Setting("Background", Hint = BackgroundHint, MaxLength = ColourLength, SubGroup = Colours)]
    public string Background { get; set; } = "none";

    /// <summary>
    /// <c>BackgroundOpacity</c> (0.6; 0 to 1).
    /// </summary>
    [Setting("Background opacity", Hint = "0 - transparent, 1 - solid. 0.5 to 0.7 - the text reads well and the world still shows through.",
        Min = 0, Max = 1, Step = 0.01, SubGroup = Colours)]
    public float BackgroundOpacity { get; set; } = 0.6f;

    /// <summary>
    /// <c>Level0</c>: skill values 0 to 9.
    /// </summary>
    [Setting("0-9", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level0 { get; set; } = Palette.Defaults[0];

    /// <summary>
    /// <c>Level10</c>.
    /// </summary>
    [Setting("10-19", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level10 { get; set; } = Palette.Defaults[1];

    /// <summary>
    /// <c>Level20</c>.
    /// </summary>
    [Setting("20-29", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level20 { get; set; } = Palette.Defaults[2];

    /// <summary>
    /// <c>Level30</c>.
    /// </summary>
    [Setting("30-39", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level30 { get; set; } = Palette.Defaults[3];

    /// <summary>
    /// <c>Level40</c>.
    /// </summary>
    [Setting("40-49", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level40 { get; set; } = Palette.Defaults[4];

    /// <summary>
    /// <c>Level50</c>.
    /// </summary>
    [Setting("50-59", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level50 { get; set; } = Palette.Defaults[5];

    /// <summary>
    /// <c>Level60</c>.
    /// </summary>
    [Setting("60-69", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level60 { get; set; } = Palette.Defaults[6];

    /// <summary>
    /// <c>Level70</c>.
    /// </summary>
    [Setting("70-79", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level70 { get; set; } = Palette.Defaults[7];

    /// <summary>
    /// <c>Level80</c>.
    /// </summary>
    [Setting("80-89", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level80 { get; set; } = Palette.Defaults[8];

    /// <summary>
    /// <c>Level90</c>.
    /// </summary>
    [Setting("90-99", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level90 { get; set; } = Palette.Defaults[9];

    /// <summary>
    /// <c>Level100</c>: exactly 100.
    /// </summary>
    [Setting("100", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Level100 { get; set; } = Palette.Defaults[10];

    /// <summary>
    /// <c>Above100</c>.
    /// </summary>
    [Setting("Above 100", Hint = LevelHint, MaxLength = ColourLength, SubGroup = LevelColours)]
    public string Above100 { get; set; } = Palette.Defaults[11];

    /// <summary>
    /// <c>Debug</c> (0): the shown character, the selection, the setup mode and the row counts in the mod log when they change.
    /// </summary>
    [Setting("Detailed log", Hint = "Who is selected, how many characters are selected and how many skills are growing, in the mod log.",
        SubGroup = Diagnostics)]
    public bool Debug { get; set; }

    /// <summary>
    /// Never true: hides the kept place on the settings page.
    /// </summary>
    public bool Never => false;

    /// <summary>
    /// The level colours' texts, <c>Level0</c> to <c>Above100</c>.
    /// </summary>
    internal string[] LevelTexts() =>
        [Level0, Level10, Level20, Level30, Level40, Level50, Level60, Level70, Level80, Level90, Level100, Above100];
}
