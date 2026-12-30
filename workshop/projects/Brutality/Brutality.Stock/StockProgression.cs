using Meitou.Game.Host;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Data.Save;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Saving;

namespace Meitou.Brutality;

/// <summary>Owns the stock build's XP on the simulation thread and publishes values for the HUD.</summary>
internal sealed class StockProgression(GameConstants constants, BodyOptions options) : ICombatHitObserver, IModSaveData, IStateHashed, ISnapshotSource
{
    const int SaveVersion = 1, MaxSavedActors = 100_000;
    sealed class Actor(BrutalityProgress progress, Hand? key = null)
    {
        public BrutalityProgress Progress = progress;
        public Hand? Key = key;
    }

    static readonly ConditionalWeakTable<World, StockProgression> worlds = new();
    readonly ConditionalWeakTable<CharacterCold, Actor> retained = new();
    readonly Dictionary<CharacterId, Actor> live = [];
    // Parallel platoon saves must resolve the actor and move its handle as one operation.
    readonly System.Threading.Lock saveGate = new();
    readonly Dictionary<Hand, Actor> durable = [];
    readonly bool trace = Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_TRACE_HITS") == "1";
    readonly float xpMultiplier = MathF.Max(0, constants.ExpGainMultiplier);
    volatile IReadOnlyDictionary<CharacterId, float> published = new Dictionary<CharacterId, float>();
    long lastSpawn = -1;
    bool changed;
    readonly List<CharacterId> staleActors = [];

    internal XpService Xp { get; } = new(constants, options);
    internal static StockProgression? For(World world) => worlds.TryGetValue(world, out var progression)
        ? progression : world.Systems.OfType<StockProgression>().FirstOrDefault();
    internal float LevelFor(World world, CharacterId id) => Find(world, id)?.Progress.Level ?? 0;

    /// <summary>The "Gore without progression" setting: every gore tier open to everyone, whatever their Brutality level.</summary>
    internal static Func<bool> Unrestricted = () => false;

    /// <summary>The level the gore rules use: the earned Brutality level, or the maximum while the setting opens every tier.</summary>
    internal float GoreLevelFor(World world, CharacterId id) => Unrestricted() ? BrutalityProgress.MaximumLevel : LevelFor(world, id);
    internal bool TryExperience(CharacterId id, out float experience) => published.TryGetValue(id, out experience);

    internal sealed record Skill(CharacterId Id, float Xp);
    internal sealed record CombatView(Skill[] Skills, StockTorsoRules.CutRequest[] Cuts, StockLimbRules.Request[] Limbs, StockHeadRules.RemoteHead[] Heads, bool Unlocked,
        RemoteWound[]? Wounds = null, long WoundTick = 0);
    internal sealed record RemoteWound(CharacterId Owner, StockWoundRules.View State);

    StockWoundRules.Frame? sentFrame;
    RemoteWound[] sentWounds = [];

    RemoteWound[] WoundsFor(World world, StockWoundRules.Frame? frame)
    {
        if (ReferenceEquals(frame, sentFrame)) return sentWounds;
        // Leave room for skills and cut events in the shared 512 KiB packet.
        var rows = new List<RemoteWound>();
        int budget = 96 * 1024;
        if (frame != null)
        {
            foreach (var pair in frame.Actors.OrderByDescending(p => world.Characters.Cold(p.Key.Slot)?.IsPlayer == true)
                .ThenByDescending(p => p.Value.Scars?.HasAny == true).ThenBy(p => p.Key.Slot))
            {
                if (rows.Count >= 128 || budget < 128) break;
                var row = new RemoteWound(pair.Key, pair.Value);
                int bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(row, woundOptions).Length + 1;
                if (bytes > budget) continue;
                budget -= bytes;
                rows.Add(row);
            }
        }
        sentFrame = frame;
        return sentWounds = rows.ToArray();
    }

    static readonly System.Text.Json.JsonSerializerOptions woundOptions = new() { IncludeFields = true };

