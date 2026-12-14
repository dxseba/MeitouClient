using Meitou.Game.Ui;

namespace Meitou.Nitoryu;

/// <summary>
/// Word wrap for a mod's labels (an overlay or screen node draws one line): a text broken at spaces into lines no wider than a width, measured as
/// the painter draws it (<see cref="UiFrameContext.Measure"/>); without a painter a character counts 7 pixels at the text scale. Cached by text,
/// font, scale and width. Host thread.
/// </summary>
sealed class TextWrap
{
    const int MaxCached = 512;

    readonly Dictionary<(string Text, string Font, float Scale, int Width), string[]> _cache = [];

    /// <summary>The lines of <paramref name="text"/> in <paramref name="font"/> at <paramref name="scale"/>, each within <paramref name="width"/>.</summary>
    public string[] Lines(UiFrameContext frame, string text, string font, float scale, float width)
    {
        var key = (text, font, scale, (int)width);
        if (_cache.TryGetValue(key, out var lines)) return lines;

        if (_cache.Count >= MaxCached) _cache.Clear();
        lines = Break(frame, text, font, scale, width);
        _cache[key] = lines;
        return lines;
    }

    /// <summary>The height of a line in <paramref name="font"/> at <paramref name="scale"/> (16 pixels times the scale without a painter).</summary>
    public static float LineHeight(UiFrameContext frame, string font, float scale)
    {
        float h = frame.Measure("Ag", font, scale).Y;
        return h > 0 ? h : 16 * scale;
    }

    static string[] Break(UiFrameContext frame, string text, string font, float scale, float width)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Width(frame, longer, font, scale) > width)
            {
                lines.Add(line);
                longer = word;
            }

            line = longer;
        }

        if (line.Length > 0 || lines.Count == 0) lines.Add(line);
        return [.. lines];
    }

    static float Width(UiFrameContext frame, string text, string font, float scale)
    {
        float w = frame.Measure(text, font, scale).X;
        return w > 0 ? w : text.Length * 7 * scale;
    }
}
