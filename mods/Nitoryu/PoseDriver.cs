using System.Collections.Concurrent;
using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>
/// One character's pose bookkeeping on the game side (<see cref="PoseDriver"/>), by slot.
/// </summary>
struct PoseSlot
{
    public CharacterId Id;
    public bool Published;
    public PoseMode LastMode;
    /// <summary>The one-shot clip (-1 none), its start tick, sequence and starting mode, and whether a block picked it.</summary>
    public int Clip;
    public long ClipStart;
    public int ClipSeq;
    public PoseMode ClipMode;
    public bool BlockPicked;
    /// <summary>The block's side as picked, and since when another side has held (long.MinValue: none).</summary>
    public int BlockSide;
    public long SideSince;
    /// <summary>The last defence asked of the fighter: the blow's side (1 to 9) and the attacker's angle off its facing (degrees, 900
    /// unknown).</summary>
    public int AskDirection;
    public float AskAngle;
    public long ParrySeen;
    public long BlockSeen;
    public long ParryTick;
    public int YieldSeq;
    /// <summary>The last foe fought and when (the chiburi's test).</summary>
    public CharacterId Foe;
    public long FoeTick;
    public long RunStart;
    /// <summary>The main weapon while dual (shown in the hand through the sheathe with <c>dual_sheathe_main_blade</c>).</summary>
    public string? MainWeapon;
    public bool MainBack;
}

/// <summary>
/// The game-thread side of the original's pose engine (its driver and clip requests): each tick, for every dual or left-handed character, the
/// pose mode, the move's clip and its progress, and which one-shot clip plays, published as a <see cref="PoseRequest"/> for the renderer
/// (<see cref="ArmsPose"/>). Deterministic (world ticks and <see cref="Rng"/>); it changes nothing in the world.
/// <para>
/// Clip choice (<b>Observed</b> from the spec of the original's driver): on entering a block, the side (a dodge 5; from behind and downward 1,
/// from behind sideways 2; outside the <c>dual_block_cone</c> 3 or 4) and by the blow's cut direction the overhead block, the angled ones
/// (<c>angled_block_swap</c> swaps them) or the one-blade block (the scissor X when it is on and a roll is even); from behind the held back
/// guards (rank <c>back_guard_min_tier</c> and up); a side held for 120 ms picks again. The second blade's parry plays the back guard (high
/// from above) from behind, else the off-hand block (the high block without it); a hit on the block its impact (a held guard its held hit,
/// from behind the main blade's back guard). A melee hit taken plays the hit clip unless it lands through a block, which makes the block
/// yield. The pair drawn plays the draw (back or hip); put away, the chiburi when the last foe (within 8 s) is dead, down or out, else the
/// sheathe.
/// </para>
/// </summary>
sealed class PoseDriver(NitoryuSession session)
{
    #region State

    /// <summary>
    /// The characters whose main blade shows in the hand while their sheathe clip plays (<c>dual_sheathe_main_blade</c>): the weapon and
    /// whether it is worn on the back.
    /// </summary>
    public static readonly ConcurrentDictionary<CharacterId, (string Weapon, bool Back)> Sheathing = new();

    /// <summary>
    /// The share of the draw clip after which the second blade is in the hand with <c>dual_draw_hold</c> (the hands at the hilts).
    /// </summary>
    public const float DrawHandOff = 0.45f;

    const float SideRepickMs = 120;
    const float ChiburiFoeMs = 8000;
    const float ParryValidMs = 1000;
    const float MovingSpeed = 0.05f;

    PoseSlot[] _slots = [];
    readonly Dictionary<int, int> _arms = [];
    AnimationLengths? _lengths;

    NitoryuConfig Config => session.Config;

    /// <summary>
    /// Makes room for <paramref name="count"/> slots (serial only).
    /// </summary>
    public void Grow(int count)
    {
        if (count <= _slots.Length) return;

        int old = _slots.Length;
        Array.Resize(ref _slots, Math.Max(count, old * 2));
        for (int i = old; i < _slots.Length; i++) Reset(ref _slots[i], CharacterId.None);
    }

    static void Reset(ref PoseSlot p, CharacterId id)
    {
        p = default;
        p.Id = id;
        p.Clip = -1;
        p.ClipStart = p.ParrySeen = p.BlockSeen = p.ParryTick = p.FoeTick = p.RunStart = long.MinValue / 2;
        p.SideSince = long.MinValue;
        p.AskAngle = 900;
        p.Foe = CharacterId.None;
    }

