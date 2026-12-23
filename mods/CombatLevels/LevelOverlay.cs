using System.Globalization;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.CombatLevels;

/// <summary>
/// A level over a head: its screen point (the text's centre), text, colour, text scale and whether a box is drawn behind it.
/// </summary>
readonly record struct Overhead(Vector2 At, string Text, Vector4 Colour, float Scale, bool Boxed);

/// <summary>
/// The level by the pointer: the pointer, the name (null: none), the level's text and colour, the text scale.
/// </summary>
sealed record PointerLevel(Vector2 Pointer, string? Name, string Text, Vector4 Colour, float Scale);

/// <summary>
/// Once a frame on the host's thread (<c>AddFrame</c>): tells the scan whose levels are wanted and picks what the overlay draws (<b>Verified</b>,
/// the original's <c>nearbyPass</c> and <c>hoverPass</c>).
/// <list type="bullet">
/// <item>Over heads: with a selected player character, every living character within Radius metres (ten world units each) of it, at most 256
/// nearest; your own with "Your characters" on, the rest with "Everyone else" on. "Lvl. N" (whole levels cut down) or "Lvl. N.NN", centred at
/// the name-tag point, in the colour of its gap to yours; your own characters' at Size over your characters, the rest at Size over heads.</item>
/// <item>By the pointer: the living character under it, "level-N" (cut down), its name before it with Name by the pointer on.</item>
/// </list>
/// Your level is the selected player character's true level; that character's own colour is always yellow. With Max Combat Lvl. 127 on, your
/// characters' levels and yours (for the colours) are shown at 127.50 at most.
/// </summary>
sealed class LevelOverlay(LevelBoard board, LevelSettings settings)
{
    /// <summary>
    /// The most levels over heads (the original's sphere query).
    /// </summary>
    const int MaxOverheads = 256;

    /// <summary>
    /// World units to the metre.
    /// </summary>
    const float UnitsPerMetre = 10;

    /// <summary>
    /// The most characters of a name by the pointer (the original's buffer).
    /// </summary>
    const int NameLength = 54;

    /// <summary>
    /// The selected player character at the last frame; null when none is.
    /// </summary>
    public CharacterId? Me { get; private set; }

    /// <summary>
    /// Its levels at the last frame; null when none are known.
    /// </summary>
    public Levels? Mine { get; private set; }

    /// <summary>
    /// The levels over heads of the last frame.
    /// </summary>
    public IReadOnlyList<Overhead> Overheads { get; private set; } = [];

    /// <summary>
    /// The level by the pointer of the last frame; null when none shows.
    /// </summary>
    public PointerLevel? Pointer { get; private set; }

