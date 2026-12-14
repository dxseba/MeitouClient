using System.Text.RegularExpressions;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace Meitou.KenshiRings;

sealed partial class RingEffects(PopulationData data, PopulationSystem? population, Dictionary<string, Rune[]> catalog)
    : ICombatHitFilter, ICombatHitObserver
{
    // Serial resolution only. No PRNG state to persist across a save or a replay.
    readonly List<CombatHit> _hits = [];

    static CharacterCold? Resolve(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int index) ? world.Characters.Cold(index) : null;

    IEnumerable<Rune> Active(CharacterCold? wearer, ulong seed)
    {
        if (wearer?.Inventory is not { } bag) yield break;
        foreach (var item in bag.Items)
        {
            if (item.Section is not ("KR_fingers" or "KR_toes") || !catalog.TryGetValue(item.Record, out var runes)) continue;
            ulong key = seed ^ (ulong)(1 + item.X + 4 * item.Y + (item.Section == "KR_toes" ? 8 : 0));
            foreach (var rune in runes)
            {
                key = Mix(key);
                if (key % 100 < (ulong)rune.Chance) yield return rune with { Roll = Mix(key) };
            }
        }
    }

    static bool Wearing(CharacterCold? cold) => cold?.Inventory?.Items.Exists(i => i.Section is "KR_fingers" or "KR_toes") == true;

    static ulong Mix(ulong n)
    {
        unchecked
        {
            n += 0x9E3779B97F4A7C15UL;
            n = (n ^ (n >> 30)) * 0xBF58476D1CE4E5B9UL;
            n = (n ^ (n >> 27)) * 0x94D049BB133111EBUL;
            return n ^ (n >> 31);
        }
    }

    static ulong Seed(World w, long tick, int a, int b, int seq = 0, int blow = 0) =>
        Mix(w.Seed ^ (ulong)tick ^ ((ulong)(uint)a << 32)) ^ Mix((ulong)(uint)b ^ ((ulong)(uint)seq << 32) ^ ((ulong)(uint)blow << 48));

    public void HitLanding(World world, ref PendingHit hit)
    {
        if (hit.Cancelled || hit.Source == CombatHitSource.Execution) return;
        bool shot = hit.Source == CombatHitSource.Projectile;
        ulong seed = Seed(world, hit.Tick, hit.Attacker.Slot, hit.Victim.Slot, hit.Sequence, hit.Blow);
        var packet = hit.Packet;
        float scale = 1;
        foreach (var r in Active(Resolve(world, hit.Attacker), seed))
        {
            if (!shot && r.Name == "AbsolutePenetration")
                packet = packet with { ArmourPenetration = packet.ArmourPenetration + r.Fraction };
        }
        foreach (var r in Active(Resolve(world, hit.Victim), ~seed))
        {
            if (shot && r.Name == "Bulletproof") scale = 0;
            if (!shot && r.Name == "DamageNullification") scale *= Math.Max(0, 1 - r.Fraction);
            if (!shot && r.Name == "ClutchSurvival") scale *= r.Fraction;
        }
        hit.Packet = packet with { Cut = packet.Cut * scale, Blunt = packet.Blunt * scale,
            Pierce = packet.Pierce * scale, Stun = packet.Stun * scale };
    }

    public void HitResolved(World world, in CombatHit hit)
    {
        if (hit.Source == CombatHitSource.Execution || !hit.VictimWasAlive) return;
        if (Wearing(Resolve(world, hit.Attacker)) || Wearing(Resolve(world, hit.Victim))) _hits.Add(hit);
    }

    public void SlowWorld(World world)
    {
        foreach (var hit in _hits) ResolveHit(world, hit);
        _hits.Clear();
    }

    void ResolveHit(World world, CombatHit hit)
    {
        var attacker = Resolve(world, hit.Attacker);
        var victim = Resolve(world, hit.Victim);
        if (attacker?.Medical is not { } a || victim?.Medical is not { } v || a == v) return;
        ulong seed = Seed(world, hit.Tick, hit.Attacker.Slot, hit.Victim.Slot, hit.Sequence, hit.Blow);
        bool shot = hit.Source == CombatHitSource.Projectile;
        float damage = Math.Max(0, hit.Damage.Cut + hit.Damage.Blunt + hit.Damage.Pierce);
        foreach (var r in Active(victim, ~seed))
        {
            switch (shot, r.Name)
            {
                case (true, "Bulletproof"): Recover(v, r.Fraction); break;
                case (false, "BladeMail"): Hurt(a, r, damage * r.Fraction); break;
                case (false, "ClutchSurvival"):
                    if (!v.Dead && v.RestoreLimbs()) CharacterRefresh.Refresh(data, victim, CharacterRefreshKind.Equipment);
                    break;
                case (false, "UntouchableSoul"): Convert(world, victim, hit.Attacker, true); break;
            }
        }
        if (shot && !hit.Intended) return;
        foreach (var r in Active(attacker, seed))
        {
            switch (shot, r.Name)
            {
                case (false, "Vampir"): Recover(a, 0, r.Roll, damage * r.Fraction / 5); break;
                case (true, "LifeStealingShot"): Recover(a, 0, r.Roll, 50 * r.Fraction); break;
                case (false, "DivineStrike"):
                case (true, "DivineShot"):
                    foreach (var p in v.Parts.Where(Intact)) p.Stun += p.MaxHp * r.Fraction;
                    break;
                case (true, "SniperShot"): Hurt(v, r); break;
                case (false, "AreaDamage"):
                    foreach (var p in v.Parts.Where(Intact)) p.Flesh -= damage * r.Fraction;
                    break;
                case (false, "Disarmament"): Strip(world, hit, victim, true, r); break;
                case (false, "ArmorStrip"): Strip(world, hit, victim, false, r); break;
                case (false, "LimbRipper"):
                case (true, "Bonebreaker"): Sever(victim, r, false); break;
                case (false, "Amputator"):
                case (true, "SurgeonDream") when hit.Intended: Sever(victim, r, true); break;
                case (true, "BloodTollShot"): Sever(victim, r, false); break;
                case (true, "DemonsShotToll"): Sever(attacker, r, true); break;
                case (true, "CharmShot"): v.KnockOut(Math.Max(1, r.Power)); break;
                case (true, "ConversionShot"): Convert(world, attacker, hit.Victim, false); break;
                case (true, "ShotWanderingSoul") when attacker.Race == victim.Race:
                case (true, "KhorneWanderingSoulShot"): Convert(world, attacker, hit.Victim, true); break;
                case (true, "AnnihilatingShot"):
                    foreach (var p in v.Parts.Where(Intact)) p.Flesh -= 500 * Math.Max(0, 1 - r.Fraction);
                    break;
                case (true, "PainfulShot"):
                    foreach (var p in a.Parts.Where(Intact)) p.Flesh -= 10 * r.Fraction;
                    break;
            }
        }
    }

    void Convert(World world, CharacterCold owner, CharacterId target, bool transfer)
    {
        if (!owner.IsPlayer || owner.Medical is not { Dead: false } body ||
            Resolve(world, target) is not { IsPlayer: false, Medical.Dead: false }) return;
        bool joined = population?.JoinPlayerSquad(world, target, owner.SquadId) == true;
        if (joined && transfer) body.Kill();
    }

    static bool Intact(HealthPart p) => p.Limb is LimbState.Original or LimbState.Replaced;

    static void Recover(MedicalState body, float fraction, ulong? roll = null, float? flat = null)
    {
        if (body.Dead) return;
        var parts = body.Parts.Where(p => Intact(p) && (p.Flesh < p.MaxHp || p.Stun > 0)).ToArray();
        if (parts.Length == 0) return;
        if (roll is ulong n) parts = [parts[n % (ulong)parts.Length]];
        foreach (var p in parts)
        {
            float amount = Math.Max(0, flat ?? p.MaxHp * fraction);
            p.Flesh += Math.Clamp(p.MaxHp - p.Flesh, 0, amount);
            p.Stun = Math.Max(0, p.Stun - amount);
            p.Bandage = Math.Min(p.Bandage, Math.Max(0, p.MaxHp - p.Flesh));
        }
    }

    static void Hurt(MedicalState body, Rune r, float? amount = null)
    {
        var parts = body.Parts.Where(Intact).ToArray();
        if (parts.Length == 0 || body.Dead) return;
        var p = parts[r.Roll % (ulong)parts.Length];
        p.Flesh -= amount ?? p.MaxHp * r.Fraction;
    }

    void Sever(CharacterCold cold, Rune r, bool all)
    {
        if (cold.Medical is not { Dead: false } m || cold.Race is not { } race) return;
        var ctx = new MedicalContext(data.Bodies.Constants, data.Bodies.Options, race);
        var limbs = Enumerable.Range(0, m.Parts.Count).Where(i => !m.Parts[i].IsVital && m.Parts[i].Limb == LimbState.Original
            && m.Parts[i].Template.LimbSlot is >= 0 and < 4).ToList();
        int count = all ? limbs.Count : 1 + (r.Power >= 100 ? r.Power / 50 - 1 : r.Roll % 100 < (ulong)r.Power ? 1 : 0);
        ulong random = r.Roll;
        while (count-- > 0 && limbs.Count > 0)
        {
            int pick = (int)(random % (ulong)limbs.Count);
            m.Sever(limbs[pick], ctx);
            limbs.RemoveAt(pick);
            random = Mix(random);
        }
        CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);
    }

    void Strip(World world, CombatHit hit, CharacterCold wearer, bool weapons, Rune r)
    {
        if (wearer.Inventory is not { } bag) return;
        bool changed = false;
        foreach (var item in bag.Items.Where(i => !i.LockedOn && (weapons ? i.Section is "back" or "hip" :
            i.Type == FcsRecordType.Armour && InventoryCommands.IsEquipmentSection(i.Section) && i.Section != "KR_pocket"))
            .Take(Math.Min(5, 1 + r.Power / 50)).ToArray())
        {
            if (!bag.Remove(item)) continue;
            item.Section = "main";
            item.X = item.Y = 0;
            world.GroundItems.Drop(item, hit.VictimPosition, hit.VictimYaw);
            changed = true;
        }
        if (changed) CharacterRefresh.Refresh(data, wearer, CharacterRefreshKind.Equipment);
    }
}

readonly record struct Rune(string Name, int Chance, int Power, ulong Roll = 0)
{
    public float Fraction => Power / 100f;
    public static Rune[] Parse(string text) => Regex.Matches(text.Replace("#DC143C", "", StringComparison.OrdinalIgnoreCase), @"([A-Za-z]+)-(\d{3})-(\d{3})")
        .Select(m => new Rune(m.Groups[1].Value, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value))).ToArray();
}