    object? ISnapshotSource.Publish(World world)
    {
        if (world.Players.Seats.Count < 2) return null;
        var skills = published.Where(p => world.Characters.Cold(p.Key.Slot)?.IsPlayer == true)
            .Take(512).Select(p => new Skill(p.Key, p.Value)).ToArray();
        var cuts = StockTorsoRules.CutOwners(world)
            .Select(id => StockTorsoRules.TryGetSaved(world, id, out var cut) ? cut : default)
            .Where(c => c.Shape.IsValid).OrderByDescending(c => c.Tick).Take(64).ToArray();
        var frame = StockWoundRules.FrameAt(world, world.Tick + 1);
        return new CombatView(skills, cuts, StockLimbRules.Recent(world), StockHeadRules.Recent(world), Unrestricted(),
            WoundsFor(world, frame), frame?.Tick ?? 0);
    }

    internal static float Experience(ClientSession session, CharacterId id) =>
        session is WorldSession local
            ? For(local.World) is { } system && system.TryExperience(id, out float xp) ? xp : 0
            : session.CurrentSnapshot.Extra<CombatView>()?.Skills.FirstOrDefault(x => x.Id == id)?.Xp ?? 0;

    internal static void Install(ModContext context, Func<bool> hudButton)
    {
        context.AddSkill(new ModSkill("brutality.stock", "Brutality", SkillColumn.Combat)
        {
            Start = 0, Group = "Melee",
            Description = "Brutality improves the chance to cleave on eligible melee hits.",
            Affects = ["Cleave chance and combat effects"],
            Training = ["Deal effective melee damage against challenging opponents."]
        });
        StockTrainingHook.Install(context);
        var write = typeof(SaveCapture).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Single(method => method.Name == "WriteCharacter" && method.ReturnType == typeof(SaveCharacter)
                && method.GetParameters().Any(parameter => parameter.ParameterType == typeof(CharacterCold)));
        context.Harmony.Patch(write, postfix: new HarmonyMethod(typeof(StockProgression), nameof(CharacterWritten)));
        var population = context.Population;
        WeakReference<StockProgression>? local = null;
        context.AddSystem("progression", _ =>
            {
                var system = new StockProgression(population.Bodies.Constants, population.BodyOptions);
                local = new(system);
                return system;
            },
            SystemAnchor.AfterPart(StandardParts.Combat));
        context.RegisterSnapshotExtra<CombatView>("combat-v1", new PortNetwork.ViewCodec<CombatView>());
        context.AddConsoleCommand("brutality-xp", "brutality-xp", "Selected actor and replicated torso cuts.", c =>
        {
            var view = c.Snapshot.Extra<CombatView>();
            if (c.Selected.Count == 0) return "Select a character first.";
            // Single-player worlds skip replication. Read the same immutable XP view as the stats panel.
            var id = c.Selected[0];
            if (view is null)
            {
                if (local is null || !local.TryGetTarget(out var system)) return "Waiting for a progression snapshot.";
                system.TryExperience(id, out float xp);
                return $"actor={id} xp={xp} level={new BrutalityProgress(xp).Level} unrestricted={Unrestricted()}";
            }
            var row = view.Skills.FirstOrDefault(x => x.Id == id) ?? new Skill(id, 0);
            return $"actor={row?.Id} xp={row?.Xp} level={new BrutalityProgress(row?.Xp ?? 0).Level} cuts={view?.Cuts.Length} active={StockTorsoFragments.RemoteCount} limbs={view?.Limbs.Length} detached={StockLimbFragments.RemoteCount} heads={view?.Heads.Length} unrestricted={view?.Unlocked}";
        });
        context.AddConsoleCommand("brutality-scars", "brutality-scars", "Replicated wound and scar owners.", c =>
        {
            var rows = c.Snapshot.Extra<CombatView>()?.Wounds;
            if (rows is null) return "No remote wound snapshot.";
            return $"wounded={rows.Length} scars=" + string.Join(",", rows.Where(r => r.State.Scars?.HasAny == true)
                .Select(r => $"{r.Owner}/{r.State.Scars!.StateKey():X}"));
        });
        StockProgressionUi.Install(context, hudButton);
        context.AddDebugCommand("Brutality level (0-100)", debug =>
        {
            if (debug.Selected.Count == 0) return "Select a character.";
            if (!float.TryParse(debug.Field, NumberStyles.Float, CultureInfo.InvariantCulture, out float level)
                || !float.IsFinite(level) || level is < 0 or > 100) return "Enter a level from 0 to 100.";
            debug.Enqueue(new SetLevelCommand(debug.Selected.ToArray(), level) { Tick = debug.Tick });
            return $"Brutality level {level:0.##} queued for {debug.Selected.Count} character(s).";
        }, hasField: true);
    }

