using System.Globalization;
using System.Numerics;
using Meitou.Data.Ui;

namespace Meitou.Nitoryu;

/// <summary>
/// The colours the original's texts take from <c>kenshi_colours.xml</c> (the game's palette as Meitou loaded it, a skin mod's included), each
/// with the original's default for a key the file lacks: headings <c>Main</c>, mark names <c>Good</c>, the window title <c>Title</c>, and the
/// ranks <c>Greyed</c> (locked) and <c>ItemGrade1</c> to <c>ItemGrade5</c>. As inline <c>#rrggbb</c> tags; host thread.
/// </summary>
static class UiColours
{
    /// <summary>The rank colours' keys and the original's defaults: index 0 a rank not reached, 1 to 5 the ranks.</summary>
    static readonly (string Key, string Default)[] RankKeys =
    [
        ("Greyed", "444444"), ("ItemGrade1", "d9ccbf"), ("ItemGrade2", "4099b3"), ("ItemGrade3", "66fc80"), ("ItemGrade4", "fceb0d"),
        ("ItemGrade5", "e60000"),
    ];

    /// <summary>The heading colour tag (<c>Main</c>, <c>#afa68b</c>).</summary>
    public static string Heading => Tag("Main", "afa68b");

    /// <summary>A mark name's colour tag (<c>Good</c>, <c>#a8b774</c>).</summary>
    public static string Good => Tag("Good", "a8b774");

    /// <summary>The window titles' colour tag (<c>Title</c>).</summary>
    public static string Title => Tag("Title", "492620");

    /// <summary>The fight value's lower-than-stored colour (the original's <c>#FF5040</c>).</summary>
    public const string Lower = "#FF5040";

    /// <summary>The next-level percent's grey (the original's <c>#767676</c>).</summary>
    public const string Percent = "#767676";

    /// <summary>The game's plain text colour (<c>Secondary</c>).</summary>
    public static Vector4 Ink => MyGuiColours.Ink;

    /// <summary>
    /// The colour tag of rank <paramref name="rank"/> (0 = greyed, 1 to 5, others clamped), empty when <paramref name="on"/> is false
    /// (<c>[Stats] rank_colours=0</c>: the game's default text colour).
    /// </summary>
    public static string Rank(int rank, bool on)
    {
        if (!on) return "";

        var (key, fallback) = RankKeys[Math.Clamp(rank, 0, RankKeys.Length - 1)];
        return Tag(key, fallback);
    }

    /// <summary>The palette colour <paramref name="key"/> (else <paramref name="fallback"/>, rrggbb) as a <c>#rrggbb</c> tag.</summary>
    static string Tag(string key, string fallback)
    {
        var c = MyGuiColours.Parse(MyGuiColours.Named(key, fallback), Vector4.One);
        return "#" + Byte(c.X) + Byte(c.Y) + Byte(c.Z);
    }

    static string Byte(float v) => ((int)MathF.Round(Math.Clamp(v, 0, 1) * 255)).ToString("x2", CultureInfo.InvariantCulture);
}
