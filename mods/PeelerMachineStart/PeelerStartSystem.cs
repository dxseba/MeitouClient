using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace Meitou.PeelerMachineStart;

/// <summary>
/// The start's one-shot actions. Armed by a new game whose player squad comes from the Peeler start; once the character editor is confirmed it looks
/// for a free Peeler Machine near the player's character every tick for about 20 seconds of game time, puts the character in it (locked), sets the
/// time to 22:45 and blood to 50, then cuts the first knock-out it sees short.
/// </summary>
sealed class PeelerStartSystem(Action<string> log) : IWorldReady
{
    /// <summary>
    /// The original's game start (<c>PeelerMachineStart.mod</c>).
    /// </summary>
    const string StartId = "10-PeelerMachineStart.mod";

    /// <summary>
    /// The start's squad template.
    /// </summary>
    const string SquadId = "12-PeelerMachineStart.mod";

    /// <summary>
    /// The start squad's leader, John Kenshi.
    /// </summary>
    const string LeaderId = "13-PeelerMachineStart.mod";

    /// <summary>
    /// The Peeler Machine building (Newwworld.mod).
    /// </summary>
    const string PeelerId = "96396-Newwworld.mod";

    /// <summary>
    /// How far from the character a machine is looked for, in world units.
    /// </summary>
    const float SearchRadius = 4000;

    /// <summary>
    /// Ticks of looking before giving up: 20 seconds of game time.
    /// </summary>
    const int MaxAttempts = 600;

    /// <summary>
    /// The time of day set on placing: 22:45.
    /// </summary>
    const double StartHour = 22.75;

    /// <summary>
    /// The blood set on placing.
    /// </summary>
    const float StartBlood = 50;

    /// <summary>
    /// What the first knock-out timer is cut to (game minutes).
    /// </summary>
    const float ShortKnockout = 0.00001f;

    /// <summary>
    /// Where the start is.
    /// </summary>
    enum Stage
    {
        /// <summary>
        /// Not this start, given up, or finished.
        /// </summary>
        Off,

        /// <summary>
        /// Looking for a machine.
        /// </summary>
        Looking,

        /// <summary>
        /// In the machine; waiting for the first knock-out.
        /// </summary>
        Placed,
    }

    /// <summary>
    /// The current stage.
    /// </summary>
    Stage _stage;

    /// <summary>
    /// Ticks spent looking.
    /// </summary>
    int _attempts;

    /// <summary>
    /// The character put in the machine.
    /// </summary>
    CharacterId _prisoner = CharacterId.None;

    /// <summary>
    /// Arms the start on a new game of the Peeler start; a load or import never arms it.
    /// </summary>
    public void Ready(World world, bool fromSave)
    {
        bool fresh = !fromSave && world.Start.Kind == WorldStartKind.NewGame;
        _stage = fresh && IsPeelerStart(world) ? Stage.Looking : Stage.Off;
    }

    /// <summary>
    /// One tick of the start.
    /// </summary>
    public void SlowWorld(World world)
    {
        if (_stage == Stage.Looking)
        {
            Look(world);
        }
        else if (_stage == Stage.Placed)
        {
            CutKnockout(world);
        }
    }

    /// <summary>
    /// Whether the player's squad was made by the Peeler start: its template, or its leader's record.
    /// </summary>
    static bool IsPeelerStart(World world)
    {
        if (world.Squads.Find(world.Player.Squad) is not { } squad)
        {
            return false;
        }

        return squad.TemplateId is StartId or SquadId || squad.Members.Any(m => RecordOf(world, m) == LeaderId);
    }

    /// <summary>
    /// One tick of looking: waits for the editor, then tries the nearest free machine; gives up after <see cref="MaxAttempts"/>.
    /// </summary>
    void Look(World world)
    {
        if (world.Player.InCreation || PlayerCharacter(world) is not { } player || !world.Characters.TryResolveNext(player, out int slot))
        {
            return;
        }

        if (++_attempts > MaxAttempts)
        {
            _stage = Stage.Off;
            log("could not find a nearby Peeler Machine");
            return;
        }

        if (NearestFree(world, world.Characters.Next[slot].Position) is { } peeler && world.Fixtures.Imprison(world, player, peeler))
        {
            Placed(world, player, slot);
        }
    }

    /// <summary>
    /// The character is in the machine: the clock and blood are set and the knock-out watch begins.
    /// </summary>
    void Placed(World world, CharacterId player, int slot)
    {
        ClockPatch.Request(StartHour);
        if (world.Characters.Cold(slot)?.Medical is { } medical)
        {
            medical.Blood = StartBlood;
        }

        _prisoner = player;
        _stage = Stage.Placed;
        log("your character has been placed in a Peeler Machine");
    }

    /// <summary>
    /// The first time the prisoner is knocked out, the timer is cut to almost nothing, once.
    /// </summary>
    void CutKnockout(World world)
    {
        if (!world.Characters.TryResolveNext(_prisoner, out int slot) || world.Characters.Cold(slot)?.Medical is not { } medical)
        {
            _stage = Stage.Off;
            return;
        }

        if (medical.KoTimer > 0)
        {
            medical.KoTimer = ShortKnockout;
            _stage = Stage.Off;
        }
    }

    /// <summary>
    /// The nearest Peeler Machine without an occupant within <see cref="SearchRadius"/> of <paramref name="at"/>, or null.
    /// </summary>
    static Fixture? NearestFree(World world, Vector3 at)
    {
        Fixture? best = null;
        float bestSquared = SearchRadius * SearchRadius;
        foreach (var fixture in world.Fixtures.All)
        {
            if (fixture.Kind != FixtureKind.Cage || fixture.RecordId != PeelerId || !fixture.Occupant.IsNone)
            {
                continue;
            }

            float squared = Vector3.DistanceSquared(fixture.Position, at);
            if (squared <= bestSquared)
            {
                best = fixture;
                bestSquared = squared;
            }
        }

        return best;
    }

    /// <summary>
    /// The player's character: the first selected, else the first of the active squad.
    /// </summary>
    static CharacterId? PlayerCharacter(World world)
    {
        if (world.Player.Selection.Count > 0)
        {
            return world.Player.Selection[0];
        }

        return world.Squads.Find(world.Player.Squad)?.Members.FirstOrDefault() is { IsNone: false } first ? first : null;
    }

    /// <summary>
    /// The CHARACTER record a character was made from, or empty.
    /// </summary>
    static string RecordOf(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { } cold ? cold.RecordId : "";
}
