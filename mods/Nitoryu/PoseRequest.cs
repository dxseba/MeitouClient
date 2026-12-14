using System.Collections.Concurrent;
using Meitou.Simulation;

namespace Meitou.Nitoryu;

/// <summary>
/// The pose modes the game side sends (the original's per-frame request): 0 mirror (guard or idle with blades), 1 hold (the left arm keeps its
/// guard), 2 swap (the strike played left-handed), 3 twin (both blades swing), 4 block, 5 lefty (the whole body mirrored).
/// </summary>
enum PoseMode : byte
{
    Mirror = 0,
    Hold = 1,
    Swap = 2,
    Twin = 3,
    Block = 4,
    Lefty = 5,
}

/// <summary>
/// What one character's pose needs from the game, made by <see cref="PoseDriver"/> once a tick (display only): the original's request of its
/// game-thread driver. Times are ages in game seconds at <see cref="Tick"/>; the pose adds the game time since it first saw the request.
/// </summary>
readonly record struct PoseRequest
{
    /// <summary>
    /// The world tick the request was made at.
    /// </summary>
    public long Tick { get; init; }

    /// <summary>
    /// The pose mode, and whether the arms mirror at all (false: a character no longer dual, only its last clip plays).
    /// </summary>
    public PoseMode Mode { get; init; }

    /// <summary>
    /// See <see cref="Mode"/>.
    /// </summary>
    public bool Mirrors { get; init; }

    /// <summary>
    /// In its combat stance (the game's <c>_isInCombatMode</c>).
    /// </summary>
    public bool Armed { get; init; }

    /// <summary>
    /// Moving, running, its speed and its run speed (units a second), and for how long it has been running (seconds).
    /// </summary>
    public bool Moving { get; init; }

    /// <summary>
    /// See <see cref="Moving"/>.
    /// </summary>
    public bool Running { get; init; }

    /// <summary>
    /// See <see cref="Moving"/>.
    /// </summary>
    public float Speed { get; init; }

    /// <summary>
    /// See <see cref="Moving"/>.
    /// </summary>
    public float RunSpeed { get; init; }

    /// <summary>
    /// See <see cref="Moving"/>.
    /// </summary>
    public float RunSeconds { get; init; }

    /// <summary>
    /// Under foreign control (carried or carrying).
    /// </summary>
    public bool Foreign { get; init; }

    /// <summary>
    /// The Dual Wielding rank (1 to 5; 0 none) and the run stance (1 to 4, 4: the trail only).
    /// </summary>
    public int Rank { get; init; }

    /// <summary>
    /// See <see cref="Rank"/>.
    /// </summary>
    public int RunStance { get; init; }

    /// <summary>
    /// The move's clip laid over its track (<see cref="ClipTable"/> index, -1 none), the technique's progress (0 to 1) and its rate (a second).
    /// </summary>
    public int AttackClip { get; init; }

    /// <summary>
    /// See <see cref="AttackClip"/>.
    /// </summary>
    public float Progress { get; init; }

    /// <summary>
    /// See <see cref="AttackClip"/>.
    /// </summary>
    public float ProgressRate { get; init; }

    /// <summary>
    /// The one-shot clip (-1 none), its start (a sequence number, a new one restarts it) and its age; the mode it started in.
    /// </summary>
    public int Clip { get; init; }

    /// <summary>
    /// See <see cref="Clip"/>.
    /// </summary>
    public int ClipSeq { get; init; }

    /// <summary>
    /// See <see cref="Clip"/>.
    /// </summary>
    public float ClipAge { get; init; }

    /// <summary>
    /// See <see cref="Clip"/>.
    /// </summary>
    public PoseMode ClipMode { get; init; }

    /// <summary>
    /// Raised when a hit lands through a block: the block clip yields.
    /// </summary>
    public int YieldSeq { get; init; }

    /// <summary>
    /// The second blade's last parry (its age, and its tick for the kept pose's pick); negative ages: none in the last second.
    /// </summary>
    public float ParryAge { get; init; }

    /// <summary>
    /// See <see cref="ParryAge"/>.
    /// </summary>
    public long ParryTick { get; init; }

    /// <summary>
    /// The reaction the layers yield to (0 none, 1 stagger, 2 down; 0 with <c>yield_to_reactions</c> off), and whether the fighter is down.
    /// </summary>
    public byte Reaction { get; init; }

    /// <summary>
    /// See <see cref="Reaction"/>.
    /// </summary>
    public bool Down { get; init; }
}

/// <summary>
/// The requests of the characters the pose engine works on, by character (written by the simulation's serial update, read by the renderer's
/// pose threads), and the draw key's character.
/// </summary>
static class PoseRequests
{
    /// <summary>
    /// The live requests.
    /// </summary>
    public static readonly ConcurrentDictionary<CharacterId, PoseRequest> Table = new();

    /// <summary>
    /// The bits of a draw key above the character's (the world epoch, and the host's hidden and pending copies).
    /// </summary>
    const long CharacterBits = (1L << 53) - 1;

    /// <summary>
    /// The character a renderer key names: the host's draw key is ((slot &lt;&lt; 32 | generation) + 1), with flag bits above bit 52.
    /// </summary>
    public static CharacterId Character(long key)
    {
        long v = (key & CharacterBits) - 1;
        return new CharacterId((int)(v >> 32), (int)(uint)v);
    }
}
