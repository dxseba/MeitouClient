using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Save;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Saving;

namespace Meitou.Brutality;

/// <summary>Owns the original wound progression and publishes immutable stock renderer snapshots.</summary>
internal sealed class StockWoundRules(Func<ChestHoleRule> punchSettings, Func<bool> cutDigitSetting) : ITickSystem, IModSaveData, IStateHashed
{
    internal sealed record View(BodyWoundState Body, SevereHeadWoundState Head, ChestHoleState? Hole = null, HeadCutState? AttachedHead = null)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public BodyWoundState? Bruises { get; init; }
        /// <summary>Healed cuts and stabs left as scars (<see cref="WoundBody.AddScar"/>).</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public BodyWoundState? Scars { get; init; }
        /// <summary>Broken fingers, bruised until the arm heals: bits 0-4 the left hand's, 5-9 the right's (<see cref="StockBrokenFingers"/>).</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int BrokenFingers { get; init; }
        /// <summary>Fingers cut off for good, in the same bits (<see cref="StockFingerMesh"/>).</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int CutFingers { get; init; }
        /// <summary>Broken toes (bruised until the leg heals) and toes cut off for good: bits 0-4 the left foot's big to little toe, 5-9 the right's.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int BrokenToes { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int CutToes { get; init; }
        /// <summary>The cut fingers and toes whose stumps have healed over with skin, in the same bits (a subset of the cut ones).</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int HealedFingers { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int HealedToes { get; init; }
        [System.Text.Json.Serialization.JsonIgnore]
        public long? PunchTick { get; init; }
        [System.Text.Json.Serialization.JsonIgnore]
        internal bool HasVisual => Body.HasAny || Bruises?.HasAny == true || Scars?.HasAny == true || BrokenFingers != 0 || CutFingers != 0 || BrokenToes != 0 || CutToes != 0 || Head.Kind != SevereHeadWoundKind.None
            || Hole is not null || AttachedHead is not null;
    }
    internal static readonly View EmptyView = new(BodyWoundState.Empty, new(0));
    internal sealed record Frame(long Tick, IReadOnlyDictionary<CharacterId, View> Actors);
    sealed record SavedWound(Hand Owner, View Wound);
    sealed record Document(int Version, SavedWound[] Rows);
    sealed class Actor
    {
        public Hand? Owner;
        public WoundBody Body = new();
        public WoundBody Bruises = new();
        public WoundBody Scars = new();
        public SevereHeadWoundState Head = new(0);
        public ChestHoleState? Hole;
        public HeadCutState? AttachedHead;
        public long? PunchTick;
        public int BrokenFingers, CutFingers, BrokenToes, CutToes, HealedFingers, HealedToes;
        public View Snapshot() => new(Body.Snapshot(), Head, Hole, AttachedHead)
            { PunchTick = PunchTick, Bruises = Bruises.Snapshot() is { HasAny: true } bruises ? bruises : null,
              Scars = Scars.Snapshot() is { HasAny: true } scars ? scars : null, BrokenFingers = BrokenFingers, CutFingers = CutFingers, BrokenToes = BrokenToes, CutToes = CutToes,
              HealedFingers = HealedFingers & CutFingers, HealedToes = HealedToes & CutToes };
        public void Restore(View view)
        {
            Body = WoundBody.From(view.Body);
            Bruises = WoundBody.From(view.Bruises);
            Scars = WoundBody.From(view.Scars);
            CutFingers = view.CutFingers & StockBrokenFingers.AllMask;
            BrokenFingers = view.BrokenFingers & StockBrokenFingers.AllMask & ~CutFingers;
            CutToes = view.CutToes & StockBrokenFingers.AllMask;
            BrokenToes = view.BrokenToes & StockBrokenFingers.AllMask & ~CutToes;
            HealedFingers = view.HealedFingers & CutFingers;
            HealedToes = view.HealedToes & CutToes;
            Head = view.Head;
            Hole = view.Hole;
            AttachedHead = view.AttachedHead ?? AttachedHead;
        }
    }

    const int SaveLimit = 100_000;
    static readonly ConditionalWeakTable<World, StockWoundRules> worlds = new();
    static readonly JsonSerializerOptions json = new() { IncludeFields = true };
    static readonly RngPurpose headVisual = (RngPurpose)(uint)(Rng.StableHash("meitou.brutality.head-wound") | 0x80000000UL);
    static readonly RngPurpose punchVisual = (RngPurpose)(uint)(Rng.StableHash("meitou.brutality.chest-hole") | 0x80000000UL);
    static readonly string? preview = Environment.GetCommandLineArgs().Contains("--sandbox", StringComparer.Ordinal)
        ? Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_STOCK_WOUND_PREVIEW") : null;
    static readonly bool trace = Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_TRACE_HITS") == "1";
    /// <summary>
    /// Sandbox only: MEITOU_BRUTALITY_STOCK_FINGER_PREVIEW breaks and MEITOU_BRUTALITY_STOCK_FINGER_CUT_PREVIEW cuts off fingers at start,
    /// "all" or a hex mask (bits 0-4 left thumb to little, 5-9 right).
    /// </summary>
    static readonly int fingerPreview = StockBrokenFingers.PreviewMask("MEITOU_BRUTALITY_STOCK_FINGER_PREVIEW"),
        fingerCutPreview = StockBrokenFingers.PreviewMask("MEITOU_BRUTALITY_STOCK_FINGER_CUT_PREVIEW"),
        toePreview = StockBrokenFingers.PreviewMask("MEITOU_BRUTALITY_STOCK_TOE_PREVIEW"),
        toeCutPreview = StockBrokenFingers.PreviewMask("MEITOU_BRUTALITY_STOCK_TOE_CUT_PREVIEW");
    readonly ConditionalWeakTable<CharacterCold, Actor> retained = new();
    readonly Dictionary<CharacterId, Actor> active = [];
    // Parallel platoon saves must resolve the actor and move its handle as one operation.
    readonly System.Threading.Lock saveGate = new();
    readonly Dictionary<Hand, Actor> saved = [];
    readonly Queue<Frame> history = new();
    volatile Frame[] frames = [];
    long lastSpawn = -1, lastHeal, lastHealedCheck = -1;
    bool changed, previewed;
#if BRUTALITY_STOCK_SAVE_PROBE
    long nextHeadWave;
    int previewedHeads;
