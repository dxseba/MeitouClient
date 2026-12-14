using System.Globalization;
using System.Numerics;

namespace Meitou.LiveXpBars;

/// <summary>
/// The bars' colours: <c>#RRGGBB</c> texts, the original's fallbacks for <c>skin</c> and <c>auto</c>, and the level steps (<c>Level0</c> to
/// <c>Above100</c>) a value is coloured by.
/// </summary>
static class Palette
{
    /// <summary>
    /// The highest value coloured on the ten-point steps; from it <c>Level100</c>.
    /// </summary>
    const float HundredFrom = 99.5f;

    /// <summary>
    /// The value from which <c>Above100</c> applies.
    /// </summary>
    const float AboveFrom = 100.5f;

    /// <summary>
    /// The shipped level colours (<c>Level0</c> to <c>Above100</c>, the defaults ini and the plugin's table).
    /// </summary>
    public static readonly string[] Defaults =
        ["#8C3A3A", "#A34A42", "#B25E42", "#BE7644", "#C79149", "#CBAA52", "#C2B25A", "#AEB25E", "#96AC5F", "#7EA560", "#6C9E63", "#9A7BC8"];

    /// <summary>
    /// The name and plain colour without a palette (the plugin's fallback, #EBE5D1).
    /// </summary>
    public static readonly Vector4 TextFallback = Hex(0xEBE5D1);

    /// <summary>
    /// The setup hint's colour without a palette (the plugin's fallback, #B3B3AD).
    /// </summary>
    public static readonly Vector4 HintFallback = Hex(0xB3B3AD);

    /// <summary>
    /// A <c>#RRGGBB</c> text's colour; null for anything else (<c>skin</c>, <c>auto</c>, <c>value</c>, a typo).
    /// </summary>
    public static Vector4? Parse(string text)
    {
        string t = text.Trim();
        if (t.Length != 7 || t[0] != '#') return null;

        return int.TryParse(t.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb) ? Hex(rgb) : null;
    }

    /// <summary>
    /// A text colour setting's colour: its <c>#RRGGBB</c>, else <paramref name="fallback"/>.
    /// </summary>
    public static Vector4 TextColour(string text, Vector4 fallback) => Parse(text) ?? fallback;

    /// <summary>
    /// The level steps of the settings' texts, a step that is not <c>#RRGGBB</c> taking its shipped colour.
    /// </summary>
    public static Vector4[] Steps(IReadOnlyList<string> texts) =>
        [.. Defaults.Select((fallback, i) => Parse(i < texts.Count ? texts[i] : "") ?? Parse(fallback)!.Value)];

    /// <summary>
    /// The colour of <paramref name="value"/> (a level, or a progress in per cent): below 99.5 the step of its ten (blended towards the next one
    /// when smooth), from 99.5 <c>Level100</c>, from 100.5 <c>Above100</c>; below 0 <c>Level0</c>.
    /// </summary>
    public static Vector4 Of(IReadOnlyList<Vector4> steps, float value, bool smooth)
    {
        if (!(value >= 0)) return steps[0];
        if (value >= AboveFrom) return steps[11];
        if (value >= HundredFrom) return steps[10];

        int i = Math.Min((int)(value / 10), 9);
        if (!smooth) return steps[i];

        float t = (value - i * 10) / 10;
        return Vector4.Lerp(steps[i], steps[i + 1], t);
    }

    /// <summary>
    /// An opaque colour of a 0xRRGGBB number.
    /// </summary>
    static Vector4 Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1);
}
