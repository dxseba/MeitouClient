using System.Globalization;
using System.Numerics;
using Meitou.Modding;

namespace Meitou.RecruitMarkers;

/// <summary>
/// The original's <c>[RecruitMarkers]</c> ini keys, defaults and ranges (its <c>RecruitMarkers.defaults.ini</c> and settings page, in the same
/// groups and order); labels, hints and group names are the msgids of its catalogues (<c>recruit_markers</c>), shown through them.
/// </summary>
public sealed class MarkerSettings
{
    /// <summary>
    /// The settings' groups (catalogue msgids).
    /// </summary>
    const string General = "General", Who = "Who", Look = "Look", Diagnostics = "Diagnostics";

    /// <summary>
    /// The <see cref="HoldKey"/> choices: the show key held, or always.
    /// </summary>
    public const string HeldKey = "ALT", Always = "NONE";

    /// <summary>
    /// <c>Enabled</c>.
    /// </summary>
    [Setting("Enabled", Hint = "Markers over characters you can recruit.", SubGroup = General)]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// <c>HoldKey</c> (ALT): ALT shows the markers while the game's Highlight key (Alt) or the mod's own show key is held; NONE always.
    /// </summary>
    [Setting("Show key", Hint = "The markers are shown while this key is held. NONE (Backspace when assigning) - always shown.",
        Options = [HeldKey, Always], SubGroup = General)]
    public string HoldKey { get; set; } = HeldKey;

    /// <summary>
    /// <c>ShowUnique</c>.
    /// </summary>
    [Setting("Unique characters", Hint = "Named characters who can join you.", SubGroup = Who)]
    public bool ShowUnique { get; set; } = true;

    /// <summary>
    /// <c>ShowGeneric</c>.
    /// </summary>
    [Setting("Ordinary recruits", Hint = "Bar recruits, drifters and other ordinary characters who can join you.", SubGroup = Who)]
    public bool ShowGeneric { get; set; } = true;

    /// <summary>
    /// <c>ShowAnimals</c>.
    /// </summary>
    [Setting("Animals", Hint = "Animals that can join you.", SubGroup = Who)]
    public bool ShowAnimals { get; set; } = true;

    /// <summary>
    /// <c>ShowTraders</c>.
    /// </summary>
    [Setting("Traders",
        Hint = "A stack of coins over those who trade with you. Someone you can also recruit gets both markers side by side.", SubGroup = Who)]
    public bool ShowTraders { get; set; } = true;

    /// <summary>
    /// <c>ShowLeaders</c>.
    /// </summary>
    [Setting("Squad leaders",
        Hint = "A star above the actual leader of a loaded squad with at least two living members. Solo traders and recruits are not squad "
            + "leaders. Uses the shared show key.", SubGroup = Who)]
    public bool ShowLeaders { get; set; } = true;

    /// <summary>
    /// <c>ShowPlayerLeaders</c>.
    /// </summary>
    [Setting("Include player leaders", Hint = "Also mark leaders of player squads when the game has assigned one.", SubGroup = Who)]
    public bool ShowPlayerLeaders { get; set; } = true;

    /// <summary>
    /// <c>LeaderSize</c> (8 to 64, 20), pixels.
    /// </summary>
    [Setting("Leader star size", Hint = "Star size in pixels, independent of recruit and trader markers.", Min = 8, Max = 64, SubGroup = Who)]
    public int LeaderSize { get; set; } = 20;

    /// <summary>
    /// <c>LeaderColour</c>.
    /// </summary>
    [Setting("Leader colour", Hint = "Colour of the leader star, #RRGGBB.", MaxLength = 16, SubGroup = Who)]
    public string LeaderColour { get; set; } = "#ffda40";

    /// <summary>
    /// <c>CheckConditions</c>: kept for the original's settings; the port cannot check the dialogue's conditions (README "Missing").
    /// </summary>
    [Setting("Only if recruitable right now",
        Hint = "Check the conditions of the dialogue as the game does: money, relations, imprisonment and so on, for your nearest selected "
            + "character. Off - everyone whose dialogue can end with joining.", SubGroup = Who)]
    public bool CheckConditions { get; set; } = true;