    sealed record SetLevelCommand(CharacterId[] Characters, float Level) : SimCommand;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            switch (command)
            {
                case SetLevelCommand level:
                    foreach (var id in level.Characters) SetLevel(world, id, level.Level);
                    break;
                case DebugSetModSkills set when set.Skills.Contains("brutality.stock"):
                    foreach (var id in set.Characters) SetLevel(world, id, set.Value);
                    break;
                case DebugSetStatValues values when values.ModSkills.TryGetValue("brutality.stock", out float value):
                    foreach (var id in values.Characters) SetLevel(world, id, value);
                    break;
            }
        }
    }

    internal void SetLevel(World world, CharacterId id, float level)
    {
        if (Find(world, id) is not { } actor) return;
        if (!float.IsFinite(level)) return;
        actor.Progress = BrutalityProgress.FromLevel(Math.Clamp(level, 0, BrutalityProgress.MaximumLevel));
        changed = true;
    }

    void Bind(World world) => worlds.GetValue(world, _ => this);

    public void Schedule(World world)
    {
        Bind(world);
        if (lastSpawn == world.Characters.Spawns) return;
        lastSpawn = world.Characters.Spawns;
        // Seed NPCs from their starting combat skills, before this tick awards any native combat XP.
        for (int slot = 0; slot < world.Characters.HighWater; slot++)
            if (world.Characters.Next[slot] is { Alive: true } next) Find(world, new CharacterId(slot, next.Generation));
    }

    public void SlowWorld(World world)
    {
        if (StockHeadRules.Enabled) StockHeadRules.Step(world);
        if (StockTorsoRules.Enabled) StockTorsoRules.Step(world);
        if (StockLimbRules.Enabled) StockLimbRules.Step(world);
        staleActors.Clear();
        foreach (var id in live.Keys)
            if (!world.Characters.TryResolveNext(id, out _)) staleActors.Add(id);
        foreach (var id in staleActors) changed |= live.Remove(id);
        if (!changed) return;
        // The native stats panels read the skill snapshot. The mod's XP remains authoritative.
        foreach (var (id, actor) in live)
            if (world.Characters.Cold(id.Slot) is { Stats: { } stats } cold)
            {
                if (!published.TryGetValue(id, out float before) || before != actor.Progress.Experience)
                    stats.ModSkills.Set("brutality.stock", actor.Progress.Level);
                if (cold.IsPlayer && world.SaveFields.Float(id, CharacterSaveRecord.Stats, ImportXp) != actor.Progress.Experience)
                    world.SaveFields.SetFloat(id, CharacterSaveRecord.Stats, ImportXp, actor.Progress.Experience);
            }
        published = live.ToDictionary(pair => pair.Key, pair => pair.Value.Progress.Experience);
        changed = false;
    }

    public void HitResolved(World world, in CombatHit hit)
    {
        if (trace && hit.Source == CombatHitSource.Melee && hit.VictimWasAlive
            && world.Characters.TryResolveNext(hit.Attacker, out int sourceSlot)
            && world.Characters.Cold(sourceSlot)?.Fighter is { } fighter
            && world.Characters.TryResolveNext(hit.Victim, out int targetSlot)
            && world.Characters.Cold(targetSlot)?.Medical is { } target && (uint)hit.Part < (uint)target.Parts.Count)
        {
            var part = target.Parts[hit.Part];
            Console.WriteLine(FormattableString.Invariant($"Brutality stock resolved tick={hit.Tick} actor={hit.Attacker} target={hit.Victim} level={LevelFor(world, hit.Attacker):F1} part={part.Template.Name} direction={hit.CutDirection} unarmed={fighter.Unarmed} cut={hit.Damage.Cut:F1} blunt={hit.Damage.Blunt:F1} pierce={hit.Damage.Pierce:F1} hp={part.Flesh:F1}/{part.MaxHp:F1} dead={target.Dead}"));
        }
        if (StockWeaponStains.Enabled) StockWeaponStains.Observe(world, hit);
        if (StockHeadRules.Enabled) StockHeadRules.Observe(world, hit);
        if (StockWoundRules.Enabled && hit.Source == CombatHitSource.Projectile) StockWoundRules.ObserveProjectile(world, hit);
        if ((StockTorsoRules.Enabled || StockWoundRules.Enabled) && hit.Source == CombatHitSource.Melee && hit.VictimWasAlive
            && Find(world, hit.Attacker) is { } source)
        {
            float level = Unrestricted() ? BrutalityProgress.MaximumLevel : source.Progress.Level;
            if (StockWoundRules.Enabled) StockWoundRules.Observe(world, hit, level);
            if (StockTorsoRules.Enabled) StockTorsoRules.Observe(world, hit, level);
        }
        if (hit.Source != CombatHitSource.Melee || !hit.VictimWasAlive || !StockTrainingHook.TryConsume(world, hit, out var contact)
            || Find(world, hit.Attacker) is not { } attacker) return;
        float gained = attacker.Progress.Award(BrutalityPolicy.UsefulDamage(hit.Damage, contact.Remaining)
            * Math.Clamp(contact.Challenge, 0, 6) * xpMultiplier);
        if (!(gained > 0)) return;
        changed = true;
        if (trace) Console.WriteLine(FormattableString.Invariant($"Brutality stock training tick={hit.Tick} attacker={hit.Attacker} xp={gained:F3} total={attacker.Progress.Experience:F3}"));
    }

    const string ImportXp = "dxseba brutality xp";

    Actor? Find(World world, CharacterId id)
    {
        if (!world.Characters.TryResolveNext(id, out int slot) || world.Characters.Cold(slot) is not { } cold) return null;
        if (live.TryGetValue(id, out var actor)) return actor;
        lock (saveGate)
        {
            // Imports retain character STATS even when the mod sidecar is discarded.
            bool fresh = cold.IsPlayer && !retained.TryGetValue(cold, out _)
                && !(cold.Save is { Source.Handle.IsNull: false } saved && durable.ContainsKey(saved.Source.Handle));
            actor = ResolveLocked(world, cold);
            if (fresh && world.SaveFields.Float(id, CharacterSaveRecord.Stats, ImportXp) is { } xp && float.IsFinite(xp))
                actor.Progress = new(BrutalityProgress.ValidExperience(xp));
        }
        live.Add(id, actor);
        changed = true;
        return actor;
    }

    // Called only under saveGate, including first contact from the simulation.
    Actor ResolveLocked(World world, CharacterCold owner)
    {
        if (retained.TryGetValue(owner, out var actor)) return actor;
        Hand? key = owner.Save is { Source.Handle.IsNull: false } saved ? saved.Source.Handle : null;
        if (key is not { } known || !durable.TryGetValue(known, out actor))
        {
            var progress = !owner.IsPlayer && (world.Player.Faction < 0 || owner.Faction != world.Player.Faction)
                && owner.Stats is { } stats
                ? BrutalityProgress.FromCombat(stats) : new BrutalityProgress();
            actor = new Actor(progress, key);
            if (key is { } existing) durable.Add(existing, actor);
        }
        retained.Add(owner, actor);
        return actor;
    }

    static void CharacterWritten(World world, CharacterCold cold, SaveCharacter __result)
    {
        if (__result.Handle.IsNull) return;
        var progression = For(world) ?? world.Systems.OfType<StockProgression>().FirstOrDefault();
        if (progression is null) return;
        lock (progression.saveGate)
        {
            var actor = progression.ResolveLocked(world, cold);
            if (actor.Key is { } old && old != __result.Handle && progression.durable.TryGetValue(old, out var previous)
                && ReferenceEquals(previous, actor)) progression.durable.Remove(old);
            actor.Key = __result.Handle;
            progression.durable[__result.Handle] = actor;
        }
    }

    public void Write(Stream stream)
    {
        (Hand Key, float Experience)[] rows;
        lock (saveGate)
        {
            if (durable.Count > MaxSavedActors) throw new InvalidDataException("Too many saved Brutality actors.");
            rows = SavedRows().Select(row => (row.Key, row.Value.Progress.Experience)).ToArray();
        }
        WriteRows(stream, rows.Length, rows);
    }

    internal static byte[] MigrationBytes(IEnumerable<(Hand Key, float Experience)> source)
    {
        var rows = source.OrderBy(row => (row.Key.Type, row.Key.C, row.Key.Cs, row.Key.I, row.Key.S)).ToArray();
        using var stream = new MemoryStream();
        WriteRows(stream, rows.Length, rows);
        return stream.ToArray();
    }

    static void WriteRows(Stream stream, int count, IEnumerable<(Hand Key, float Experience)> rows)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(SaveVersion);
        writer.Write(count);
        foreach (var (key, experience) in rows)
        {
            writer.Write(key.Type); writer.Write(key.C); writer.Write(key.Cs); writer.Write(key.I); writer.Write(key.S);
            writer.Write(experience);
        }
    }

    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadInt32() != SaveVersion) throw new InvalidDataException("Unsupported stock Brutality save version.");
        int count = reader.ReadInt32();
        if (count is < 0 or > MaxSavedActors || stream.CanSeek && stream.Length - stream.Position != 24L * count)
            throw new InvalidDataException("Invalid stock Brutality save length.");
        var restored = new Dictionary<Hand, float>();
        for (int i = 0; i < count; i++)
        {
            var key = new Hand(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            float experience = reader.ReadSingle();
            if (key.IsNull || experience != BrutalityProgress.ValidExperience(experience) || !restored.TryAdd(key, experience))
                throw new InvalidDataException("Invalid stock Brutality save entry.");
        }
        lock (saveGate)
        {
            foreach (var (key, experience) in restored)
            {
                if (!durable.TryGetValue(key, out var actor)) durable.Add(key, actor = new(new BrutalityProgress(), key));
                actor.Progress = new(experience);
            }
        }
        changed = true;
    }

    public void Hash(ref StateHasher hash)
    {
        foreach (var (id, actor) in live.OrderBy(pair => Rng.Key(pair.Key)))
        {
            if (!(actor.Progress.Experience > 0)) continue;
            hash.Add(id);
            actor.Progress.Hash(ref hash);
        }
        var active = live.Values.ToHashSet();
        lock (saveGate)
        {
            foreach (var (key, actor) in SavedRows())
            {
                if (active.Contains(actor) || !(actor.Progress.Experience > 0)) continue;
                hash.Add(key.Type); hash.Add(key.C); hash.Add(key.Cs); hash.Add(key.I); hash.Add(key.S);
                actor.Progress.Hash(ref hash);
            }
        }
    }

    IEnumerable<KeyValuePair<Hand, Actor>> SavedRows() =>
        durable.OrderBy(pair => (pair.Key.Type, pair.Key.C, pair.Key.Cs, pair.Key.I, pair.Key.S));
}