    /// <summary>
    /// Tells the scan whose levels are wanted and picks this frame's levels over heads and by the pointer.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        var snapshot = frame.Snapshot;
        var me = MeOf(frame, snapshot);
        Me = me?.Id;
        board.Interest = new Interest(me?.Id, me?.Position ?? default, settings.Radius * UnitsPerMetre, frame.Shown, frame.Hovered);
        if (PortNetwork.Peer.Replica(frame))
        {
            if (snapshot.Extra<LevelPacket>() is { } packet) board.Levels = packet.Rows;
            else board.Clear();
        }
        var levels = board.Levels;
        Mine = me is not null && levels.TryGetValue(me.Id, out var mine) ? mine : null;
        Overheads = frame.UiVisible && !settings.HoverOnly && me is not null ? Collect(frame, me, levels) : [];
        Pointer = frame.UiVisible && (settings.Hover || settings.HoverOnly) ? PointerOf(frame, snapshot, levels) : null;
    }

    #region Colours

    /// <summary>
    /// A level as shown: a player character's at most 127.50 with Max Combat Lvl. 127 on.
    /// </summary>
    public float Shown(float level, bool mine) => settings.MaxCombatLevel127 && mine && level > CombatMath.ShownCap ? CombatMath.ShownCap : level;

    /// <summary>
    /// The colour of a character's level: yellow for the selected character, else by the gap of its shown level to yours.
    /// </summary>
    public Vector4 ColourOf(CharacterId id, float level, bool mine, float? reference)
    {
        int range = settings.ColourRange;
        if (id == Me) return CombatMath.Colour(0, range);

        float yours = reference ?? 0;
        if (settings.MaxCombatLevel127 && yours > CombatMath.ShownCap) yours = CombatMath.ShownCap;

        return CombatMath.Colour(CombatMath.Step(Shown(level, mine), yours, range), range);
    }

    #endregion

    /// <summary>
    /// The HUD's shown character when it is the player's, else the first selected player character.
    /// </summary>
    static CharacterSnapshot? MeOf(ModFrame frame, WorldSnapshot snapshot)
    {
        if (frame.Shown is { } shown && Find(snapshot, shown) is { IsPlayer: true } lead) return lead;

        foreach (var id in frame.Selected)
        {
            if (Find(snapshot, id) is { IsPlayer: true } selected) return selected;
        }

        return null;
    }

    /// <summary>
    /// The character <paramref name="id"/> on screen; null when it is not.
    /// </summary>
    static CharacterSnapshot? Find(WorldSnapshot snapshot, CharacterId id)
    {
        foreach (var c in snapshot.Characters)
        {
            if (c.Id == id) return c;
        }

        return null;
    }

    /// <summary>
    /// The levels over the heads within the radius of <paramref name="me"/>, nearest first.
    /// </summary>
    List<Overhead> Collect(ModFrame frame, CharacterSnapshot me, IReadOnlyDictionary<CharacterId, Levels> levels)
    {
        float reach = settings.Radius * UnitsPerMetre;
        var near = new List<(CharacterSnapshot Character, float Level, float Distance)>();
        foreach (var c in frame.Snapshot.Characters)
        {
            if (!(c.IsPlayer ? settings.NameTags : settings.Nearby) || !levels.TryGetValue(c.Id, out var level)) continue;

            float distance = Vector3.Distance(c.Position, me.Position);
            if (distance <= reach) near.Add((c, level.True, distance));
        }

        near.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var shown = new List<Overhead>();
        bool remote = PortNetwork.Peer.Replica(frame);
        float spacing = MathF.Max(34, frame.ScreenSize.Y * 0.036f);
        foreach (var (c, level, _) in near.Take(MaxOverheads))
        {
            if (TagPoint(frame, c) is not { } at) continue;
            if (remote)
            {
                // Leave the native name, peer name and rising damage visible.
                at.Y -= spacing * 1.5f;
                for (int row = 0; row < 3 && shown.Any(other =>
                    MathF.Abs(other.At.X - at.X) < spacing * 2 && MathF.Abs(other.At.Y - at.Y) < spacing - 1); row++)
                    at.Y -= spacing;
                if (at.Y < spacing / 2) continue;
            }
            shown.Add(OverheadOf(c, level, at));
        }

        return shown;
    }

    /// <summary>
    /// The screen point of the character's name tag; null behind the camera or far off the screen (the original's -200 to 20000).
    /// </summary>
    static Vector2? TagPoint(ModFrame frame, CharacterSnapshot c)
    {
        if (frame.Project(c.Position + new Vector3(0, c.TagHeight, 0)) is not { } at) return null;

        return at.X > -200 && at.X < 20000 && at.Y > -200 && at.Y < 20000 ? at : null;
    }

    /// <summary>
    /// The level over a character's head.
    /// </summary>
    Overhead OverheadOf(CharacterSnapshot c, float level, Vector2 at)
    {
        float shown = Shown(level, c.IsPlayer);
        string number = settings.OverheadDecimals
            ? CombatMath.TwoDecimals(shown)
            : (CombatMath.Hundredths(shown) / 100).ToString(CultureInfo.InvariantCulture);
        float scale = (c.IsPlayer ? settings.SquadSize : settings.OverheadSize) / 100f;
        bool boxed = c.IsPlayer ? settings.SquadBackground : settings.NpcBackground;
        return new Overhead(at, "Lvl. " + number, ColourOf(c.Id, level, c.IsPlayer, Mine?.True), scale, boxed);
    }

    /// <summary>
    /// The level of the living character under the pointer; null when none.
    /// </summary>
    PointerLevel? PointerOf(ModFrame frame, WorldSnapshot snapshot, IReadOnlyDictionary<CharacterId, Levels> levels)
    {
        if (frame.Hovered is not { } id || Find(snapshot, id) is not { } c || !levels.TryGetValue(id, out var level)) return null;

        long whole = (long)Shown(level.True, c.IsPlayer);
        var colour = Me is null ? CombatMath.Colour(0, settings.ColourRange) : ColourOf(id, level.True, c.IsPlayer, Mine?.True);
        string? name = settings.HoverName && c.Name.Length > 0 ? NameText(c.Name) : null;
        return new PointerLevel(frame.Pointer, name, "level-" + whole.ToString(CultureInfo.InvariantCulture), colour, settings.HoverSize / 100f);
    }

    /// <summary>
    /// The name as drawn: its first characters, a '#' doubled so it is not read as a colour.
    /// </summary>
    static string NameText(string name) =>
        (name.Length > NameLength ? name[..NameLength] : name).Replace("#", "##", StringComparison.Ordinal);
}