    ref PoseSlot Slot(CharacterId id)
    {
        ref var p = ref _slots[id.Slot];
        if (p.Id != id) Reset(ref p, id);

        return ref p;
    }

    #endregion

    #region Tick

    /// <summary>
    /// Whether the character needs a request this tick: dual, left-handed with the pose engine, or still playing a clip.
    /// </summary>
    public bool Wanted(World world, CharacterId id, in DualFighter s) =>
        (uint)id.Slot < (uint)_slots.Length && (s.Dual || s.LeftHand || Busy(world, ref Slot(id)));

    /// <summary>
    /// The character's request for this tick (serial update): its mode, clip choices and state, published for the renderer.
    /// </summary>
    public void Step(World world, NitoryuSystem system, CharacterId id, CharacterCold cold, ref DualFighter s, bool engine)
    {
        _lengths = system.Lengths;
        ref var p = ref Slot(id);
        if (!engine)
        {
            Drop(ref p);
            return;
        }

        var (mode, clip, progress, rate) = ModeOf(world, system, id, ref s);
        Remember(world, system, ref p, cold, ref s);
        Blocks(world, ref p, ref s, mode, system);
        Parries(world, ref p, ref s);
        p.LastMode = mode;
        if (!Busy(world, ref p)) EndClip(ref p);

        PoseRequests.Table[id] = Request(world, system, ref p, cold, ref s, mode, clip, progress, rate);
        p.Published = true;
    }

    /// <summary>
    /// The character is not posed by the engine: its request is withdrawn.
    /// </summary>
    public void Drop(CharacterId id)
    {
        if ((uint)id.Slot >= (uint)_slots.Length) return;

        ref var p = ref _slots[id.Slot];
        if (p.Id == id) Drop(ref p);
    }

    void Drop(ref PoseSlot p)
    {
        if (p.Published) PoseRequests.Table.TryRemove(p.Id, out _);
        Sheathing.TryRemove(p.Id, out _);
        p.Published = false;
        p.Clip = -1;
    }

    /// <summary>
    /// The foe being fought and the main weapon.
    /// </summary>
    void Remember(World world, NitoryuSystem system, ref PoseSlot p, CharacterCold cold, ref DualFighter s)
    {
        var slot = system.Combat?.StateOf(p.Id) ?? CombatSlot.Fresh(p.Id.Generation);
        if (slot.TargetSlot >= 0 && world.Characters.IdOf(slot.TargetSlot) is var foe && foe.Generation == slot.TargetGeneration)
            (p.Foe, p.FoeTick) = (foe, world.Tick);

        if (s.Dual && cold.Fighter?.Weapon is { } main) (p.MainWeapon, p.MainBack) = (main.Data.StringId, cold.Fighter.WeaponIsBack);
    }

    #endregion

    #region Mode

    /// <summary>
    /// The pose mode and the move's clip: left-handed 5; attacking by the move's <c>nitoryu arms</c> (0: by its kind, a strike swapped, the
    /// others twin; 1 swap, 2 twin, 3 hold; a technique of the game a hold; a twin clip forces twin); blocking or dodging 4; else 0.
    /// </summary>
    (PoseMode Mode, int Clip, float Progress, float Rate) ModeOf(World world, NitoryuSystem system, CharacterId id, ref DualFighter s)
    {
        if (s.LeftHand) return (PoseMode.Lefty, -1, 0, 0);
        if (system.Combat is not { } combat) return (PoseMode.Mirror, -1, 0, 0);

        var slot = combat.StateOf(id);
        if (slot.AttackTech >= 0 && slot.AttackTicks > 0) return Attack(world, system, slot);
        if (slot.ReactTech >= 0 && slot.ReactTicks > 0 && combat.Techniques[slot.ReactTech].IsBlock) return (PoseMode.Block, -1, 0, 0);

        return (PoseMode.Mirror, -1, 0, 0);
    }

    (PoseMode, int, float, float) Attack(World world, NitoryuSystem system, in CombatSlot slot)
    {
        float progress = Math.Clamp((world.Tick - slot.AttackStart) / (float)slot.AttackTicks, 0, 1);
        float rate = 1 / (slot.AttackTicks * world.TickSeconds);
        var move = system.Moves.Of(slot.AttackTech);
        if (move is null) return (PoseMode.Hold, -1, progress, rate);

        var mode = ArmsMode(move);
        int clip = session.Settings.Animations && ClipTable.IndexOf(move.Track) is >= 0 and var c && Config.ClipOn(ClipTable.All[c].Switch) ? c : -1;
        if (clip >= 0 && ClipTable.ForcesTwin(clip)) mode = PoseMode.Twin;

        return (mode, clip, progress, rate);
    }

