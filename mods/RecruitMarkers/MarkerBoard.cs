using System.Collections.Frozen;
using System.Numerics;
using Meitou.Simulation;

namespace Meitou.RecruitMarkers;

/// <summary>
/// The markers a character gets, as the last scan found them (settings applied): the recruit marker (unique or ordinary), the coin, the star.
/// </summary>
readonly record struct MarkerFact(bool Recruit, bool Unique, bool Trader, bool Leader);

/// <summary>
/// What the tick's scan (<see cref="FactScan"/>) and the host's frame (<see cref="MarkerLayout"/>) share across threads: the scan publishes the
/// characters' markers, the frame the camera's centre the scan measures from. Lives as long as the mod; each world's scan starts it afresh.
/// </summary>
sealed class MarkerBoard
{
    /// <summary>
    /// A point given whole from one thread to the other.
    /// </summary>
    sealed record Point(Vector3 At);

    /// <summary>
    /// The published markers.
    /// </summary>
    volatile FrozenDictionary<CharacterId, MarkerFact> _facts = FrozenDictionary<CharacterId, MarkerFact>.Empty;

    /// <summary>
    /// The published camera centre.
    /// </summary>
    volatile Point? _centre;

    /// <summary>
    /// The characters with a marker, by id (written by the tick, read on the host's thread).
    /// </summary>
    public FrozenDictionary<CharacterId, MarkerFact> Facts
    {
        get => _facts;
        set => _facts = value;
    }

    /// <summary>
    /// The camera's centre at the last frame; null before the first.
    /// </summary>
    public Vector3? Centre
    {
        get => _centre?.At;
        set => _centre = value is { } at ? new Point(at) : null;
    }

    /// <summary>
    /// Forgets the last world's markers (a new world's ids may name other characters).
    /// </summary>
    public void Clear() => _facts = FrozenDictionary<CharacterId, MarkerFact>.Empty;
}