#endif
    internal static bool Enabled { get; private set; }

    ChestHoleRule punchRule = ChestHoleRule.Default;
    bool cutDigits = true;

    internal static void Install(ModContext context, Func<ChestHoleRule> punchSettings, Func<bool> cutDigits)
    {
        try
        {
            if (!StockWoundPresentation.Install(context)) return;
            foreach (var digits in new[] { "fingers", "toes" })
                context.AddDebugCommand($"Cut {digits} (selected)", debug =>
                {
                    if (debug.Selected.Count == 0) return "Select a living person.";
                    // Empty: cut one more. Otherwise "broken" to break instead, "restore", and/or a hex mask or "all".
                    var fields = debug.Field.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
                    bool restore = fields.Remove("restore"), broken = fields.Remove("broken");
                    int mask = 0;
                    if (fields.Count > 1 || fields.Count == 1 && (fields[0] == "all" ? (mask = StockBrokenFingers.AllMask) == 0
                        : !int.TryParse(fields[0], System.Globalization.NumberStyles.HexNumber, null, out mask) || (mask & ~StockBrokenFingers.AllMask) != 0))
                        return DigitUsage;
                    string kind = restore ? "restore" : broken ? $"broken-{digits}" : digits;
                    if (!restore && !broken && !cutDigits()) return "Severed fingers and toes is off in the mod settings.";
                    debug.Enqueue(new DigitCommand([.. debug.Selected], kind, mask) { Tick = debug.Tick });
                    string one = digits[..^1];
                    return restore ? "Fingers and toes restored for the selection."
                        : mask == 0 ? $"One {(broken ? "broken " : "cut ")}{one} queued for the selection." : $"{(broken ? "Broken" : "Cut")} {digits} {mask:X} queued.";
                }, hasField: true);
            // The debug "Heal fully (restore limbs)" gives back cut fingers and toes along with the limbs.
            if (AccessTools.TypeByName("Meitou.Simulation.DebugCheats") is { } cheats
                && AccessTools.Method(cheats, "Heal") is { } heal && heal.GetParameters().Any(p => p.ParameterType == typeof(DebugHeal)))
                context.Harmony.Patch(heal, postfix: new HarmonyMethod(typeof(StockWoundRules), nameof(DebugHealed)));
            var write = typeof(SaveCapture).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
                .Single(method => method.Name == "WriteCharacter" && method.ReturnType == typeof(SaveCharacter)
                    && method.GetParameters().Any(parameter => parameter.ParameterType == typeof(CharacterCold)));
            context.Harmony.Patch(write, postfix: new HarmonyMethod(typeof(StockWoundRules), nameof(CharacterWritten)));
            context.AddSystem("wounds", _ => new StockWoundRules(punchSettings, cutDigits), SystemAnchor.AfterPart(StandardParts.Combat));
            Enabled = true;
            context.Log("Brutality stock localized wounds initialized");
        }
        catch (Exception error)
        {
            context.LogError($"Brutality stock localized wounds unavailable: {error.GetBaseException().Message}");
        }
    }

    static StockWoundRules? For(World world) => worlds.TryGetValue(world, out var state)
        ? state : world.Systems.OfType<StockWoundRules>().FirstOrDefault();

    internal static Frame? FrameAt(World world, long tick)
    {
        if (!worlds.TryGetValue(world, out var state)) return null;
        var available = state.frames;
        for (int i = available.Length - 1; i >= 0; i--)
            if (available[i].Tick <= tick) return available[i];
        return null;
    }

    /// <summary>
    /// A bolt or arrow that strikes a living character leaves a puncture where it went in, placed and angled as a stab on the part it
    /// hit. A hard shot through a limb or the neck also leaves a larger, ragged exit wound on the far side, along the same line.
    /// The new wounds bleed and heal like the others.
    /// </summary>
    internal static void ObserveProjectile(World world, in CombatHit hit)
    {
        if (hit.Source != CombatHitSource.Projectile || !hit.VictimWasAlive
            || !world.Characters.TryResolveNext(hit.Victim, out int victim)
            || world.Characters.Cold(victim) is not { Fighter.IsAnimal: false, Race: { } race, Medical: { } medical } cold
            || (uint)hit.Part >= (uint)medical.Parts.Count || For(world) is not { } state) return;
        var struck = medical.Parts[hit.Part];
        var part = struck.Template;
        if (part.Type == BodyPartType.Head && medical.Decapitated) return;
        float maximum = MathF.Max(struck.MaxHp, 1);
        float piercing = hit.Damage.Pierce + hit.Damage.Cut;
        if (piercing < MathF.Max(2, maximum * .03f)) return;
        var actor = state.Find(hit.Victim, cold);
        // The bone the game stuck this bolt to (its newest), else the part's own.
        var newest = cold.StuckBolts is { Count: > 0 } bolts && (bolts[^1].Bone == part.BoneName || bolts[^1].Bone == part.BoneName2)
            ? bolts[^1] : (StuckBolt?)null;
        string bone = newest?.Bone is { Length: > 0 } stuck ? stuck : part.BoneName;
        var flight = newest?.Direction;
        var travel = new Vector2(hit.Travel.X, hit.Travel.Z);
        float entry = MathF.Min(piercing, maximum * .12f), exitSize = MathF.Min(piercing, maximum * .18f);
        // The clothes over the hole are torn too, a small hole where the bolt went in (and out), as a stab tears them.
        var stab = hit with { Source = CombatHitSource.Melee, CutDirection = 4, Damage = hit.Damage with { Cut = 0, Blunt = 0, Pierce = entry } };
        StockGarmentHits.Observe(world, stab, cold, part, maximum, new DamagePacket(0, 0, entry, 0, 1, 0), CombatWoundMechanism.Thrust, 0);
        bool entered = actor.Body.ApplyPuncture(hit.Tick, travel, hit.VictimYaw, part, bone, entry, maximum, exit: false, flight);
        bool through = entered && piercing >= maximum * .35f && (part.LimbSlot is >= 0 and <= 3 || part.Type == BodyPartType.Head);
        if (through)
        {
            var exit = stab with { Travel = -hit.Travel, Damage = stab.Damage with { Pierce = exitSize } };
            StockGarmentHits.Observe(world, exit, cold, part, maximum, new DamagePacket(0, 0, exitSize, 0, 1, 0), CombatWoundMechanism.Thrust, 0);
            actor.Body.ApplyPuncture(hit.Tick, travel, hit.VictimYaw, part, bone, exitSize, maximum, exit: true, flight);
        }
        state.changed |= entered;
        if (trace && entered)
            Console.WriteLine(FormattableString.Invariant($"Brutality stock bolt puncture actor={hit.Victim} part={part.Name} bone={bone} pierce={piercing:F1}/{maximum:F1} exit={through} tick={hit.Tick}"));
    }

    internal static void Observe(World world, in CombatHit hit, float level)
    {
        if (hit.Source != CombatHitSource.Melee || !hit.VictimWasAlive || hit.CutDirection < 0
            || !world.Characters.TryResolveNext(hit.Victim, out int victim)
            || world.Characters.Cold(victim) is not { Fighter.IsAnimal: false, Race: { } race, Medical: { } medical } cold
            || (uint)hit.Part >= (uint)medical.Parts.Count
            || !world.Characters.TryResolveNext(hit.Attacker, out int attacker)
            || world.Characters.Cold(attacker)?.Fighter is not { } fighter
            || !StockTrainingHook.TryGetPartMaximum(world, hit, out float maximum)
            || For(world) is not { } state) return;
        var contact = StockHeadGate.PacketFor(world, hit) ?? new DamagePacket(hit.Damage.Cut + hit.Absorbed.Cut,
            hit.Damage.Blunt + hit.Absorbed.Blunt, hit.Damage.Pierce + hit.Absorbed.Pierce, hit.Damage.ExtraStun, 1, 0);
        var mechanism = CombatWoundMechanisms.Classify(fighter, contact, hit.CutDirection);
        if (mechanism == CombatWoundMechanism.Unspecified) return;

        var actor = state.Find(hit.Victim, cold);
        var part = medical.Parts[hit.Part].Template;
        bool covered = StockGarmentHits.Observe(world, hit, cold, part, maximum, contact, mechanism, fighter.TechniqueCategory);
        float damage = hit.Damage.Cut + hit.Damage.Blunt + hit.Damage.Pierce;
        int punchRegion = ChestHolePolicy.RegionOf(part.StringId);
        if (part.Type != BodyPartType.Head || !medical.Decapitated)
        {
            if (mechanism == CombatWoundMechanism.Crush && !race.IsRobot
                && (punchRegion < 0 || !covered || cold.Appearance?.BodyLayers.Count is not > 0)
                && damage >= Math.Max(3, maximum * .04f))
            {
                state.changed |= actor.Bruises.Apply(hit, part, maximum, mechanism, fighter.TechniqueCategory);
                if (StockBrokenFingers.Break(world, hit, part, damage, maximum, actor.BrokenFingers, actor.CutFingers) is var broken && broken != actor.BrokenFingers)
                {
                    actor.BrokenFingers = broken;
                    actor.Bruises.BruiseFingers(hit, maximum, fighter.TechniqueCategory, left: part.LimbSlot == 0);
                    state.changed = true;
                    if (trace) Console.WriteLine($"Brutality stock broken finger actor={hit.Victim} part={part.Name} mask={broken:X} tick={hit.Tick}");
                }
                if (StockBrokenFingers.Break(world, hit, part, damage, maximum, actor.BrokenToes, actor.CutToes, toes: true) is var toes && toes != actor.BrokenToes)
                {
                    actor.BrokenToes = toes;
                    var facing = new Vector2(MathF.Sin(hit.VictimYaw), MathF.Cos(hit.VictimYaw));
                    actor.Bruises.BruiseToes(hit.Tick, hit.Victim.Slot, damage, maximum, fighter.TechniqueCategory, left: part.LimbSlot == 2,
                        new(0, 0, 1), (ulong)hit.Part);
                    state.changed = true;
                    if (trace) Console.WriteLine($"Brutality stock broken toe actor={hit.Victim} part={part.Name} mask={toes:X} tick={hit.Tick}");
                }
            }
            else if (mechanism != CombatWoundMechanism.Crush
                && hit.Damage.Cut + hit.Damage.Pierce >= StockGarmentHits.MinimumSkinCut(maximum, covered))
            {
                state.changed |= actor.Body.Apply(hit, part, maximum, mechanism, fighter.TechniqueCategory, detailedSites: !race.IsRobot);
                if (!race.IsRobot && mechanism == CombatWoundMechanism.Slash && state.cutDigits
                    && StockBrokenFingers.Sever(world, hit, part, hit.Damage.Cut, maximum, actor.CutFingers) is var severed && severed != actor.CutFingers)
                {
                    actor.CutFingers = severed;
                    actor.BrokenFingers &= ~severed;
                    actor.HealedFingers = 0;   // a fresh cut leaves every finger stump open again until the hand heals
                    state.changed = true;
                    if (trace) Console.WriteLine($"Brutality stock cut finger actor={hit.Victim} part={part.Name} mask={severed:X} tick={hit.Tick}");
                }
                if (!race.IsRobot && mechanism == CombatWoundMechanism.Slash && state.cutDigits
                    && StockBrokenFingers.Sever(world, hit, part, hit.Damage.Cut, maximum, actor.CutToes, toes: true) is var cutToes && cutToes != actor.CutToes)
                {
                    actor.CutToes = cutToes;
                    actor.BrokenToes &= ~cutToes;
                    actor.HealedToes = 0;
                    state.changed = true;
                    if (trace) Console.WriteLine($"Brutality stock cut toe actor={hit.Victim} part={part.Name} mask={cutToes:X} tick={hit.Tick}");
                }
            }
        }
        var punch = new ChestHoleInput(hit.Source, mechanism, fighter.TechniqueCategory, part.StringId,
            damage, maximum, hit.VictimWasAlive, medical.Dead, actor.Hole is not null, false, race.IsRobot, false);
        bool punchesThrough = ChestHolePolicy.Qualifies(punch, state.punchRule);
        if (trace && fighter.Unarmed && punchRegion >= 0 && actor.Hole is null)
            Console.WriteLine(FormattableString.Invariant($"Brutality stock punch check actor={hit.Victim} part={part.Name} damage={damage:F1}/{maximum:F1} required={state.punchRule.DamageFraction:P0} enabled={state.punchRule.Enabled} lethalOnly={state.punchRule.LethalOnly} lethal={medical.Dead} qualifies={punchesThrough}"));
        if (punchesThrough)
        {
            ulong roll = Rng.Hash(world.Seed, Rng.Key(hit.Victim), punchVisual, CombatRolls.BlowCounter(hit.Attacker.Slot, hit.Sequence, hit.Blow, 0));
            if (ChestHolePolicy.StateFor(hit.Travel, hit.VictimYaw, damage, maximum, roll, punchRegion, state.punchRule.Size, lethalSide: medical.Dead) is { IsValid: true } hole)
            {
                // Keep the opened torso within view of a finishing strike's impact.
                if (medical.Dead && cold.Blow is { } blow)
                {
                    var limited = StockTorsoLaunch.Limit(blow, robot: race.IsRobot);
                    cold.Blow = limited;
                    cold.Knockdown = limited.Velocity;
                }
                actor.Hole = hole;
                actor.PunchTick = hit.Tick;
                state.changed = true;
                if (trace) Console.WriteLine($"Brutality stock punch-through actor={hit.Victim} part={part.Name} tick={hit.Tick}");
            }
            else if (trace) Console.WriteLine($"Brutality stock punch check rejected the side approach actor={hit.Victim} tick={hit.Tick}");
        }
        float force = hit.Damage.Cut + hit.Damage.Pierce + (mechanism == CombatWoundMechanism.Crush ? hit.Damage.Blunt : 0);
        if (race.IsRobot || medical.Decapitated || part.Type != BodyPartType.Head || force < BrutalityHeadPolicy.HeavyForce) return;
        var requested = (hit.Victim.Slot % 3) switch
        {
            1 => SevereHeadWoundKind.Scalp, 2 => SevereHeadWoundKind.BrokenSkull, _ => SevereHeadWoundKind.JawLost,
        };
        ulong seed = Rng.Hash(world.Seed, Rng.Key(hit.Victim), headVisual, (ulong)hit.Tick);
        var placement = HeadWoundPlacementPolicy.Estimate(new(hit.Travel.X, hit.Travel.Z), hit.VictimYaw, hit.CutDirection, force, seed);
        int profile = (hit.CutDirection switch { 1 or 4 or 5 or 7 => 2, 2 => 1, _ => 0 }) + (placement is null && force >= 35 ? 3 : 0);
        // A lost jaw takes one of its variants from the blow: the whole jaw or one half.
        if (requested == SevereHeadWoundKind.JawLost) profile = (int)((seed >> 17) % SevereHeadWoundState.JawVariants);
        var wound = BrutalityHeadPolicy.Apply(actor.Head, level, force, requested, mechanism, profile, placement);
        if (wound == actor.Head || !SevereHeadSetting()) return;
        // A heavy blow to a healed jaw stump tears it open again.
        actor.Head = wound with { Healed = false };
        state.changed = true;
        if (trace && wound.Kind != SevereHeadWoundKind.None)
            Console.WriteLine($"Brutality stock head wound actor={hit.Victim} kind={wound.Kind} tick={hit.Tick}");
    }

    const string DigitUsage = "Enter alone cuts one more at random. Type broken to break instead, a hex mask or all (bits 0-4 left thumb or big toe to little, 5-9 right), or restore.";
    sealed record DigitCommand(CharacterId[] Targets, string Kind, int Mask) : SimCommand;

    /// <summary>The F10 row: cuts or breaks fingers and toes on the selection (one more at random without a mask), or gives them back.</summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands.OfType<DigitCommand>())
            foreach (var id in command.Targets)
            {
                if (!world.Characters.TryResolveNext(id, out int slot) || world.Characters.Cold(slot) is not
                    { Fighter.IsAnimal: false, Race.IsRobot: false, Medical.Dead: false } cold) continue;
                var actor = Find(id, cold);
                if (command.Kind == "restore")
                {
                    actor.CutFingers = actor.CutToes = actor.BrokenFingers = actor.BrokenToes = actor.HealedFingers = actor.HealedToes = 0;
                    changed = true;
                    continue;
                }
                bool toes = command.Kind.EndsWith("toes", StringComparison.Ordinal), cut = !command.Kind.StartsWith("broken", StringComparison.Ordinal);
                int gone = toes ? actor.CutToes : actor.CutFingers;
                int current = cut ? gone : (toes ? actor.BrokenToes : actor.BrokenFingers) | gone;
                int mask = command.Mask;
                if (mask == 0)
                {
                    // One more digit at random, from either side.
                    var free = Enumerable.Range(0, 10).Where(bit => (current >> bit & 1) == 0).ToArray();
                    if (free.Length == 0) continue;
                    mask = 1 << free[(int)(Rng.Hash(world.Seed, Rng.Key(id), headVisual, (ulong)world.Tick) % (ulong)free.Length)];
                }
                if (cut)
                {
                    if (toes) { actor.CutToes |= mask; actor.BrokenToes &= ~actor.CutToes; }
                    else { actor.CutFingers |= mask; actor.BrokenFingers &= ~actor.CutFingers; }
                }
                else
                {
                    mask &= ~gone;
                    if (toes) actor.BrokenToes |= mask; else actor.BrokenFingers |= mask;
                    for (int side = 0; side < 2; side++)
                        if ((mask >> side * StockBrokenFingers.FingersPerHand & StockBrokenFingers.LeftMask) == 0) continue;
                        else if (toes) actor.Bruises.BruiseToes(world.Tick, slot, 40, 100, -1, left: side == 0, new(0, 0, 1));
                        else actor.Bruises.BruiseFingers(world.Tick, slot, 40, 100, -1, left: side == 0, new(side == 0 ? 1 : -1, 0, 0));
                }
                changed = true;
                if (trace) Console.WriteLine($"Brutality stock debug {command.Kind} actor={id} mask={mask:X}");
            }
    }

    static void DebugHealed(World world, DebugHeal heal)
    {
        if (!heal.Limbs || For(world) is not { } state) return;
        foreach (var id in heal.Characters)
        {
            if (!world.Characters.TryResolveNext(id, out int slot) || world.Characters.Cold(slot) is not { } cold) continue;
            var actor = state.Find(id, cold);
            if ((actor.CutFingers | actor.CutToes) == 0) continue;
            actor.CutFingers = actor.CutToes = 0;
            state.changed = true;
            if (trace) Console.WriteLine($"Brutality stock restored fingers and toes actor={id}");
        }
    }

    internal static void RecordHeadCut(World world, CharacterId id, HeadCutState cut)
    {
        if (cut is not { IsValid: true, Mode: HeadCutMode.NeckDetach or HeadCutMode.AttachedSplit }
            || For(world) is not { } state || !world.Characters.TryResolveNext(id, out int slot)
            || world.Characters.Cold(slot) is not { } cold) return;
        var actor = state.Find(id, cold);
        if (actor.AttachedHead is not null) return;
        actor.AttachedHead = cut;
        StockHeadSplitSave.Remember(world, id, cut, Rng.Key(id));
        state.changed = true;
    }

    Actor Find(CharacterId id, CharacterCold cold)
    {
        if (active.TryGetValue(id, out var existing)) return existing;
        var actor = retained.GetValue(cold, owner =>
        {
            if (owner.Save is { Source.Handle.IsNull: false } source)
            {
                var handle = source.Source.Handle;
                if (saved.TryGetValue(handle, out var known)) return known;
                var created = new Actor { Owner = handle };
                saved.Add(handle, created);
                return created;
            }
            return new();
        });
        active.Add(id, actor);
        changed = true;
        return actor;
    }

    public void Schedule(World world)
    {
        StockBowelSave.ObserveSpawns(world);
        punchRule = punchSettings();
        cutDigits = cutDigitSetting();
        worlds.GetValue(world, _ => this);
        if (saved.Count == 0 || lastSpawn == world.Characters.Spawns) return;
        lastSpawn = world.Characters.Spawns;
        for (int slot = 0; slot < world.Characters.HighWater; slot++)
            if (world.Characters.Next[slot] is { Alive: true } next && world.Characters.Cold(slot) is { Save.Source.Handle: { IsNull: false } handle } cold
                && saved.ContainsKey(handle))
            {
                var id = new CharacterId(slot, next.Generation);
                if (Find(id, cold).AttachedHead is { } cut)
                    StockHeadSplitSave.Remember(world, id, cut, Rng.Key(id));
            }
    }

    public void SlowWorld(World world)
    {
        Preview(world);
        foreach (var id in active.Keys.Where(id => !world.Characters.TryResolveNext(id, out _)).ToArray())
            changed |= active.Remove(id);
        if (world.Tick / 3000 != lastHeal)
        {
            lastHeal = world.Tick / 3000;
            foreach (var actor in active.Values.Concat(saved.Values).Distinct())
            {
                if (actor.Body.Snapshot() is { HasAny: true })
                {
                    closed.Clear();
                    // Open wounds shallow with time but stay until the part heals (ClearHealedWounds), then leave a scar.
                    if (!actor.Body.Heal(.01f, closed, keepOpen: true)) actor.Body = new();
                    Scar(actor, closed);
                    changed = true;
                }
                if (actor.Bruises.Snapshot() is { HasAny: true })
                {
                    if (!actor.Bruises.Heal(.03f)) actor.Bruises = new();
                    changed = true;
                }
            }
        }
        if (world.Tick / HealedCheckTicks != lastHealedCheck)
        {
            lastHealedCheck = world.Tick / HealedCheckTicks;
            ClearHealedWounds(world);
            StockLimbRules.UpdateHealed(world, ScarSetting);
        }
        if (!changed) return;
        bool severeHead = SevereHeadSetting();
        var views = active.ToDictionary(pair => pair.Key,
            pair => pair.Value.Snapshot() is var view && severeHead ? view : view with { Head = new(0) });
        foreach (var id in views.Where(pair => !pair.Value.HasVisual)
            .Select(pair => pair.Key).ToArray())
            views.Remove(id);
        history.Enqueue(new(world.Tick + 1, views));
        while (history.Count > 64) history.Dequeue();
        frames = history.ToArray();
        changed = false;
    }

    const int HealedCheckTicks = 60;
    readonly List<BodyWoundEntry> closed = [];

    /// <summary>The "Scars" setting: healed cuts and stabs leave a scar.</summary>
    internal static Func<bool> ScarSetting = () => true;

    /// <summary>The "Severe head wounds" setting: off, none are made and those already made are not drawn.</summary>
    internal static Func<bool> SevereHeadSetting = () => true;

    void Scar(Actor actor, List<BodyWoundEntry> healed)
    {
        if (healed.Count == 0 || !ScarSetting()) return;
        foreach (var entry in healed)
            changed |= actor.Scars.AddScar(entry);
    }

    /// <summary>Removes cut and bruise marks from body parts a living character has healed back to full health.</summary>
    void ClearHealedWounds(World world)
    {
        foreach (var (id, actor) in active)
        {
            if (!actor.Body.Snapshot().HasAny && !actor.Bruises.Snapshot().HasAny && actor.BrokenFingers == 0 && actor.BrokenToes == 0
                && (actor.CutFingers & ~actor.HealedFingers) == 0 && (actor.CutToes & ~actor.HealedToes) == 0 && actor.Hole is null
                && (actor.Head.Kind == SevereHeadWoundKind.None || actor.Head.Healed)) continue;
            if (!world.Characters.TryResolveNext(id, out int slot)
                || world.Characters.Cold(slot)?.Medical is not { Dead: false } medical) continue;
            bool Full(Func<BodyPartTemplate, bool> match)
            {
                bool any = false;
                foreach (var part in medical.Parts)
                {
                    if (!match(part.Template)) continue;
                    if (!float.IsFinite(part.Flesh) || !(part.MaxHp > 0) || StockHealth.Short(part.Flesh, part.MaxHp)) return false;
                    any = true;
                }
                return any;
            }
            bool Healed(int segment) => segment switch
            {
                0 or 1 or WoundSegments.LeftHand or WoundSegments.LeftDistalHand => Full(part => part.LimbSlot == 0),
                2 or 3 or WoundSegments.RightHand or WoundSegments.RightDistalHand => Full(part => part.LimbSlot == 1),
                4 or 5 or WoundSegments.LeftToes => Full(part => part.LimbSlot == 2),
                6 or 7 or WoundSegments.RightToes => Full(part => part.LimbSlot == 3),
                9 => Full(part => part.StringId is ArmourData.ChestPartId or GorePartIds.Stomach),
                8 or WoundSegments.Cheek or WoundSegments.Jaw => Full(part => part.Type == BodyPartType.Head),
                _ => false,
            };
            // A punch-through hole closes once the chest or stomach it went through is whole again, as the open cuts there do.
            if (actor.Hole is { } hole && Full(part => ChestHolePolicy.RegionOf(part.StringId) == hole.Region))
            {
                actor.Hole = null;
                changed = true;
                // With scars on, a round puckered scar where the fist went in and one where it came out the back (Scar checks the setting).
                closed.Clear();
                var shape = new WoundShape(Aspect: .7f, Depth: 1, Kind: WoundKind.Thrust);
                float size = Math.Clamp(hole.Radius / .08f, 1, 2.5f);
                closed.Add(new((int)(hole.Region == ChestHoleState.Chest ? WoundRegion.Chest : WoundRegion.Abdomen), new Wound(-1, .5f, default, shape, 1, 1, 0, size)));
                closed.Add(new((int)WoundRegion.Back, new Wound(-1, .5f, default, shape, 1, 1, 0, size)));
                Scar(actor, closed);
                if (trace) Console.WriteLine($"Brutality stock punch-through hole healed actor={id} region={hole.Region}");
            }
            // A torn scalp or broken skull mends once the head is whole again; a lost jaw does not grow back, its wound closes over with scar tissue.
            if (actor.Head.Kind != SevereHeadWoundKind.None && !actor.Head.Healed && preview is not ("jaw" or "scalp" or "skull") && Healed(8))
            {
                actor.Head = actor.Head.Kind == SevereHeadWoundKind.JawLost ? actor.Head with { Healed = true } : new(0);
                changed = true;
                if (trace) Console.WriteLine($"Brutality stock severe head wound healed actor={id}");
            }
            closed.Clear();
            if (actor.Body.ClearHealed(Healed, closed))
            {
                Scar(actor, closed);
                if (!actor.Body.Snapshot().HasAny) actor.Body = new();
                changed = true;
            }
            int fingers = actor.BrokenFingers;
            if ((fingers & StockBrokenFingers.LeftMask) != 0 && Healed(WoundSegments.LeftHand)) fingers &= ~StockBrokenFingers.LeftMask;
            if ((fingers & StockBrokenFingers.RightMask) != 0 && Healed(WoundSegments.RightHand)) fingers &= ~StockBrokenFingers.RightMask;
            if (fingers != actor.BrokenFingers)
            {
                actor.BrokenFingers = fingers;
                changed = true;
            }
            // Cut-off digits close over with skin once their hand or foot is whole again, as the healed limb stumps do.
            if (ScarSetting())
            {
                int healedFingers = actor.HealedFingers, healedToes = actor.HealedToes;
                if (Healed(WoundSegments.LeftHand)) healedFingers |= actor.CutFingers & StockBrokenFingers.LeftMask;
                if (Healed(WoundSegments.RightHand)) healedFingers |= actor.CutFingers & StockBrokenFingers.RightMask;
                if (Healed(WoundSegments.LeftToes)) healedToes |= actor.CutToes & StockBrokenFingers.LeftMask;
                if (Healed(WoundSegments.RightToes)) healedToes |= actor.CutToes & StockBrokenFingers.RightMask;
                if (healedFingers != actor.HealedFingers || healedToes != actor.HealedToes)
                {
                    (actor.HealedFingers, actor.HealedToes) = (healedFingers, healedToes);
                    changed = true;
                    if (trace) Console.WriteLine($"Brutality stock healed digit stumps actor={id} fingers={healedFingers:X} toes={healedToes:X}");
                }
            }
            int brokenToes = actor.BrokenToes;
            if ((brokenToes & StockBrokenFingers.LeftMask) != 0 && Healed(WoundSegments.LeftToes)) brokenToes &= ~StockBrokenFingers.LeftMask;
            if ((brokenToes & StockBrokenFingers.RightMask) != 0 && Healed(WoundSegments.RightToes)) brokenToes &= ~StockBrokenFingers.RightMask;
            if (brokenToes != actor.BrokenToes)
            {
                actor.BrokenToes = brokenToes;
                changed = true;
            }
            if (actor.Bruises.ClearHealed(Healed))
            {
                if (!actor.Bruises.Snapshot().HasAny) actor.Bruises = new();
                changed = true;
            }
        }
    }

    internal static bool QueuePreview(World world, CharacterId id, int slot, CharacterCold cold, string kind, int variant)
    {
        if (!Enabled || For(world) is not { } state || cold.Medical is not { } medical) return false;
        var next = world.Characters.Next[slot];
        if (kind == "severe")
        {
            if (cold.Race?.IsRobot != false || !medical.Parts.Any(part => part.Template.Type == BodyPartType.Head)) return false;
            var wound = variant switch { 0 => SevereHeadWoundKind.JawLost, 1 => SevereHeadWoundKind.Scalp, _ => SevereHeadWoundKind.BrokenSkull };
            var facing = new Vector2(MathF.Sin(next.Yaw), MathF.Cos(next.Yaw));
            var placement = HeadWoundPlacementPolicy.Estimate(-facing, next.Yaw, 2, 55, Rng.Key(id));
            state.Find(id, cold).Head = BrutalityHeadPolicy.Apply(new(3), 100, 55, wound, CombatWoundMechanism.Slash, 1, placement, forceForm: true);
        }
        else
        {
            int region = kind == "stomach" ? ChestHoleState.Abdomen : ChestHoleState.Chest;
            if (medical.Parts.FirstOrDefault(part => part.Template.Vital
                    && ChestHolePolicy.RegionOf(part.Template.StringId) == region) is not { } hitPart) return false;
            var actor = state.Find(id, cold);
            actor.Hole = ChestHolePolicy.Preview(variant, region);
            actor.PunchTick = world.Tick;
            if (variant >= 3) world.Commands.Enqueue(new DebugDamage([id], 5000, hitPart.Template.StringId) { Tick = world.Tick + 1 });
        }
        state.changed = true;
        return true;
    }

    static readonly bool boltPreview = preview == "bolts";

    void Preview(World world)
    {
        if (previewed || world.Tick < 90) return;
        if (boltPreview)
        {
            // Sandbox only: the first living person takes a crossbow bolt in each arm, each leg, the chest and the head, shot from in front.
            var characters = world.Characters;
            for (int slot = 0; slot < characters.HighWater; slot++)
                if (characters.Next[slot] is { Alive: true } next && characters.Cold(slot) is
                    { IsPlayer: false, Fighter.IsAnimal: false, Medical: { Dead: false } medical } cold)
                {
                    previewed = true;
                    var id = new CharacterId(slot, next.Generation);
                    float yaw = next.Yaw;
                    var travel = -new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
                    for (int part = 0; part < medical.Parts.Count; part++)
                    {
                        var hit = new CombatHit(world.Tick, CombatHitSource.Projectile, CharacterId.None, id, 0, part, part,
                            new HitDamage(0, 0, medical.Parts[part].MaxHp * .5f), default, default, travel, yaw, -1, false, true, true, false);
                        ObserveProjectile(world, hit);
                        // Real damage too, or the wounds heal away at once on a part at full health.
                        world.Commands.Enqueue(new DebugDamage([id], medical.Parts[part].MaxHp * .3f, medical.Parts[part].Template.StringId) { Tick = world.Tick + 1 });
                    }
                    return;
                }
            return;
        }
        if ((fingerPreview | fingerCutPreview | toePreview | toeCutPreview) != 0)
        {
            // Sandbox only: every living person, the player's too, gets the requested cut and broken fingers, the broken with their bruise.
            previewed = true;
            var characters = world.Characters;
            for (int slot = 0; slot < characters.HighWater; slot++)
                if (characters.Next[slot] is { Alive: true } next && characters.Cold(slot) is
                    { Fighter.IsAnimal: false, Race.IsRobot: false, Medical.Dead: false } cold)
                {
                    var actor = Find(new CharacterId(slot, next.Generation), cold);
                    // The preview cuts only while the mod setting allows severed fingers and toes.
                    actor.CutFingers = cutDigits ? fingerCutPreview : 0;
                    actor.BrokenFingers = fingerPreview & ~fingerCutPreview;
                    actor.CutToes = cutDigits ? toeCutPreview : 0;
                    actor.BrokenToes = toePreview & ~toeCutPreview;
                    for (int side = 0; side < 2; side++)
                        if ((actor.BrokenToes >> side * StockBrokenFingers.FingersPerHand & StockBrokenFingers.LeftMask) != 0)
                            actor.Bruises.BruiseToes(world.Tick, slot, 40, 100, -1, left: side == 0, new(0, 0, 1));
                    for (int side = 0; side < 2; side++)
                        if ((actor.BrokenFingers >> side * StockBrokenFingers.FingersPerHand & StockBrokenFingers.LeftMask) != 0)
                            actor.Bruises.BruiseFingers(world.Tick, slot, 40, 100, -1, left: side == 0, new(side == 0 ? 1 : -1, 0, 0));
                    changed = true;
                }
            Console.WriteLine($"Brutality stock finger preview broken={fingerPreview:X} cut={fingerCutPreview:X} toes broken={toePreview:X} cut={toeCutPreview:X} allowed={cutDigits}");
            return;
        }
#if BRUTALITY_STOCK_SAVE_PROBE
        bool mixed = preview == "head-mixed";
        bool sustained = mixed || preview == "head-sustained";
        if (mixed && world.Tick < 400 || sustained && world.Tick < nextHeadWave) return;
        int wave = 0;
        if (!sustained &&
#else
        if (
#endif
            preview is not
            ("jaw" or "jaw-healed" or "scalp" or "skull" or "chest" or "back" or "stomach" or "bowels" or "punch-chest" or "punch-stomach"
            or "attached" or "head-vertical" or "head-transverse" or "head-oblique")) return;
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Next[slot] is not { Alive: true } next || table.Cold(slot) is not
                { IsPlayer: false, Fighter.IsAnimal: false, Race.IsRobot: false, Medical: { Dead: false } medical } cold) continue;
#if BRUTALITY_STOCK_SAVE_PROBE
            if (mixed && slot <= 12) continue;
#endif
            if (preview == "bowels" && cold.Race?.Name is not ("Greenlander" or "Scorchlander")) continue;
            var id = new CharacterId(slot, next.Generation);
            var actor = Find(id, cold);
            var facing = new Vector2(MathF.Sin(next.Yaw), MathF.Cos(next.Yaw));
            var travel = facing * (preview == "back" ? 1 : -1);
#if BRUTALITY_STOCK_SAVE_PROBE
            if (sustained || preview is "attached" or "head-vertical" or "head-transverse" or "head-oblique")
#else
            if (preview is "attached" or "head-vertical" or "head-transverse" or "head-oblique")
#endif
            {
                if (medical.Parts.FirstOrDefault(part => part.Template.Type == BodyPartType.Head) is not { } part) continue;
                string angle = preview == "attached" ? "oblique" : preview![5..];
#if BRUTALITY_STOCK_SAVE_PROBE
                if (sustained) angle = (previewedHeads % 3) switch { 0 => "vertical", 1 => "oblique", _ => "transverse" };
#endif
                if (HeadCutPolicy.Preview(angle, visualSeed: Rng.Key(id), travel: travel, victimYaw: next.Yaw) is { } shape)
                    RecordHeadCut(world, id, shape);
                world.Commands.Enqueue(new DebugDamage([id], 5000, part.Template.StringId) { Tick = world.Tick + 1 });
            }
            else if (preview is "punch-chest" or "punch-stomach")
            {
                int region = preview == "punch-stomach" ? ChestHoleState.Abdomen : ChestHoleState.Chest;
                actor.Hole = ChestHolePolicy.Preview(1, region);
                actor.PunchTick = world.Tick;
            }
            else if (preview is "jaw" or "jaw-healed" or "scalp" or "skull")
            {
                var kind = preview is "jaw" or "jaw-healed" ? SevereHeadWoundKind.JawLost : preview == "scalp" ? SevereHeadWoundKind.Scalp : SevereHeadWoundKind.BrokenSkull;
                var placement = HeadWoundPlacementPolicy.Estimate(travel, next.Yaw, 2, 55, Rng.Key(id));
                int previewProfile = kind == SevereHeadWoundKind.JawLost
                    && int.TryParse(Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_JAW_VARIANT"), out int jawVariant) ? jawVariant : 1;
                if (kind == SevereHeadWoundKind.JawLost && previewProfile == 1 && Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_JAW_VARIANT") is null) previewProfile = 0;
                actor.Head = BrutalityHeadPolicy.Apply(new(3), 100, 55, kind, CombatWoundMechanism.Slash, previewProfile, placement, forceForm: true)
                    with { Healed = preview == "jaw-healed" };
            }
            else
            {
                string partId = preview is "stomach" or "bowels" ? GorePartIds.Stomach : ArmourData.ChestPartId;
                int part = -1;
                for (int i = 0; i < medical.Parts.Count; i++)
                    if (medical.Parts[i].Template.StringId == partId) { part = i; break; }
                if (part < 0) continue;
                var hit = new CombatHit(world.Tick, CombatHitSource.Melee, id, id, 0, 0, part, new(65, 0, 0), default, next.Position,
                    new(travel.X, 0, travel.Y), next.Yaw, 2, false, true, true, false);
                actor.Body.Apply(hit, medical.Parts[part].Template, medical.Parts[part].MaxHp, CombatWoundMechanism.Slash, 3);
                if (preview == "bowels") actor.Body.BellyHits = 10;
            }
            changed = true;
#if BRUTALITY_STOCK_SAVE_PROBE
            if (sustained)
            {
                previewed = ++previewedHeads >= (mixed ? 8 : 20);
                nextHeadWave = world.Tick + 100;
            }
            else
#endif
                previewed = true;
            Console.WriteLine($"Brutality stock wound preview style={preview} target={id} tick={world.Tick}");
#if BRUTALITY_STOCK_SAVE_PROBE
            if (sustained && !previewed && ++wave < 4) continue;
#endif
            return;
        }
    }

    static void CharacterWritten(World world, CharacterCold cold, SaveCharacter __result)
    {
        if (__result.Handle.IsNull || For(world) is not { } state || !state.retained.TryGetValue(cold, out var actor)) return;
        lock (state.saveGate)
        {
            if (actor.Owner is { } old && old != __result.Handle && ReferenceEquals(state.saved.GetValueOrDefault(old), actor))
                state.saved.Remove(old);
            actor.Owner = __result.Handle;
            state.saved[__result.Handle] = actor;
        }
    }

    public void Write(Stream stream)
    {
        SavedWound[] rows;
        lock (saveGate) rows = SavedRows().Take(SaveLimit + 1).ToArray();
        if (rows.Length > SaveLimit) throw new InvalidDataException("Too many saved Brutality wounds.");
        JsonSerializer.Serialize(stream, new Document(1, rows), json);
    }

    internal static byte[] MigrationBytes(IEnumerable<(Hand Key, BrutalityDurableState State)> source)
    {
        var rows = source.Select(row => new SavedWound(row.Key, new View(row.State.Wounds, row.State.SevereHead, row.State.ChestHole,
                row.State.Head is { Mode: HeadCutMode.NeckDetach or HeadCutMode.AttachedSplit } cut ? cut : null)))
            .Where(row => row.Wound.Body.HasAny || row.Wound.Head.HeavyHits > 0 || row.Wound.Hole is not null || row.Wound.AttachedHead is not null)
            .OrderBy(row => (row.Owner.Type, row.Owner.C, row.Owner.Cs, row.Owner.I, row.Owner.S)).ToArray();
        return JsonSerializer.SerializeToUtf8Bytes(new Document(1, rows), json);
    }

    public void Read(Stream stream)
    {
        Document? document;
        try { document = JsonSerializer.Deserialize<Document>(stream, json); }
        catch (JsonException) { return; }
        if (document is not { Version: 1, Rows.Length: <= SaveLimit }) return;
        foreach (var row in document.Rows)
            if (row is { Owner.IsNull: false, Wound: { Body.IsValid: true, Head.IsValid: true } wound }
                && (wound.Bruises is null || wound.Bruises is { IsValid: true })
                && (wound.Hole is null || wound.Hole.Value.IsValid)
                && (wound.AttachedHead is null || wound.AttachedHead is { IsValid: true, Mode: HeadCutMode.NeckDetach or HeadCutMode.AttachedSplit }))
            {
                if (!saved.TryGetValue(row.Owner, out var actor)) saved.Add(row.Owner, actor = new() { Owner = row.Owner });
                actor.Restore(wound);
            }
        lastSpawn = -1;
        changed = true;
    }

    IEnumerable<SavedWound> SavedRows() => saved.OrderBy(pair => (pair.Key.Type, pair.Key.C, pair.Key.Cs, pair.Key.I, pair.Key.S))
        .Select(pair => new SavedWound(pair.Key, pair.Value.Snapshot()))
        .Where(row => row.Wound.HasVisual || row.Wound.Head.HeavyHits > 0);

    public void Hash(ref StateHasher hash)
    {
        foreach (var (id, actor) in active.OrderBy(pair => Rng.Key(pair.Key)))
        {
            var view = actor.Snapshot();
            if (!view.HasVisual && view.Head.HeavyHits == 0) continue;
            hash.Add(id);
            HashWound(ref hash, view);
        }
        var live = active.Values.ToHashSet();
        foreach (var row in SavedRows())
        {
            if (live.Contains(saved[row.Owner])) continue;
            hash.Add(row.Owner.Type); hash.Add(row.Owner.C); hash.Add(row.Owner.Cs); hash.Add(row.Owner.I); hash.Add(row.Owner.S);
            HashWound(ref hash, row.Wound);
        }
    }

    static void HashWound(ref StateHasher hash, View wound)
    {
        hash.Add(wound.Body.StateKey()); hash.Add(wound.Head.HeavyHits); hash.Add((int)wound.Head.Kind);
        hash.Add(wound.Head.Profile); hash.Add((int)wound.Head.Mechanism); hash.Add(wound.Head.Healed); hash.Add(wound.Head.Placement is not null);
        if (wound.Head.Placement is { } place)
        {
            hash.Add(place.Point); hash.Add(place.Normal); hash.Add(place.Tangent);
            hash.Add(place.LengthScale); hash.Add(place.WidthScale);
        }
        hash.Add(wound.Hole is not null);
        if (wound.Hole is { } hole)
        {
            hash.Add(hole.Height); hash.Add(hole.Across); hash.Add(hole.Yaw); hash.Add(hole.Radius); hash.Add(hole.Entry); hash.Add(hole.Seed);
            hash.Add(hole.Region); hash.Add(hole.Aspect); hash.Add(hole.Tilt); hash.Add(hole.Tear); hash.Add(hole.Flare);
        }
        hash.Add(wound.AttachedHead is not null);
        if (wound.AttachedHead is { } attached) attached.Hash(ref hash);
        if (wound.Bruises is { HasAny: true } bruises) hash.Add(bruises.StateKey());
        if (wound.BrokenFingers != 0) hash.Add(wound.BrokenFingers);
        if (wound.CutFingers != 0) hash.Add(wound.CutFingers << 16);
        if (wound.BrokenToes != 0) hash.Add(wound.BrokenToes << 8);
        if (wound.CutToes != 0) hash.Add(wound.CutToes << 24);
    }
}
