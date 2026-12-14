using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.RecruitMarkers;

/// <summary>
/// The three marker pictures.
/// </summary>
enum MarkerKind
{
    /// <summary>
    /// The speech bubble over a recruitable character.
    /// </summary>
    Recruit,

    /// <summary>
    /// The coins over a trader.
    /// </summary>
    Coin,

    /// <summary>
    /// The star over a squad leader.
    /// </summary>
    Star,
}

/// <summary>
/// One marker to draw: its picture, its box in screen pixels, its colour and its opacity.
/// </summary>
readonly record struct DrawnMarker(MarkerKind Kind, UiRect Box, Vector4 Colour, float Alpha);

/// <summary>
/// Lays the markers out once a frame on the host's thread (<c>AddFrame</c>; <b>Verified</b>, DLL decompile, its draw step). While the show gate
/// is open (Enabled, and Show key NONE or the show key held: the game's Highlight key, Alt as the original's default, or the mod's own key), the
/// characters with a marker within the marker distance of the camera's centre get theirs, nearest first, until the markers drawn reach the
/// limit (a character's recruit marker is drawn even past it, its coin and star only below it). A character's markers stand in one row centred
/// over its head, 4 pixels apart and 4 above the head point, bottoms aligned: recruit marker and coin Marker size wide and 36/38 of that high,
/// the star Leader star size square. Off-screen points are skipped.
/// </summary>
sealed class MarkerLayout(MarkerBoard board, MarkerSettings settings)
{
    /// <summary>
    /// Pixels between markers and above the head point; the recruit and coin pictures' height over width; the pulse's period.
    /// </summary>
    const float Gap = 4, IconAspect = 36f / 38f, PulsePeriodMs = 1600;

    /// <summary>
    /// The original's fallback colours of a colour setting that does not read as #RRGGBB.
    /// </summary>
    static readonly Vector4 UniqueFallback = new(1, 0.957f, 0.6f, 1), GenericFallback = new(1, 0.745f, 0.4f, 1),
        TraderFallback = new(0.5f, 0.88f, 1, 1), LeaderFallback = new(1, 0.85f, 0.25f, 1);

    /// <summary>
    /// The mod's own show key; null until installed.
    /// </summary>
    ModKeyAction? _key;

    /// <summary>
    /// The markers of the last frame.
    /// </summary>
    public IReadOnlyList<DrawnMarker> Drawn { get; private set; } = [];

    /// <summary>
    /// Adds the show key and the frame callback.
    /// </summary>
    public void Install(ModContext context)
    {
        // A mod may not default to Alt, so the game's Highlight key (Alt) opens the gate too; the mod's own key is unbound until the player binds it.
        _key = context.AddKeyAction("show", "Show key", _ => { });
        context.AddFrame(Frame);
    }

    /// <summary>
    /// Gives the scan the camera's centre and lays out the markers while the gate is open.
    /// </summary>
    void Frame(ModFrame frame)
    {
        board.Centre = frame.CameraTarget;
        bool open = settings.Enabled && frame.UiVisible
            && (settings.HoldKey == MarkerSettings.Always || frame.Highlight || _key?.Held == true);
        Drawn = open ? Layout(frame) : [];
    }

    /// <summary>
    /// The markers of the nearest characters, up to the limit.
    /// </summary>
    List<DrawnMarker> Layout(ModFrame frame)
    {
        var drawn = new List<DrawnMarker>();
        var facts = board.Facts;
        if (facts.Count == 0) return drawn;

        var colours = new Palette(settings);
        foreach (var (character, fact) in Nearest(frame, facts))
        {
            if (drawn.Count >= settings.MaxMarkers) break;

            if (Head(frame, character) is { } at) AddRow(drawn, fact, at, colours);
        }

        return drawn;
    }

