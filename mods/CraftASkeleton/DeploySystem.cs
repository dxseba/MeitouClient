using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace Meitou.CraftASkeleton;

/// <summary>
/// Every 2 s of game time (the original's <c>UPDATE_INTERVAL</c>), each Undeployed Skeleton lying loose as a stack of one becomes a character of
/// the skeleton template in the player's active squad where it lay: named "Skeleton", it says one of the reboot lines and the chassis is used up.
/// When no squad or walkable point takes it, the chassis stays and is tried again at the next scan, as the original keeps it for a retry.
/// </summary>
sealed class DeploySystem(string template, PopulationSystem? population, DialogueSystem? dialogue, Action<string> log) : ITickSystem
{
    /// <summary>
    /// The original's chassis item (<c>TARGET_CHASSIS_STRING_ID</c>) and the name it gives the skeleton (<c>SPAWNED_STANDARD_SKELETON_NAME</c>).
    /// </summary>
    const string Chassis = "CAS_ActivatedSkeletonChassis", SkeletonName = "Skeleton";

    /// <summary>
    /// Seconds between scans (<c>UPDATE_INTERVAL</c>).
    /// </summary>
    const float Interval = 2;

    /// <summary>
    /// Rings tried round the chassis when its own point is not walkable: this port's stand-in for the original's
    /// <c>resetRagdollNavmeshSafePos</c>, which moves the new character to a safe point near it.
    /// </summary>
    static readonly float[] Rings = [2, 4, 8, 12];

    /// <summary>
    /// The original's <c>createRandomCharacter</c> checks no squad or faction size cap.
    /// </summary>
    static readonly SpawnOptions Deploying = new(IgnoreCaps: true);

    /// <summary>
    /// The chassis whose failed deploy was logged, so a waiting chassis logs once (log only, not state).
    /// </summary>
    readonly HashSet<int> _waiting = [];

    public void SlowWorld(World world)
    {
        if (population is null || world.Tick % Period(world) != 0 || !world.GroundItems.Holds(Chassis)) return;

        foreach (var chassis in world.GroundItems.All.Where(Deployable).ToArray())
        {
            Deploy(world, population, chassis);
        }
    }

    /// <summary>
    /// The scan interval in ticks.
    /// </summary>
    static long Period(World world) => Math.Max(1, (long)MathF.Round(Interval / world.TickSeconds));

    /// <summary>
    /// A loose chassis stack of exactly one (the original's <c>quantity != 1</c> test); one a building's slot holds is not lying loose.
    /// </summary>
    static bool Deployable(GroundItem item) => item.Slot is null && item.Item is { Record: Chassis, Quantity: 1 };

    /// <summary>
    /// One deploy: the skeleton joins the active squad, then the chassis goes, the name is set and the reboot line is said.
    /// </summary>
    void Deploy(World world, PopulationSystem spawner, GroundItem chassis)
    {
        if (ActiveSquad(world) is not { } squad)
        {
            Wait(chassis, "no active player squad");
            return;
        }

        if (Spawn(world, spawner, squad.Id, chassis.Position) is not { } skeleton)
        {
            Wait(chassis, "no walkable point near it");
            return;
        }

        world.GroundItems.Take(chassis.Id);
        _waiting.Remove(chassis.Id);
        Settle(world, skeleton, chassis);
    }

    /// <summary>
    /// The player's active squad as the engine's recruiting picks it: the cached one, else the first selected player character's, else the first
    /// squad the player leads. The original asks the player faction's <c>choosePlatoon</c>.
    /// </summary>
    static Squad? ActiveSquad(World world)
    {
        if (world.Squads.Find(world.Player.Squad) is { } cached) return cached;

        foreach (var id in world.Player.Selection)
        {
            if (world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { IsPlayer: true } selected
                && world.Squads.Find(selected.SquadId) is { } squad)
            {
                return squad;
            }
        }

        return SquadManagement.LedSquads(world).FirstOrDefault();
    }

    /// <summary>
    /// The skeleton at the chassis's point, else on the first walkable point of the rings round it; null when none takes it.
    /// </summary>
    CharacterId? Spawn(World world, PopulationSystem spawner, int squad, Vector3 at)
    {
        var id = spawner.SpawnIntoPlayerSquad(world, squad, template, new Vector2(at.X, at.Z), Deploying);
        if (id != CharacterId.None) return id;

        foreach (float radius in Rings)
        {
            for (int k = 0; k < 8; k++)
            {
                float angle = k * MathF.PI / 4;
                var point = new Vector2(at.X + radius * MathF.Cos(angle), at.Z + radius * MathF.Sin(angle));
                id = spawner.SpawnIntoPlayerSquad(world, squad, template, point, Deploying);
                if (id != CharacterId.None) return id;
            }
        }

        return null;
    }

    /// <summary>
    /// The new skeleton is named "Skeleton" and says its reboot line.
    /// </summary>
    void Settle(World world, CharacterId skeleton, GroundItem chassis)
    {
        if (world.Characters.TryResolveNext(skeleton, out int slot) && world.Characters.Cold(slot) is { } cold) cold.Name = SkeletonName;

        string line = RebootLines.Pick(world.Tick, chassis.Id);
        dialogue?.Say(world, skeleton, line);
        log($"Craft a Skeleton: deployed at ({chassis.Position.X:0.#}, {chassis.Position.Y:0.#}, {chassis.Position.Z:0.#}); says \"{line}\"");
    }

    /// <summary>
    /// Logs once that a chassis waits, and why.
    /// </summary>
    void Wait(GroundItem chassis, string why)
    {
        if (_waiting.Add(chassis.Id)) log($"Craft a Skeleton: chassis {chassis.Id} waits ({why}); tried again every {Interval} s");
    }
}
