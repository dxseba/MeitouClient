using System.Globalization;
using System.Numerics;

namespace Meitou.CharacterInspector;

/// <summary>
/// The original's display rules (<c>UiText.h</c>, <c>ResistDisplay.h</c>): a fraction times 100 shown capped to 0..100 and rounded; the
/// mitigation estimate the average of the three capped percentages; bands 0-33 red, 34-66 orange, 67-100 green, which pick both the text
/// colour and the silhouette picture.
/// </summary>
static class Display
{
    /// <summary>
    /// Section headers and the window's ordinary text.
    /// </summary>
    public static readonly Vector4 Header = new(.92f, .90f, .82f, 1);

    /// <summary>
    /// Muted text ("None - unprotected").
    /// </summary>
    public static readonly Vector4 Muted = new(.70f, .70f, .68f, 1);

    /// <summary>
    /// The red band.
    /// </summary>
    static readonly Vector4 Red = new(.95f, .32f, .28f, 1);

    /// <summary>
    /// The orange band.
    /// </summary>
    static readonly Vector4 Orange = new(1f, .68f, .28f, 1);

    /// <summary>
    /// The green band.
    /// </summary>
    static readonly Vector4 Green = new(.40f, .85f, .38f, 1);

    /// <summary>
    /// A fraction as a percentage capped to 0..100.
    /// </summary>
    public static float Percent(float fraction) => Math.Clamp(fraction * 100, 0, 100);

    /// <summary>
    /// The mitigation estimate of a protection: the average of its three capped percentages.
    /// </summary>
    public static float Mitigation(Resists r) => Math.Min(100, (Percent(r.Cut) + Percent(r.Blunt) + Percent(r.Pierce)) / 3);

    /// <summary>
    /// A percentage (0..100) as "N%", rounded.
    /// </summary>
    public static string PercentText(float percent) => Whole(Math.Clamp(percent, 0, 100)) + "%";

    /// <summary>
    /// A number rounded to a whole one, as text.
    /// </summary>
    public static string Whole(float value) => MathF.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>
    /// The band colour of a percentage.
    /// </summary>
    public static Vector4 Colour(float percent) => percent <= 33 ? Red : percent <= 66 ? Orange : Green;

    /// <summary>
    /// The band's picture name part of a percentage.
    /// </summary>
    public static string Band(float percent) => percent <= 33 ? "red" : percent <= 66 ? "orange" : "green";

    /// <summary>
    /// A catalogue text in the original's printf form with its one value put in (<c>%s</c> or <c>%.0f</c>) and <c>%%</c> as "%".
    /// </summary>
    public static string Format(string format, string value)
    {
        int at = format.IndexOf("%s", StringComparison.Ordinal);
        int length = 2;
        if (at < 0)
        {
            at = format.IndexOf("%.0f", StringComparison.Ordinal);
            length = 4;
        }

        string filled = at < 0 ? format : string.Concat(format.AsSpan(0, at), value, format.AsSpan(at + length));
        return filled.Replace("%%", "%", StringComparison.Ordinal);
    }
}
