using System.Collections.Frozen;
using System.Numerics;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace Meitou.CombatLevels;

/// <summary>
/// Reads the levels in the tick's serial slow step, every 0.2 s: of the living, loaded characters with stats that are within the radius of the
/// selected character, are the player's, or are shown or under the pointer. Published whole on the <see cref="LevelBoard"/>.
/// <list type="bullet">
/// <item>True level (<b>Verified</b>, the original's <c>trueLevel</c>): the trained stats as stored.</item>
/// <item>Level now (<b>Verified</b>, its <c>actualLevel</c>; read for the player's characters and the shown one): each stat as injuries, hunger
/// and gear leave it (<c>StatGetter</c>); melee attack and defence are the combat figures (<c>CombatSystem.AttackSkill</c>,
/// <c>MeleeDefence</c> with the guard) through <see cref="CombatMath.GearAndInjury"/>; dodge is the effective dodge
/// (<c>EffectiveDodge</c>) when it makes sense and is lower than the injured dodge.</item>
/// </list>
/// </summary>
sealed class LevelScan(LevelBoard board) : ISnapshotSource
{
    /// <summary>
    /// The time between scans.
    /// </summary>
    const float ScanSeconds = 0.2f;

    /// <summary>
    /// The tick of the next scan.
    /// </summary>
    long _nextScan;
    LevelPacket? _packet;
    public object? Publish(World world) => _packet;

    /// <summary>
    /// Scans every 0.2 s; before the first frame the board is emptied.
    /// </summary>
    public void SlowWorld(World world)
    {
        if (world.Tick < _nextScan) return;

        _nextScan = world.Tick + Math.Max(1, (long)MathF.Round(ScanSeconds / world.TickSeconds));
        _packet = null;
        if (world.Players.Seats.Count > 1)
        {
            board.Levels = Scan(world, null).ToFrozenDictionary();
            _packet = new LevelPacket(board.Levels);
            return;
        }
        if (board.Interest is not { } wanted)
        {
            board.Clear();
            return;
        }

        board.Levels = Scan(world, wanted).ToFrozenDictionary();
    }

    /// <summary>
    /// The levels of the characters the frame wants.
    /// </summary>
    static Dictionary<CharacterId, Levels> Scan(World world, Interest? wanted)
    {
        var table = world.Characters;
        var next = table.Next;
        var previous = table.Previous;
        var levels = new Dictionary<CharacterId, Levels>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!next[slot].Alive || previous[slot].Dormant || table.Cold(slot) is not { Stats: { } stats } cold) continue;
            if (cold.Medical?.Dead == true) continue;

            var id = table.IdOf(slot);
            if (wanted is null && levels.Count >= LevelPacket.Max) break;
            bool asked = wanted is null || cold.IsPlayer || id == wanted.Me || id == wanted.Shown || id == wanted.Hovered;
            if (!asked && wanted is not null && (wanted.Me is null || Vector3.Distance(next[slot].Position, wanted.Centre) > wanted.Reach)) continue;