    /// <summary>
    /// <c>UniqueColour</c>.
    /// </summary>
    [Setting("Unique colour", Hint = "Marker colour of unique characters, #RRGGBB.", MaxLength = 16, SubGroup = Look)]
    public string UniqueColour { get; set; } = "#fff499";

    /// <summary>
    /// <c>GenericColour</c>.
    /// </summary>
    [Setting("Ordinary colour", Hint = "Marker colour of ordinary recruits and animals, #RRGGBB.", MaxLength = 16, SubGroup = Look)]
    public string GenericColour { get; set; } = "#ffbe66";

    /// <summary>
    /// <c>TraderColour</c>.
    /// </summary>
    [Setting("Trader colour", Hint = "Colour of the coin marker over traders, #RRGGBB.", MaxLength = 16, SubGroup = Look)]
    public string TraderColour { get; set; } = "#80e0ff";

    /// <summary>
    /// <c>IconSize</c> (12 to 96, 40): the recruit and coin markers' width in pixels.
    /// </summary>
    [Setting("Marker size", Hint = "Width in pixels.", Min = 12, Max = 96, SubGroup = Look)]
    public int IconSize { get; set; } = 40;

    /// <summary>
    /// <c>Opacity</c> (1 to 10, 8): tenths.
    /// </summary>
    [Setting("Opacity", Hint = "1-10 (10% steps).", Min = 1, Max = 10, SubGroup = Look)]
    public int Opacity { get; set; } = 8;

    /// <summary>
    /// <c>PulseUnique</c>.
    /// </summary>
    [Setting("Pulse on unique", Hint = "The markers of unique characters gently pulse.", SubGroup = Look)]
    public bool PulseUnique { get; set; } = true;

    /// <summary>
    /// <c>HeightAboveHead</c> (0 to 300, 40), centimetres.
    /// </summary>
    [Setting("Height above the head, cm", Hint = "How high over the head bone the marker hangs.", Min = 0, Max = 300, SubGroup = Look)]
    public int HeightAboveHead { get; set; } = 40;

    /// <summary>
    /// <c>MaxDistance</c> (20 to 5000, 150): compared, as the original does, with the distance in world units.
    /// </summary>
    [Setting("Distance, m", Hint = "Characters farther than this from the centre of the camera are not marked.", Min = 20, Max = 5000,
        SubGroup = Look)]
    public int MaxDistance { get; set; } = 150;

    /// <summary>
    /// <c>MaxMarkers</c> (8 to 128, 64).
    /// </summary>
    [Setting("Markers at most", Hint = "The nearest ones are shown.", Min = 8, Max = 128, SubGroup = Look)]
    public int MaxMarkers { get; set; } = 64;

    /// <summary>
    /// <c>Debug</c>: the recruitable characters found and, every 10 seconds, the counts, in the mod's log.
    /// </summary>
    [Setting("Detailed log",
        Hint = "In RE_Kenshi_log.txt: who was found recruitable, and every 10 seconds how many are marked and checked.", SubGroup = Diagnostics)]
    public bool Debug { get; set; }

    /// <summary>
    /// The markers' opacity, 0.1 to 1.
    /// </summary>
    public float Alpha => Math.Clamp(Opacity, 1, 10) / 10f;

    /// <summary>
    /// A colour setting as RGB: leading spaces and '#' skipped, then six hex digits; anything else gives <paramref name="fallback"/>.
    /// </summary>
    public static Vector4 Colour(string text, Vector4 fallback)
    {
        string digits = text.TrimStart(' ', '\t', '#');
        if (digits.Length < 6 || !int.TryParse(digits.AsSpan(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        {
            return fallback;
        }

        return new Vector4((rgb >> 16 & 0xff) / 255f, (rgb >> 8 & 0xff) / 255f, (rgb & 0xff) / 255f, 1);
    }
}