    /// <summary>
    /// The characters on screen with a marker within the marker distance (world units, as the original compares it), nearest first.
    /// </summary>
    List<(CharacterSnapshot Character, MarkerFact Fact)> Nearest(ModFrame frame, IReadOnlyDictionary<CharacterId, MarkerFact> facts)
    {
        var centre = frame.CameraTarget;
        var near = new List<(CharacterSnapshot Character, MarkerFact Fact, float Distance)>();
        foreach (var c in frame.Snapshot.Characters)
        {
            if (!facts.TryGetValue(c.Id, out var fact)) continue;

            float distance = Vector3.Distance(c.Position, centre);
            if (distance <= settings.MaxDistance) near.Add((c, fact, distance));
        }

        near.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        return near.ConvertAll(n => (n.Character, n.Fact));
    }

    /// <summary>
    /// The screen point the markers hang over: the top of the character's hull (its name tag's height less 5) plus Height above the head, in
    /// centimetres; null off the screen.
    /// </summary>
    Vector2? Head(ModFrame frame, CharacterSnapshot c)
    {
        float height = c.TagHeight - 5 + settings.HeightAboveHead / 10f;
        if (frame.Project(c.Position + new Vector3(0, height, 0)) is not { } at) return null;

        var screen = frame.ScreenSize;
        return at.X >= 0 && at.Y >= 0 && at.X <= screen.X && at.Y <= screen.Y ? at : null;
    }

    /// <summary>
    /// One character's row of markers over <paramref name="at"/>, as many as the limit allows.
    /// </summary>
    void AddRow(List<DrawnMarker> drawn, MarkerFact fact, Vector2 at, Palette colours)
    {
        bool recruit = fact.Recruit;
        bool coin = fact.Trader && drawn.Count + (recruit ? 1 : 0) < settings.MaxMarkers;
        bool star = fact.Leader && drawn.Count + (recruit ? 1 : 0) + (coin ? 1 : 0) < settings.MaxMarkers;
        float size = settings.IconSize, leader = settings.LeaderSize, iconHeight = size * IconAspect;
        int icons = (recruit ? 1 : 0) + (coin ? 1 : 0) + (star ? 1 : 0);
        if (icons == 0) return;

        float width = (recruit ? size : 0) + (coin ? size : 0) + (star ? leader : 0) + (icons - 1) * Gap;
        float x = at.X - width / 2, iconTop = at.Y - iconHeight - Gap;
        float alpha = settings.Alpha;
        if (recruit)
        {
            float pulse = fact.Unique && settings.PulseUnique ? Pulse() : 1;
            drawn.Add(new(MarkerKind.Recruit, new(x, iconTop, size, iconHeight), fact.Unique ? colours.Unique : colours.Generic, alpha * pulse));
            x += size + Gap;
        }

        if (coin)
        {
            drawn.Add(new(MarkerKind.Coin, new(x, iconTop, size, iconHeight), colours.Trader, alpha));
            x += size + Gap;
        }

        if (star) drawn.Add(new(MarkerKind.Star, new(x, at.Y - leader - Gap, leader, leader), colours.Leader, alpha));
    }

    /// <summary>
    /// The unique marker's pulse: its opacity swings between 0.55 and 1 of the setting's once every 1.6 s.
    /// </summary>
    static float Pulse()
    {
        float phase = Environment.TickCount64 % (long)PulsePeriodMs / PulsePeriodMs;
        return 0.55f + 0.45f * (0.5f + 0.5f * MathF.Sin(2 * MathF.PI * phase));
    }

    /// <summary>
    /// The colour settings read once a frame.
    /// </summary>
    readonly struct Palette(MarkerSettings s)
    {
        public Vector4 Unique { get; } = MarkerSettings.Colour(s.UniqueColour, UniqueFallback);

        public Vector4 Generic { get; } = MarkerSettings.Colour(s.GenericColour, GenericFallback);

        public Vector4 Trader { get; } = MarkerSettings.Colour(s.TraderColour, TraderFallback);

        public Vector4 Leader { get; } = MarkerSettings.Colour(s.LeaderColour, LeaderFallback);
    }
}