            bool now = wanted is null || cold.IsPlayer || id == wanted.Me || id == wanted.Shown;
            float health = HealthBonus(cold, CombatLevelsMod.Settings);
            levels[id] = new Levels(CombatMath.Level(Trained(stats)) + health,
                now ? CombatMath.Level(Now(world, slot, cold, stats)) + health : null);
        }

        return levels;
    }

    static float HealthBonus(CharacterCold cold, LevelSettings settings)
    {
        if (!settings.HealthBonus || cold.Medical is not { } body) return 0;
        float sum = 0;
        int count = 0;
        foreach (var part in body.Parts)
        {
            if (part.Template.Type is not (BodyPartType.Head or BodyPartType.Torso)) continue;
            float full = part.EffectiveBaseHp * part.HpMultiplier * part.BodyScale;
            if (!float.IsFinite(full) || full <= 0) continue;
            sum += full;
            count++;
        }

        if (count == 0 || !float.IsFinite(sum)) return 0;
        float ratio = sum / count / Math.Clamp(settings.HealthNormal, 10, 1000);
        return ratio > 1 ? MathF.Log2(ratio) * Math.Clamp(settings.HealthPerDoubling, 0, 50) : 0;
    }

    /// <summary>
    /// The trained stats as stored.
    /// </summary>
    static LevelStats Trained(CharacterStats s) =>
        new(s.Stored(StatsEnumerated.Strength), s.Stored(StatsEnumerated.Dexterity), s.Stored(StatsEnumerated.Toughness),
            s.Stored(StatsEnumerated.Dodge), s.Stored(StatsEnumerated.MeleeAttack), s.Stored(StatsEnumerated.MeleeDefence),
            s.Stored(StatsEnumerated.MartialArts), s.Stored(StatsEnumerated.Katanas), s.Stored(StatsEnumerated.Sabres),
            s.Stored(StatsEnumerated.Hackers), s.Stored(StatsEnumerated.Blunt), s.Stored(StatsEnumerated.HeavyWeapons),
            s.Stored(StatsEnumerated.Polearms));

    /// <summary>
    /// The stats now: injuries, hunger and gear applied.
    /// </summary>
    static LevelStats Now(World world, int slot, CharacterCold cold, CharacterStats stats)
    {
        float Injured(StatsEnumerated stat) => StatGetter.Get(cold, stat, unmodified: false);

        float attack = CombatMath.GearAndInjury(stats.Stored(StatsEnumerated.MeleeAttack), Injured(StatsEnumerated.MeleeAttack),
            CombatSystem.AttackSkill(world, slot));
        float defence = CombatMath.GearAndInjury(stats.Stored(StatsEnumerated.MeleeDefence), Injured(StatsEnumerated.MeleeDefence),
            CombatSystem.MeleeDefence(world, slot, guard: true));
        return new(Injured(StatsEnumerated.Strength), Injured(StatsEnumerated.Dexterity), Injured(StatsEnumerated.Toughness),
            Dodge(world, slot, stats, Injured(StatsEnumerated.Dodge)), attack, defence, Injured(StatsEnumerated.MartialArts),
            Injured(StatsEnumerated.Katanas), Injured(StatsEnumerated.Sabres), Injured(StatsEnumerated.Hackers), Injured(StatsEnumerated.Blunt),
            Injured(StatsEnumerated.HeavyWeapons), Injured(StatsEnumerated.Polearms));
    }

    /// <summary>
    /// The dodge now: the effective dodge when it is a number from 0 to twice the trained dodge plus 100 and lower than the injured one.
    /// </summary>
    static float Dodge(World world, int slot, CharacterStats stats, float injured)
    {
        if (CombatSystem.EffectiveDodge(world, slot, guard: true) is not { } effective || float.IsNaN(effective)) return injured;

        bool sensible = effective >= 0 && effective <= stats.Stored(StatsEnumerated.Dodge) * 2 + 100;
        return sensible && effective < injured ? effective : injured;
    }
}

sealed record LevelPacket(FrozenDictionary<CharacterId, Levels> Rows)
{
    internal const int Max = 2048;
}

sealed class LevelCodec : Simulation.Network.ISnapshotExtraCodec<LevelPacket>
{
    public void Write(BinaryWriter writer, LevelPacket extra)
    {
        writer.Write(extra.Rows.Count);
        foreach (var (id, level) in extra.Rows)
        {
            PortNetwork.Peer.WriteId(writer, id);
            writer.Write(level.True);
            writer.Write(level.Now ?? level.True);
        }
    }

    public LevelPacket Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count is < 0 or > LevelPacket.Max) throw new InvalidDataException();
        var rows = new Dictionary<CharacterId, Levels>(count);
        for (int i = 0; i < count; i++)
        {
            var id = PortNetwork.Peer.ReadId(reader);
            float trained = reader.ReadSingle(), current = reader.ReadSingle();
            if (!float.IsFinite(trained) || !float.IsFinite(current)) throw new InvalidDataException();
            rows[id] = new Levels(trained, current);
        }
        return new LevelPacket(rows.ToFrozenDictionary());
    }
}
