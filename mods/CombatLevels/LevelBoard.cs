using System.Collections.Frozen;
using System.Numerics;
using Meitou.Simulation;

namespace Meitou.CombatLevels;

/// <summary>
/// A character's levels: the true one (trained stats) and, for those the stats line or the colours need it for, the one now (gear and injuries).
/// </summary>
readonly record struct Levels(float True, float? Now);

/// <summary>
/// Whose levels the frame wants: the selected player character and where it stands, the character the HUD shows and the one under the pointer,
/// and the radius round the selected one (world units).
/// </summary>
sealed record Interest(CharacterId? Me, Vector3 Centre, float Reach, CharacterId? Shown, CharacterId? Hovered);

/// <summary>
/// What the tick (<see cref="LevelScan"/>) and the host's frame (<see cref="LevelOverlay"/>) share across threads, each value given whole. Lives as
/// long as the mod; each world's scan starts it afresh.
/// </summary>
sealed class LevelBoard
{
    /// <summary>
    /// The published levels.
    /// </summary>
    volatile FrozenDictionary<CharacterId, Levels> _levels = FrozenDictionary<CharacterId, Levels>.Empty;

    /// <summary>
    /// The published interest.
    /// </summary>
    volatile Interest? _interest;

    /// <summary>
    /// The levels of the living characters the last scan read, by id (written by the tick).
    /// </summary>
    public FrozenDictionary<CharacterId, Levels> Levels
    {
        get => _levels;
        set => _levels = value;
    }

    /// <summary>
    /// What the last frame wanted (written by the host); null before the first.
    /// </summary>
    public Interest? Interest
    {
        get => _interest;
        set => _interest = value;
    }

    /// <summary>
    /// Forgets the last world's levels (a new world's ids may name other characters).
    /// </summary>
    public void Clear() => _levels = FrozenDictionary<CharacterId, Levels>.Empty;
}
