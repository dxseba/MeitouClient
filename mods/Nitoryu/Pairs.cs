using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using System.Runtime.CompilerServices;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;

namespace Meitou.Nitoryu;

/// <summary>What a pair of blades gives (README "What you pair").</summary>
readonly record struct PairTraits(bool LongShort, bool Equal, bool Mixed);

/// <summary>
/// Which weapons may pair (README "How to use it", FCS.md "Weapons"), of a character's worn pair (<see cref="Worn"/>: two on the back, or one on
/// the back and one on the hip): the WEAPON's <c>nitoryu dual wield</c> (1 always, 2 never, 0 by its
/// category), else the two vendor lists <c>Nitoryu weapons allowed / refused in a pair</c>, else the ini's <c>[Weapons] allow / refuse</c>, else its
/// <c>skill category</c> in <c>nitoryu weapon categories</c> (katanas and sabres as shipped). Heavy weapons, polearms and bows never pair, and the
/// second blade needs a <c>bare sword</c> mesh (else the pair fights with one).
/// </summary>
sealed class Pairs
{
    const string AllowedList = "51-Nitoryu.mod";
    const string RefusedList = "52-Nitoryu.mod";

    readonly GameDatabase _db;
    readonly CombatDatabase _combat;
    readonly NitoryuConfig _config;
    readonly HashSet<string> _allowed;
    readonly HashSet<string> _refused;
    readonly Dictionary<string, bool> _cache = [];
    readonly Lock _gate = new();
    readonly ConditionalWeakTable<ItemInstance, WeaponInstance> _seconds = new();

    public Pairs(GameDatabase db, CombatDatabase combat, NitoryuConfig config)
    {
        _db = db;
        _combat = combat;
        _config = config;
        _allowed = [.. ListIds(db, AllowedList), .. Ids(config.IniRaw("weapons.allow"))];
        _refused = [.. ListIds(db, RefusedList), .. Ids(config.IniRaw("weapons.refuse"))];
    }

    static IEnumerable<string> ListIds(GameDatabase db, string list) =>
        db.Find(list)?.GetReferences("weapons").Select(r => r.TargetStringId) ?? [];

    static IEnumerable<string> Ids(string text) => text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Whether the weapon may be one of a pair; with <paramref name="any"/> (the second button) blunt weapons and hackers too.</summary>
    public bool Allowed(WeaponData weapon, bool any) =>
        Allowed(weapon) || any && AnyKind(weapon) && !_refused.Contains(weapon.StringId) && _db.Find(weapon.StringId)?.GetInt("nitoryu dual wield") != 2;

    /// <summary>A blunt weapon or a hacker (the second button's kinds).</summary>
    public static bool AnyKind(WeaponData weapon) => weapon.SkillCategory is (int)WeaponCategory.Blunt or (int)WeaponCategory.Hackers;

    /// <summary>Whether the second button shows: the worn pair (<see cref="Worn"/>) is two of katanas, sabres, blunt and hackers, one of them blunt
    /// or a hacker that does not pair by the rules alone.</summary>
    public bool AnyButton(CharacterCold cold)
    {
        if (Worn(cold) is not var (first, second, _)) return false;

        bool kinds = Kind(first.Data) && Kind(second.Data);
        return kinds && (AnyKind(first.Data) && !Allowed(first.Data) || AnyKind(second.Data) && !Allowed(second.Data));

        static bool Kind(WeaponData w) => w.SkillCategory is (int)WeaponCategory.Katanas or (int)WeaponCategory.Sabres or (int)WeaponCategory.Blunt
            or (int)WeaponCategory.Hackers;
    }

    /// <summary>Whether the weapon may be one of a pair (cached per record).</summary>
    public bool Allowed(WeaponData weapon)
    {
        lock (_gate)
        {
            if (_cache.TryGetValue(weapon.StringId, out bool known)) return known;

            bool allowed = Decide(weapon);
            _cache[weapon.StringId] = allowed;
            return allowed;
        }
    }

    bool Decide(WeaponData weapon)
    {
        if (weapon.SkillCategory is (int)WeaponCategory.Heavy or (int)WeaponCategory.Polearms or (int)WeaponCategory.Bow) return false;

        int field = _db.Find(weapon.StringId)?.GetInt("nitoryu dual wield") ?? 0;
        if (field == 1 || _allowed.Contains(weapon.StringId)) return true;
        if (field == 2 || _refused.Contains(weapon.StringId)) return false;

        return _config.Categories.Contains(weapon.SkillCategory);
    }

    /// <summary>Whether the weapon has the left-hand blade mesh (<c>bare sword</c>).</summary>
    public bool HasBlade(WeaponData weapon) => _db.Find(weapon.StringId)?.GetPath("bare sword").Length > 0;

    /// <summary>The WEAPON's <c>nitoryu off hand damage</c> (1 when unset).</summary>
    public float OffHandFactor(WeaponData weapon) => _db.Find(weapon.StringId)?.GetFloat("nitoryu off hand damage", 1) ?? 1;

    /// <summary>The WEAPON's <c>nitoryu dual wielding xp</c>: 1 when unset, out of range or negative (0 is a value).</summary>
    public float XpFactor(WeaponData weapon)
    {
        float f = _db.Find(weapon.StringId)?.GetFloat("nitoryu dual wielding xp", 1) ?? 1;
        return f is >= 0 and < 1e6f ? f : 1;
    }