    PoseMode ArmsMode(Move move)
    {
        if (!_arms.TryGetValue(move.Index, out int arms))
            _arms[move.Index] = arms = session.Data.Find(move.Tech.StringId)?.GetInt("nitoryu arms") ?? 0;

        return arms switch
        {
            1 => PoseMode.Swap,
            2 => PoseMode.Twin,
            3 => PoseMode.Hold,
            _ => move.Kind == MoveKind.Strike ? PoseMode.Swap : PoseMode.Twin,
        };
    }

    #endregion

    #region Blocks

    /// <summary>
    /// The latest defence asked of a dual fighter (its own step, any thread): the blow's side and the attacker's angle off the facing.
    /// </summary>
    public void Asked(World world, in DefenceChoiceAsk ask)
    {
        if ((uint)ask.Defender.Slot >= (uint)_slots.Length || _slots[ask.Defender.Slot].Id != ask.Defender) return;

        ref var p = ref _slots[ask.Defender.Slot];
        var prev = world.Characters.Previous;
        var me = prev[ask.Defender.Slot];
        var them = prev[ask.Attacker.Slot];
        var to = new Vector2(them.Position.X - me.Position.X, them.Position.Z - me.Position.Z);
        float facing = MathF.Atan2(MathF.Sin(me.Yaw), MathF.Cos(me.Yaw));
        float angle = to.LengthSquared() > 1e-6f ? Wrap(MathF.Atan2(to.X, to.Y) - facing) * 180 / MathF.PI : 900;
        (p.AskDirection, p.AskAngle) = (ask.Direction, angle);
    }

    static float Wrap(float a) => MathF.IEEERemainder(a, 2 * MathF.PI);

    /// <summary>
    /// On entering a block, its clip by side and cut direction; a side change held for 120 ms picks again.
    /// </summary>
    void Blocks(World world, ref PoseSlot p, ref DualFighter s, PoseMode mode, NitoryuSystem system)
    {
        if (mode != PoseMode.Block)
        {
            p.BlockPicked = false;
            p.SideSince = long.MinValue;
            return;
        }

        int side = SideOf(ref p, Dodging(system, p.Id));
        if (p.LastMode != PoseMode.Block)
        {
            PickBlock(world, ref p, ref s, side);
            return;
        }

        if (side == p.BlockSide)
        {
            p.SideSince = long.MinValue;
            return;
        }

        if (p.SideSince == long.MinValue) p.SideSince = world.Tick;
        if (Ms(world, world.Tick - p.SideSince) >= SideRepickMs) PickBlock(world, ref p, ref s, side);
    }

    static bool Dodging(NitoryuSystem system, CharacterId id) =>
        system.Combat is { } combat && combat.StateOf(id) is { ReactTech: >= 0 } slot && combat.Techniques[slot.ReactTech].IsDodge;

    /// <summary>
    /// The block's side: a dodge 5; from behind downward (7) 1, from behind sideways (8, 9) 2; within 900 but outside the cone 3 (to the
    /// left) or 4; else 0.
    /// </summary>
    int SideOf(ref PoseSlot p, bool dodge)
    {
        if (dodge) return 5;
        if (p.AskDirection == 7) return 1;
        if (p.AskDirection is 8 or 9) return 2;

        float cone = Config.DualBlockCone;
        float angle = MathF.Abs(p.AskAngle);
        if (cone < 180 && angle > cone && angle < 900) return p.AskAngle > 0 ? 3 : 4;

        return 0;
    }

    void PickBlock(World world, ref PoseSlot p, ref DualFighter s, int side)
    {
        p.BlockSide = side;
        p.SideSince = long.MinValue;
        int clip = side switch
        {
            0 => FrontBlock(world, ref p),
            1 => BackHold(ref s, ClipTable.BackGuardHighHeld),
            2 => BackHold(ref s, ClipTable.BackGuardLowHeld),
            _ => -1,
        };

        p.BlockPicked = clip >= 0;
        if (clip >= 0) Start(world, ref p, clip, PoseMode.Block);
    }

