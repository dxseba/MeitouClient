using Meitou.Game.Host.Input;

namespace Meitou.Nitoryu;

/// <summary>
/// <c>[UI] hotkey</c> (empty as shipped: none): lower-cased, Alt when it contains "alt", Shift when it contains "shift", the key the text after
/// the last <c>+</c> (the whole text without one), which must be one letter or digit; anything else is no key. The original ignores Ctrl and asks
/// Alt and Shift to be exactly as given; the port binds that chord as the key action's default (a chord needs its modifiers exactly, Ctrl too).
/// </summary>
static class Hotkey
{
    /// <summary>The binding of <paramref name="text"/>; null for none.</summary>
    public static Binding? Parse(string text)
    {
        string lower = text.Trim().ToLowerInvariant();
        int plus = lower.LastIndexOf('+');
        string key = plus >= 0 ? lower[(plus + 1)..] : lower;
        if (key.Length != 1 || !char.IsAsciiLetterOrDigit(key[0])) return null;

        var modifiers = KeyModifiers.None;
        if (lower.Contains("alt", StringComparison.Ordinal)) modifiers |= KeyModifiers.Alt;
        if (lower.Contains("shift", StringComparison.Ordinal)) modifiers |= KeyModifiers.Shift;

        var binding = Binding.Of(KeyOf(key[0]));
        return modifiers == KeyModifiers.None ? binding : binding.With(modifiers);
    }

    static Key KeyOf(char c) => char.IsAsciiDigit(c) ? Key.D0 + (c - '0') : Key.A + (c - 'a');
}