    /// <summary>
    /// A character's two weapons as the original takes them (<c>FUN_18002b820</c>, <c>FUN_18002b920</c>: two from the <c>back</c> section, one
    /// from <c>hip</c>): the first back weapon, and the second back weapon when the back holds two, else the hip one; null without both.
    /// <paramref name="SecondOnBack"/>: the second is the back section's second weapon (worn at <c>back2</c>).
    /// </summary>
    public (WeaponInstance First, WeaponInstance Second, bool SecondOnBack)? Worn(CharacterCold cold)
    {
        if (cold.Fighter is not { IsAnimal: false, BackWeapon: { } first } fighter) return null;
        if (SecondBack(cold) is { } back2) return (first, back2, true);

        return fighter.HipWeapon is { } hip ? (first, hip, false) : null;
    }

    /// <summary>
    /// The back section's second weapon (the engine's fighter keeps the first): built as the engine builds the first (its level x 0.01, maker
    /// and material), cached by item; null when the back holds fewer than two.
    /// </summary>
    WeaponInstance? SecondBack(CharacterCold cold)
    {
        if (cold.Inventory is not { } inventory) return null;

        var item = inventory.Items.Where(i => i.Section == "back" && i.Type == FcsRecordType.Weapon && _combat.Weapon(i.Record) is not null)
            .Skip(1).FirstOrDefault();
        return item is null ? null : _seconds.GetValue(item, i => WeaponInstance.Create(i.Level * 0.01f, _combat.Weapon(i.Record)!,
            _combat.Manufacturer(i.CompanyId), _combat.WeaponMaterial(i.MaterialId), _combat.Constants));
    }

    /// <summary>
    /// The second blade of a character: the other of its worn pair while one of them is in hand; null when the two do not pair or the second has
    /// no left-hand mesh. <c>OffIsBack</c>: drawn from the back; <c>Back2</c>: the back section's second weapon.
    /// </summary>
    public (WeaponInstance Off, bool OffIsBack, bool Back2)? SecondBlade(CharacterCold cold, bool any = false)
    {
        if (cold.Fighter?.Weapon is not { } main || Worn(cold) is not var (first, second, onBack)) return null;

        var off = ReferenceEquals(main, first) ? second : ReferenceEquals(main, second) ? first : null;
        if (off is null || !HasBlade(off.Data)) return null;

        bool? rule = Addons.Rule(main.Data, off.Data);
        if (rule == false || rule is null && (!Allowed(main.Data, any) || !Allowed(off.Data, any))) return null;

        bool back2 = onBack && ReferenceEquals(off, second);
        return (off, back2 || ReferenceEquals(off, first), back2);
    }

    /// <summary>
    /// The pair a character carries, drawn or not: the weapon in hand (else the first) and the other of its worn pair, when they pair as
    /// <see cref="SecondBlade"/> asks; null otherwise.
    /// </summary>
    public (WeaponInstance Main, WeaponInstance Off)? Carried(CharacterCold cold, bool any)
    {
        if (Worn(cold) is not var (first, second, _)) return null;

        var main = ReferenceEquals(cold.Fighter!.Weapon, second) ? second : first;
        var off = ReferenceEquals(main, first) ? second : first;
        if (!HasBlade(off.Data)) return null;

        bool? rule = Addons.Rule(main.Data, off.Data);
        return rule == false || rule is null && (!Allowed(main.Data, any) || !Allowed(off.Data, any)) ? null : (main, off);
    }

    /// <summary>Why a character with a worn pair has no second blade, for the log; null when it has one.</summary>
    public string? WhyNot(CharacterCold cold, bool any)
    {
        if (cold.Fighter?.Weapon is not { } main) return "no weapon in hand";
        if (Worn(cold) is not var (first, second, _)) return "not two weapons on the back, nor one on the back and one on the hip";

        var off = ReferenceEquals(main, first) ? second : ReferenceEquals(main, second) ? first : null;
        if (off is null) return "the weapon in hand is not one of the pair";
        if (!HasBlade(off.Data)) return $"'{off.Data.StringId}' has no 'bare sword' mesh";
        if (!Allowed(main.Data, any)) return $"'{main.Data.StringId}' (category {main.Data.SkillCategory}) may not pair";
        if (!Allowed(off.Data, any)) return $"'{off.Data.StringId}' (category {off.Data.SkillCategory}) may not pair";

        return SecondBlade(cold, any) is null ? "an add-on rule refuses the pair" : null;
    }

    /// <summary>The pair's traits by the blades' lengths (<c>nitoryu pair length</c> where set) and kinds.</summary>
    public PairTraits Traits(WeaponData a, WeaponData b)
    {
        float la = Length(a), lb = Length(b);
        float ratio = MathF.Max(la, lb) > 0 ? MathF.Min(la, lb) / MathF.Max(la, lb) : 1;
        bool mixed = a.SkillCategory != b.SkillCategory;
        return new PairTraits(ratio <= _config.PairShortRatio, ratio >= _config.PairEqualRatio, mixed);
    }

    float Length(WeaponData w) => _db.Find(w.StringId)?.GetFloat("nitoryu pair length") is > 0 and var set ? set : w.Length;

    /// <summary>The ids of the records <paramref name="type"/> that tick <paramref name="field"/>.</summary>
    public static HashSet<string> Ticked(GameDatabase db, FcsRecordType type, string field) =>
        [.. db.OfType(type).Where(r => r.GetBool(field)).Select(r => r.StringId)];
}
