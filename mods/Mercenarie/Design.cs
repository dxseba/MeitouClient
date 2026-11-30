using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Meitou.Mercenarie;

/// <summary>
/// The original board's design units (README "Contract board"): a 1536 by 928 window, every place and size times one scale s, rounded,
/// s = min((screen height - 48) / 928, (screen width - 32) / 1536), and above 0.85 s becomes max(0.85 s, 0.85).
/// </summary>
readonly record struct Design(float S)
{
    public const float Width = 1536, Height = 928;

    /// <summary>
    /// The text fonts: the game's standard font for the board's texts (the original's own serif fonts cannot be loaded by a mod) and its
    /// painted capitals for the brand and the title; their pixel heights.
    /// </summary>
    public const string Font = "Kenshi_StandardFont_Medium", Capitals = "Kenshi_PaintedTextFont_Medium";

    const float FontPixels = 20, CapitalPixels = 25;

    public static Design For(UiRect screen)
    {
        float s = Math.Min((screen.Height - 48) / Height, (screen.Width - 32) / Width);
        if (s > 0.85f) s = Math.Max(0.85f * s, 0.85f);

        return new Design(Math.Max(s, 0.3f));
    }

    /// <summary>A design length in pixels, rounded as the original's.</summary>
    public float Px(float units) => MathF.Floor(units * S + 0.5f);

    public UiPlacement At(float x, float y, float w, float h) => new(Px(w), Px(h), Left: Px(x), Top: Px(y));

    /// <summary>The text scale of a font <paramref name="pixels"/> high in design units.</summary>
    public float Text(float pixels) => pixels * S / FontPixels;

    /// <summary>The text scale of <see cref="Capitals"/> <paramref name="pixels"/> high in design units.</summary>
    public float Capital(float pixels) => pixels * S / CapitalPixels;
}