    int FrontBlock(World world, ref PoseSlot p)
    {
        bool swap = Config.AngledBlockSwap;
        return p.AskDirection switch
        {
            1 or 7 => On(ClipTable.OverheadBlock),
            2 or 8 => On(swap ? ClipTable.AngledRight : ClipTable.AngledLeft),
            3 or 9 => On(swap ? ClipTable.AngledLeft : ClipTable.AngledRight),
            _ => OneBladeBlock(world, ref p),
        };
    }

    /// <summary>
    /// The one-blade block when it is on and the scissor X is off or a roll is odd, else the scissor X when on, else none.
    /// </summary>
    int OneBladeBlock(World world, ref PoseSlot p)
    {
        bool scissor = Clip(ClipTable.ScissorBlock);
        bool odd = (Roll(world, ref p, 1) & 1) == 1;
        if (Clip(ClipTable.MainBlock) && (!scissor || odd)) return ClipTable.MainBlock;

        return scissor ? ClipTable.ScissorBlock : -1;
    }

    int BackHold(ref DualFighter s, int clip) => Config.BackGuardHold && s.Tier >= Config.BackGuardMinTier && Clip(clip) ? clip : -1;

    /// <summary>
    /// A new second-blade parry: from behind (with <c>back_guard</c>) the high back guard from above (or, the side unknown, on an odd roll),
    /// else the low one; from the front the off-hand block, else the high block; none under a held guard. A main-blade block's hit: the held
    /// guard's hit, from behind the main blade's back guard, else the current block's impact.
    /// </summary>
    void Parries(World world, ref PoseSlot p, ref DualFighter s)
    {
        if (s.LastParry != p.ParrySeen)
        {
            (p.ParrySeen, p.ParryTick) = (s.LastParry, s.LastParry);
            if (!Held(world, ref p) && ParryClip(world, ref p) is >= 0 and var clip) Start(world, ref p, clip, p.LastMode);
        }

        if (s.LastBlock == p.BlockSeen) return;

        p.BlockSeen = s.LastBlock;
        if (BlockHitClip(ref p) is >= 0 and var hit) Start(world, ref p, hit, PoseMode.Block);
    }

    int ParryClip(World world, ref PoseSlot p)
    {
        if (p.AskDirection >= 7 && Clip(ClipTable.BackGuardHigh))
        {
            bool high = p.AskDirection == 7 || p.AskDirection == 0 && (Roll(world, ref p, 2) & 1) == 1;
            return high ? ClipTable.BackGuardHigh : ClipTable.BackGuardLow;
        }

        return Clip(ClipTable.OffhandBlock) ? ClipTable.OffhandBlock : On(ClipTable.HighBlock);
    }

    int BlockHitClip(ref PoseSlot p)
    {
        if (p.Clip == ClipTable.BackGuardLowHeld) return ClipTable.BackGuardLowHeldHit;
        if (p.Clip == ClipTable.BackGuardHighHeld) return ClipTable.BackGuardHighHeldHit;
        if (p.AskDirection >= 7 && Clip(ClipTable.BackGuardLowMain))
            return p.AskDirection == 7 ? ClipTable.BackGuardHighMain : ClipTable.BackGuardLowMain;

        return p.Clip switch
        {
            ClipTable.AngledLeft => On(ClipTable.AngledLeftImpact),
            ClipTable.AngledRight => On(ClipTable.AngledRightImpact),
            ClipTable.OverheadBlock => On(ClipTable.OverheadBlockImpact),
            ClipTable.MainBlock => On(ClipTable.MainBlockImpact),
            _ => -1,
        };
    }

    #endregion

    #region Events

    /// <summary>
    /// A melee hit landed on a dual fighter (serial): through a block the block clip yields; else the hit clip plays unless the fighter is
    /// down, out or a ragdoll.
    /// </summary>
    public void HitTaken(World world, CharacterId victim)
    {
        if ((uint)victim.Slot >= (uint)_slots.Length) return;

        ref var p = ref Slot(victim);
        bool blocking = p.LastMode == PoseMode.Block || p.BlockPicked && ClipTable.IsBlock(p.Clip) && Busy(world, ref p);
        if (blocking)
        {
            p.YieldSeq++;
            return;
        }

        if (!Clip(ClipTable.HitTaken) || world.Characters.Cold(victim.Slot) is not { } cold || Down(cold)) return;

        Start(world, ref p, ClipTable.HitTaken, p.LastMode);
    }

