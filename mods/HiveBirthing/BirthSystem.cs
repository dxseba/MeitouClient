using System.Collections.Frozen;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;

namespace Meitou.HiveBirthing;

/// <summary>
/// A player queen's state for the menu: what she has of her plan's resource, and her plan.
/// </summary>
sealed record QueenState(float Amount, BirthPlan Plan);

/// <summary>
/// Runs the births in the serial slow step: the newborn is spawned into the queen's squad beside her
/// (<c>PopulationSystem.SpawnIntoPlayerSquad</c>), then the queen pays and is knocked out, and the newborn gets its hunger and knock-out (the
/// originals' constants). Publishes the player's queens every 30th tick for the menu.
/// </summary>
sealed class BirthSystem(BirthSettings settings, BirthVariant variant, QueenRules rules, Action<string> log) : ITickSystem, ISnapshotSource
{
    internal sealed record Row(int Slot, int Generation, QueenState State);
    internal sealed record Roster(Row[] Queens);
    internal static Roster? Remote;
    internal static bool Replica;
    Roster? _roster;

    object? ISnapshotSource.Publish(World world) =>
        world.Players.Seats.Count > 1 && world.Players.Seats.All(s => s.Faction.Index == world.Player.Faction)
            ? _roster : null;

    /// <summary>
    /// The originals' <c>DRONE_KNOCKOUT_TIME</c> (seconds) and <c>DRONE_HUNGER</c> (raw hunger the newborn starts at).
    /// </summary>
    const float NewbornKnockout = 600, NewbornHunger = 1.75f;

    /// <summary>
    /// The originals spawn the newborn 2 units along +X from the queen; when that point is not walkable this port tries rings round her.
    /// </summary>
    const float BirthOffset = 2;

    /// <summary>
    /// The fallback rings' radii (this port's).
    /// </summary>
    static readonly float[] Rings = [12, 20, 30, 45];

    /// <summary>
    /// A birth goes past the squad and faction size caps, as the originals' <c>createRandomCharacter</c> checks none.
    /// </summary>
    static readonly SpawnOptions Birthing = new(IgnoreCaps: true);

    /// <summary>
    /// The births ordered since the last slow step.
    /// </summary>
    readonly List<GiveBirthOrder> _orders = [];

    /// <summary>
    /// The player's living queens; null before the first publish.
    /// </summary>
    public static volatile FrozenDictionary<CharacterId, QueenState>? Queens;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (settings.Enabled && command is GiveBirthOrder order && !_orders.Any(o => o.Queen == order.Queen)) _orders.Add(order);
        }
    }

    public void SlowWorld(World world)
    {
        foreach (var order in _orders) Birth(world, order);
        _orders.Clear();

        if (world.Tick % 30 == 0 || _roster is null)
        {
            Queens = FindQueens(world);
            _roster = new Roster(Queens.Select(q => new Row(q.Key.Slot, q.Key.Generation, q.Value)).ToArray());
        }
    }

    /// <summary>
    /// <paramref name="medical"/>'s amount of <paramref name="resource"/>.
    /// </summary>
    static float Amount(MedicalState medical, BirthResource resource) => resource == BirthResource.Blood ? medical.Blood : medical.Hunger;

    /// <summary>
    /// The player's living queens of this mod, by slot order, with their plans.
    /// </summary>
    FrozenDictionary<CharacterId, QueenState> FindQueens(World world)
    {
        var table = world.Characters;
        var queens = new Dictionary<CharacterId, QueenState>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive) continue;
            if (table.Cold(slot) is not { IsPlayer: true, Medical: { } medical } cold || rules.PlanOf(cold) is not { } plan) continue;

            queens[table.IdOf(slot)] = new QueenState(Amount(medical, plan.Resource), plan);
        }

        return queens.ToFrozenDictionary();
    }

    /// <summary>
    /// One birth: her plan and what she has are checked now (the menu's are up to 30 ticks old), the newborn spawned, then the cost paid.
    /// </summary>
    void Birth(World world, GiveBirthOrder order)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(order.Queen, out int slot)) return;
        if (table.Cold(slot) is not { IsPlayer: true, Medical: { Dead: false } medical } queen || rules.PlanOf(queen) is not { } plan) return;
        if (plan.Kinds.FirstOrDefault(k => k.Index == order.Kind) is not { } kind) return;

        if (Amount(medical, plan.Resource) < kind.Cost)
        {
            world.Post(plan.Resource == BirthResource.Blood ? $"{queen.Name} has too little oil to give birth." : $"{queen.Name} is too hungry to give birth.");
            return;
        }

        if (Spawn(world, queen.SquadId, table.Next[slot].Position, kind.Template) is not { } newborn)
        {
            world.Post($"{queen.Name} cannot give birth here.");
            log($"{variant.LogName}: no newborn from {kind.Template} (no walkable point)");
            return;
        }

        Pay(medical, plan.Resource, kind.Cost);
        medical.KnockOut(variant.QueenKnockout);
        SettleNewborn(world, newborn);
        log($"{variant.LogName}: spawned from {kind.Template} and knocked out for {NewbornKnockout} seconds");
        world.Post($"{queen.Name} gave birth.");
    }

    /// <summary>
    /// Takes <paramref name="cost"/> from the queen's <paramref name="resource"/>.
    /// </summary>
    static void Pay(MedicalState medical, BirthResource resource, float cost)
    {
        if (resource == BirthResource.Blood) medical.Blood -= cost;
        else medical.Hunger -= cost;
    }

    /// <summary>
    /// The newborn starts at the originals' hunger, knocked out, and is handed to the interface for the editor when that setting is on.
    /// </summary>
    void SettleNewborn(World world, CharacterId newborn)
    {
        var table = world.Characters;
        if (table.TryResolveNext(newborn, out int slot) && table.Cold(slot)?.Medical is { } medical)
        {
            // Mechanical newborns cannot eat to clear a malnutrition penalty.
            medical.Hunger = table.Cold(slot)?.Race?.IsRobot == true ? 3f : NewbornHunger;
            medical.KnockOut(NewbornKnockout);
        }

        if (settings.OpenEditorOnBirth && world.Players.Seats.Count <= 1) EditorOpener.Request(newborn);
    }

    /// <summary>
    /// The newborn at the originals' point beside the queen, else on the first walkable point of the rings, past the size caps; null when none
    /// takes it.
    /// </summary>
    static CharacterId? Spawn(World world, int squad, Vector3 at, string template)
    {
        if (world.Systems.OfType<PopulationSystem>().FirstOrDefault() is not { } population) return null;

        var first = population.SpawnIntoPlayerSquad(world, squad, template, new Vector2(at.X + BirthOffset, at.Z), Birthing);
        if (first != CharacterId.None) return first;

        foreach (float radius in Rings)
        {
            for (int k = 0; k < 8; k++)
            {
                float angle = k * MathF.PI / 4;
                var point = new Vector2(at.X + radius * MathF.Cos(angle), at.Z + radius * MathF.Sin(angle));
                var id = population.SpawnIntoPlayerSquad(world, squad, template, point, Birthing);
                if (id != CharacterId.None) return id;
            }
        }

        return null;
    }
}
