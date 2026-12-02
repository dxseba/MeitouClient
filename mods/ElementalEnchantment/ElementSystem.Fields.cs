using Meitou.Simulation;
using Meitou.Simulation.Saving;

namespace Meitou.ElementalEnchantment;

/// <summary>
/// The profiles kept in the vanilla save as well (README "Model"): each player character's on its STATS record (<see cref="World.SaveFields"/>),
/// where the original keeps its own (its <c>CharStats::serialise</c> hook). An import brings the player's characters with these records but
/// without the mods' sidecar or the lasting ids, so a character met without a profile takes the one its record holds before any roll.
/// </summary>
sealed partial class ElementSystem
{
    const string FieldLayout = "ee profile", FieldXp = "ee xp", FieldCarry = "ee carry", FieldMain = "ee main", FieldSecond = "ee second",
        FieldFavoured = "ee favoured", FieldFlags = "ee flags";

    /// <summary>The fields' layout, written in <see cref="FieldLayout"/>.</summary>
    const int Layout = 1;

    const CharacterSaveRecord Stats = CharacterSaveRecord.Stats;

    /// <summary>A profile as its record's fields hold it.</summary>
    readonly record struct Fields(int Xp, int Carry, int Main, int Second, int Favoured, int Flags)
    {
        public static Fields Of(Profile p) => new(p.Xp, p.Carry, (int)p.Main, (int)p.Second, (int)p.Favoured, (p.Able ? 1 : 0) | (p.Rare ? 2 : 0));
    }

    /// <summary>What each character's record was last given, by lasting id.</summary>
    readonly Dictionary<ulong, Fields> _written = [];

    /// <summary>Writes each player character's profile to its record when it changed (serial step).</summary>
    void StoreFields(World world)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true, LastingId.IsNone: false } cold) continue;
            if (!_profiles.TryGetValue(cold.LastingId.Value, out var profile)) continue;

            var now = Fields.Of(profile);
            if (_written.TryGetValue(cold.LastingId.Value, out var was) && was == now) continue;

            Store(world.SaveFields, table.IdOf(slot), now);
            _written[cold.LastingId.Value] = now;
        }
    }

    static void Store(CharacterSaveFields fields, CharacterId id, Fields p)
    {
        fields.SetInt(id, Stats, FieldLayout, Layout);
        fields.SetInt(id, Stats, FieldXp, p.Xp);
        fields.SetInt(id, Stats, FieldCarry, p.Carry);
        fields.SetInt(id, Stats, FieldMain, p.Main);
        fields.SetInt(id, Stats, FieldSecond, p.Second);
        fields.SetInt(id, Stats, FieldFavoured, p.Favoured);
        fields.SetInt(id, Stats, FieldFlags, p.Flags);
    }

    /// <summary>The profile <paramref name="id"/>'s record holds (a save made with these fields, or an import of one); null without one.</summary>
    static Profile? Saved(World world, CharacterId id)
    {
        var f = world.SaveFields;
        if (f.Int(id, Stats, FieldLayout) != Layout) return null;

        int flags = f.Int(id, Stats, FieldFlags) ?? 1;
        return new Profile
        {
            Able = (flags & 1) != 0,
            Rare = (flags & 2) != 0,
            Xp = Math.Clamp(f.Int(id, Stats, FieldXp) ?? 0, 0, Elements.MaxXp),
            Carry = Math.Clamp(f.Int(id, Stats, FieldCarry) ?? 0, 0, 99),
            Main = (Element)Math.Clamp(f.Int(id, Stats, FieldMain) ?? 0, 0, 5),
            Second = (Element)Math.Clamp(f.Int(id, Stats, FieldSecond) ?? 0, 0, 5),
            Favoured = (Element)Math.Clamp(f.Int(id, Stats, FieldFavoured) ?? 1, 1, 5),
        };
    }
}
