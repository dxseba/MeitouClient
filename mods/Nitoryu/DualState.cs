using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>
/// One character's dual-wielding state, by slot. The serial update (<see cref="NitoryuSystem"/>) writes the first group; the combat hooks write
/// the second, each only for the character whose own step they run in (its attack choice, its defence choice, its blows' Commit).
/// </summary>
struct DualFighter
{
    // Set by the serial update.
    public CharacterId Id;
    public bool Dual;
    public bool Npc;
    public float Ambidexterity;
    public float Effective;
    public float Path;
    public int Tier;
    public WeaponInstance? Off;
    public bool OffIsBack;
    public bool OffIsBack2;
    public PairTraits Traits;
    public float Clumsy;
    public float Divided;
    /// <summary>The second weapon's attack and defence bonus, as applied (<c>off weapon bonus share</c>).</summary>
    public float OffAttack;
    public float OffDefence;
    /// <summary>Fighting left-handed with a crippled right arm (not <see cref="Dual"/>), and its damage and speed factor (0.7 / 0.85 at DW 50 to 1).</summary>
    public bool LeftHand;
    public float LeftDamage;
    public float LeftSpeed;
    public float LeftBlock;
    /// <summary>The pair's look: out now, the ticks of the last draw and sheathe, the second blade's side, whether the pair has been seen away
    /// (a draw then plays its clip) and the tick the second blade reaches the hand.</summary>
    public bool PairDrawn;
    public bool PairOut;
    public long DrawTick;
    public long SheatheTick;
    public bool OffHip;
    public bool SeenAway;
    public long InHandAt;
    public long LastFightTick;

    // Set by the combat hooks (ticks; long.MinValue: never).
    public int PickSeq;
    public int PickTech;
    public int LastMove;
    /// <summary>The attack number of the fighter's last riposte (the XP's riposte deed), -1 for none.</summary>
    public int RiposteSeq;
    /// <summary>The tick of the second blade's last parry that the game counted as a block (its weapon XP goes to the second skill).</summary>
    public long ParryXpTick;
    public long LastDouble;
    public long LastFinisher;
    public long LastParry;
    public long LastBlock;
    public long FlowUntil;
    public long FlowReadyAt;
    /// <summary>The ticks of the last attacks aimed at the fighter, newest at <see cref="IncomingNext"/> - 1 (flow counts up to 8).</summary>
    public IncomingTicks Incoming;
    public int IncomingNext;
    public float PendingXp;
    public float PendingOffXp;
    public bool OffBlowXp;
    public int OffBlowSeq;
    public int OffBlowBlow;
    public long ParryReported;
    public Dictionary<int, long>? Cooldowns;

    // Pressure on this character (as an enemy of a dual fighter), set in Commit.
    public int PressureStacks;
    public CharacterId PressureBy;
    public long PressureTick;

    // The twin strike in flight (scissor), the Mugen chain, the recent attackers (split).
    public int TwinSeq;
    public int TwinPart;
    public CharacterId TwinVictim;
    public long TwinTick;
    public long ChainUntil;
    /// <summary>The Cross's arm (the tick a special trigger last fired), the pending riposte of a main-blade block, the carried off-hand
    /// turn (its kind and tick), the long moves' shared dash cooldown and the walk-in mark.</summary>
    public long CrossArm;
    public long CounterAt;
    public MoveKind CarryKind;
    public long CarryAt;
    public bool WalkIn;
    /// <summary>The tick of the last swing another mod started for this player character (foreign control).</summary>
    public long ForeignAt;
    /// <summary>The moves this fighter picked since the serial update, for the shared play counts of the even pick.</summary>
    public List<(int Tier, int Move)>? Plays;
    public CharacterId Attacker0;
    public long Attacker0Tick;
    public CharacterId Attacker1;
    public long Attacker1Tick;

    public void ResetCombat()
    {
        PickSeq = -1;
        PickTech = -1;
        LastMove = -1;
        RiposteSeq = -1;
        ParryXpTick = long.MinValue / 2;
        LastDouble = LastFinisher = LastParry = LastBlock = long.MinValue / 2;
        FlowUntil = FlowReadyAt = long.MinValue / 2;
        for (int i = 0; i < IncomingTicks.Length; i++) Incoming[i] = long.MinValue / 2;
        IncomingNext = 0;
        Cooldowns = null;
        PressureStacks = 0;
        PressureBy = CharacterId.None;
        TwinSeq = -1;
        TwinVictim = CharacterId.None;
        ChainUntil = PressureTick = TwinTick = long.MinValue / 2;
        CrossArm = CounterAt = CarryAt = ForeignAt = long.MinValue / 2;
        CarryKind = MoveKind.None;
        Plays = null;
        Attacker0 = Attacker1 = CharacterId.None;
        Attacker0Tick = Attacker1Tick = DrawTick = SheatheTick = LastFightTick = long.MinValue / 2;
    }
}

/// <summary>A ring of the last <see cref="Length"/> attack ticks (the original's flow takes 1 to 8 attacks).</summary>
[System.Runtime.CompilerServices.InlineArray(Length)]
struct IncomingTicks
{
    public const int Length = 8;
    long _first;
}

/// <summary>The dual-wielding state of one world's characters, by slot (grown in the serial update only).</summary>
sealed class DualState
{
    DualFighter[] _slots = [];

    public int Count => _slots.Length;

    public ref DualFighter this[int slot] => ref _slots[slot];

    /// <summary>The state of <paramref name="slot"/> if it is the character <paramref name="id"/> and dual; else null.</summary>
    public bool IsDual(int slot, CharacterId id) => (uint)slot < (uint)_slots.Length && _slots[slot].Dual && _slots[slot].Id == id;

    /// <summary>Dual, or fighting left-handed, as the character <paramref name="id"/>.</summary>
    public bool IsActive(int slot, CharacterId id) =>
        (uint)slot < (uint)_slots.Length && (_slots[slot].Dual || _slots[slot].LeftHand) && _slots[slot].Id == id;

    public bool IsLeftHanded(int slot, CharacterId id) => (uint)slot < (uint)_slots.Length && _slots[slot].LeftHand && _slots[slot].Id == id;

    public bool IsDual(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Dual;

    /// <summary>Makes room for <paramref name="count"/> slots (serial only).</summary>
    public void Grow(int count)
    {
        if (count <= _slots.Length) return;

        int old = _slots.Length;
        Array.Resize(ref _slots, Math.Max(count, old * 2));
        for (int i = old; i < _slots.Length; i++) _slots[i].ResetCombat();
    }
}