    /// <summary>
    /// The pair came out (serial; not for a character met already drawn): the draw (back or hip), unless under foreign control.
    /// </summary>
    public void Drew(World world, CharacterId id, CharacterCold cold, bool hip)
    {
        if ((uint)id.Slot >= (uint)_slots.Length) return;

        ref var p = ref Slot(id);
        if (Foreign(world, id, cold) || !Clip(ClipTable.DualDraw)) return;

        Start(world, ref p, hip ? ClipTable.DualDrawHip : ClipTable.DualDraw, PoseMode.Mirror);
    }

    /// <summary>
    /// When the second blade reaches the hand after a draw at <paramref name="tick"/>: at once, or with <c>dual_draw_hold</c> once the hands
    /// are at the hilts (<see cref="DrawHandOff"/> of the draw clip).
    /// </summary>
    public long InHandAt(World world, CharacterId id, long tick, bool hip)
    {
        if (!Config.DualDrawHold || (uint)id.Slot >= (uint)_slots.Length || Slot(id).Clip is not (ClipTable.DualDraw or ClipTable.DualDrawHip))
            return tick;

        float length = _lengths?.Of(ClipTable.All[hip ? ClipTable.DualDrawHip : ClipTable.DualDraw].Track) ?? 0;
        return tick + (long)MathF.Ceiling(DrawHandOff * length / world.TickSeconds);
    }

    /// <summary>
    /// The pair went home (serial): the chiburi when the last foe (within 8 s) is dead, down or out, else the sheathe; none when the pair is
    /// not on the body, the fighter is down or under foreign control, a clip plays, or (<c>sheathe_yields_to_jobs</c>) its hands are busy.
    /// </summary>
    public void Sheathed(World world, CharacterId id, CharacterCold cold, bool carries, bool hip)
    {
        if ((uint)id.Slot >= (uint)_slots.Length) return;

        ref var p = ref Slot(id);
        if (!carries || Down(cold) || Foreign(world, id, cold) || Busy(world, ref p)) return;
        if (Config.SheatheYieldsToJobs && HandsBusy(cold, world.Characters.Previous[id.Slot].Task)) return;

        int clip = FoeDown(world, ref p) && Clip(ClipTable.Chiburi) ? (hip ? ClipTable.ChiburiHip : ClipTable.Chiburi)
            : Clip(ClipTable.DualSheathe) ? (hip ? ClipTable.DualSheatheHip : ClipTable.DualSheathe)
            : -1;
        if (clip < 0) return;

        Start(world, ref p, clip, PoseMode.Mirror);
        if (Config.DualSheatheMainBlade && p.MainWeapon is { } main) Sheathing[id] = (main, p.MainBack);
    }

    bool FoeDown(World world, ref PoseSlot p)
    {
        if (p.Foe.IsNone || Ms(world, world.Tick - p.FoeTick) > ChiburiFoeMs) return false;
        if (!world.Characters.IsAlive(p.Foe)) return true;

        return world.Characters.Cold(p.Foe.Slot) is { } foe && Down(foe);
    }

    /// <summary>
    /// A job that keeps the hands busy: treating, picking up, putting down, looting, or carrying someone (<b>Observed</b>: the original's
    /// whitelist of task types is longer; these are the hands jobs among them).
    /// </summary>
    static bool HandsBusy(CharacterCold cold, byte task) =>
        !cold.Carrying.IsNone || (Simulation.Movement.CharacterTask)task is Simulation.Movement.CharacterTask.Treat
            or Simulation.Movement.CharacterTask.PickUp or Simulation.Movement.CharacterTask.PutDown or Simulation.Movement.CharacterTask.Loot;

    #endregion

    #region Request

    PoseRequest Request(World world, NitoryuSystem system, ref PoseSlot p, CharacterCold cold, ref DualFighter s, PoseMode mode, int clip,
        float progress, float rate)
    {
        var hot = world.Characters.Previous[p.Id.Slot];
        float speed = new Vector2(hot.Velocity.X, hot.Velocity.Z).Length();
        bool moving = speed >= MovingSpeed;
        bool running = moving && hot.WalkSpeed > 0 && speed > hot.WalkSpeed * 1.25f;
        if (!running) p.RunStart = world.Tick;
        var slot = system.Combat?.StateOf(p.Id) ?? CombatSlot.Fresh(p.Id.Generation);
        bool down = Down(cold) || slot.Down;
        byte reaction = down ? (byte)2 : slot.StunUntil > world.Tick ? (byte)1 : (byte)0;
        float parryAge = Ms(world, world.Tick - p.ParryTick) <= ParryValidMs ? (world.Tick - p.ParryTick) * world.TickSeconds : -1;

        float seconds = world.TickSeconds;
        return new PoseRequest
        {
            Tick = world.Tick, Mode = mode, Mirrors = s.Dual || s.LeftHand, Armed = cold.InCombat,
            Moving = moving, Running = running, Speed = speed, RunSpeed = RunSpeedOf(cold), RunSeconds = (world.Tick - p.RunStart) * seconds,
            Foreign = Foreign(world, p.Id, cold), Rank = s.Dual ? s.Tier : 0, RunStance = RunStance(p.Id),
            AttackClip = clip, Progress = progress, ProgressRate = rate,
            Clip = p.Clip, ClipSeq = p.ClipSeq, ClipAge = (world.Tick - p.ClipStart) * seconds, ClipMode = p.ClipMode,
            YieldSeq = p.YieldSeq, ParryAge = parryAge, ParryTick = p.ParryTick,
            Reaction = Config.YieldToReactions ? reaction : (byte)0, Down = down,
        };
    }

    static float RunSpeedOf(CharacterCold cold) => cold is { Race: { } race, Stats: { } stats } ? Speed.RunValue(race, stats) : 0;

    /// <summary>
    /// The fighter's run stance: the set bits of <c>run_stances</c> (1 to 4, ascending, duplicates once) picked by a hash of the character's two
    /// handle words (here its slot and generation); none set is 4, the trail only.
    /// </summary>
    int RunStance(CharacterId id)
    {
        int mask = 0;
        foreach (int stance in Config.RunStances)
        {
            if (stance is >= 1 and <= 4) mask |= 1 << stance;
        }

        Span<int> candidates = stackalloc int[4];
        int count = 0;
        for (int k = 1; k <= 4; k++)
        {
            if ((mask & 1 << k) != 0) candidates[count++] = k;
        }

        return count == 0 ? 4 : candidates[(int)(StanceHash((uint)id.Slot, (uint)id.Generation) % (uint)count)];
    }

    /// <summary>
    /// The original's stance hash of two words.
    /// </summary>
    static uint StanceHash(uint a, uint b)
    {
        uint h = unchecked(((a << 6) + (a >> 2) + 0x7F4A7C15u + b) ^ (a * 0x9E3779B1u));
        h = unchecked(((h >> 16) ^ h) * 0x85EBCA6Bu);
        return h ^ (h >> 13);
    }

    #endregion

    #region Clips

    void Start(World world, ref PoseSlot p, int clip, PoseMode mode)
    {
        p.Clip = clip;
        p.ClipStart = world.Tick;
        p.ClipSeq++;
        p.ClipMode = mode;
    }

    void EndClip(ref PoseSlot p)
    {
        if (p.Clip >= 0) Sheathing.TryRemove(p.Id, out _);
        p.Clip = -1;
        p.BlockPicked = false;
    }

    /// <summary>
    /// Whether the one-shot clip still plays: within its length, a held guard while the block lasts.
    /// </summary>
    bool Busy(World world, ref PoseSlot p)
    {
        if (p.Clip < 0) return false;
        if (ClipTable.IsHeld(p.Clip) && p.LastMode == PoseMode.Block) return true;

        float length = _lengths?.Of(ClipTable.All[p.Clip].Track) ?? 1;
        return (world.Tick - p.ClipStart) * world.TickSeconds < length;
    }

    bool Held(World world, ref PoseSlot p) => ClipTable.IsHeld(p.Clip) && Busy(world, ref p);

    bool Clip(int clip) => session.Settings.Animations && Config.ClipOn(ClipTable.All[clip].Switch);

    int On(int clip) => Clip(clip) ? clip : -1;

    ulong Roll(World world, ref PoseSlot p, ulong salt) =>
        Rng.Hash(world.Seed, Rng.Key(p.Id), session.Purpose, (ulong)world.Tick << 8 | salt);

    /// <summary>Another mod drives the character's swings now (<c>[Compat] foreign_control</c>, <see cref="NitoryuSystem.ForeignControlled"/>).</summary>
    static bool Foreign(World world, CharacterId id, CharacterCold cold) => NitoryuSystem.Of(world)?.ForeignControlled(world, id, cold) == true;

    static bool Down(CharacterCold cold) => cold.Medical is { } medical && (medical.Incapacitated || medical.Prone);

    static float Ms(World world, long ticks) => ticks * world.TickSeconds * 1000;

    #endregion
}
