using Meitou.Simulation.Population;
#pragma warning disable IDE1006 // Harmony injects __state and __result by name.
using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Items;
using Meitou.Simulation.Kidnap;

namespace Meitou.KenshiRings;

static class Pocket
{
    internal static void Install(Harmony h)
    {
        void Patch(string name, string handler, Type[]? types = null) =>
            h.Patch(AccessTools.Method(typeof(InventoryCommands), name, types), postfix: new HarmonyMethod(typeof(Pocket), handler));
        h.Patch(AccessTools.Method(typeof(Meitou.Simulation.Saving.SavedKit), "Fits"),
            prefix: new HarmonyMethod(typeof(Pocket), nameof(SavedCells)));
        h.Patch(AccessTools.Method(typeof(Meitou.Data.Characters.CharacterGenerator), "RollClothingSlot"),
            prefix: new HarmonyMethod(typeof(Pocket), nameof(AllowedClothing)),
            postfix: new HarmonyMethod(typeof(Pocket), nameof(CheckOutfit)));
        var held = typeof(InventoryCommands).Assembly.GetType("Meitou.Simulation.Player.HeldItems", true)!;
        h.Patch(AccessTools.Method(held, "Resolve"), transpiler: new HarmonyMethod(typeof(Pocket), nameof(ResolvePocket)));
        Patch(nameof(InventoryCommands.SectionClosed), nameof(RaceCheck));
        Patch(nameof(InventoryCommands.IsEquipmentSection), nameof(NotWorn));
        Patch(nameof(InventoryCommands.IsGridSection), nameof(Grid));
        Patch(nameof(InventoryCommands.SlotRefusal), nameof(Allow),
            [typeof(string), typeof(FcsRecordType), typeof(int), typeof(int), typeof(bool)]);
    }

    // Stock loading treats mod equipment as a single item. Check cells first, then
    // let the stock rule test the wearer against an unoccupied slot.
    static bool SavedCells(ref Inventory inventory, ItemInstance item, ref bool __result)
    {
        if (item.Section is not ("KR_fingers" or "KR_toes" or "KR_pocket")) return true;
        var (w, h) = InventoryCommands.SectionSize(item.Section);
        __result = item.X >= 0 && item.Y >= 0 && item.Width <= w - item.X && item.Height <= h - item.Y
            && inventory.IsFree(item.Section, item.X, item.Y, item.Width, item.Height);
        if (!__result || item.Section == "KR_pocket") return false;
        if (item.AttachSlot != 13 || inventory.Items.Count(x => x.Section == item.Section) >= 2)
        {
            __result = false;
            return false;
        }
        inventory = new Inventory(w, h);
        return true;
    }

    // The drag target resolver only knows main, backpack and worn sections.
    // Reuse its bounded slot grid without applying wearable gear stats to the pocket.
    static IEnumerable<CodeInstruction> ResolvePocket(IEnumerable<CodeInstruction> instructions) =>
        instructions.MethodReplacer(AccessTools.Method(typeof(InventoryCommands), nameof(InventoryCommands.IsEquipmentSection)),
            AccessTools.Method(typeof(Pocket), nameof(HasGrid)));

    static bool HasGrid(string section) => section == "KR_pocket" || InventoryCommands.IsEquipmentSection(section);

    static bool AllowedClothing(Meitou.Data.GameRecord race, string? section) => section switch
    {
        "eyes_hats" => !race.GetBool("no hats"),
        "KR_lowerleg" => !race.GetBool("no shoes"),
        _ => true
    };

    static void CheckOutfit(Meitou.Data.GameRecord character, Meitou.Data.Characters.Loadout loadout, string? section)
    {
        if (section is not ("KR_hip" or "KR_lowerleg" or "KR_ears" or "KR_chain" or "KR_shoulders" or "KR_forearm"
            or "KR_fingers" or "KR_toes" or "eyes_hats" or "eyes_belts") || ModSlots.Of(section) is not { } slot
            || loadout.Clothing.Count == 0 || loadout.Clothing[^1].Section != section) return;
        var item = loadout.Clothing[^1].Record;
        int available = character.GetReferences("clothing").Where(r => r.TargetStringId == item.StringId)
            .Sum(r => Math.Max(0, r.Values.Value0));
        if (item.GetInt("inventory footprint width", 1) > slot.Width || item.GetInt("inventory footprint height", 1) > slot.Height
            || loadout.Clothing.Count(i => i.Record.StringId == item.StringId) > available)
            loadout.Clothing.RemoveAt(loadout.Clothing.Count - 1);
    }

    static void RaceCheck(CharacterCold? wearer, string section, ref bool __result)
    {
        if (section == "eyes_hats") __result |= wearer?.Race?.NoHats == true;
        if (section == "KR_lowerleg") __result |= InventoryCommands.SectionClosed(wearer, "boots");
    }

    static void NotWorn(string section, ref bool __result)
    {
        if (section == "KR_pocket") __result = false;
    }

    static void Grid(string section, ref bool __result)
    {
        if (section == "KR_pocket") __result = true;
    }

    static void Allow(string section, ref string? __result)
    {
        if (section == "KR_pocket") __result = null;
    }
}

sealed partial class RingEffects
{
    internal static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(FirstAidSystem), "Treat"),
            prefix: new HarmonyMethod(typeof(RingEffects), nameof(BeforeTreatment)),
            finalizer: new HarmonyMethod(typeof(RingEffects), nameof(AfterTreatment)));
        h.Patch(AccessTools.Method(typeof(FirstAidSystem), "SkillOf"),
            postfix: new HarmonyMethod(typeof(RingEffects), nameof(ApplyTreatment)));
        h.Patch(AccessTools.Method(typeof(CaptiveSystem), "Eat"),
            prefix: new HarmonyMethod(typeof(RingEffects), nameof(BeforeBite)),
            postfix: new HarmonyMethod(typeof(RingEffects), nameof(AfterBite)));
    }

    // FirstAidSystem only asks for the effective skill once the kit and patient are valid.
    // Scope the actor pair to that call, including cleanup on an exception or an early return.
    Meitou.Simulation.Bodies.BodyFactory Bodies => data.Bodies;
    readonly record struct Care(RingEffects System, CharacterCold Medic, CharacterCold Patient, ulong Seed);
    [ThreadStatic] static Care? _care;

    static void BeforeTreatment(World world, in Effect effect, out Care? __state)
    {
        __state = _care;
        _care = null;
        var t = world.Characters;
        if (t.Cold(effect.Source) is not { TreatSplint: false, Medical.Incapacitated: false } medic
            || !t.TryResolveNext(medic.TreatTarget, out int target) || target != effect.Target
            || t.Cold(target) is not { Medical.Dead: false, Race: not null } patient
            || (!Wearing(medic) && !Wearing(patient))) return;
        if (world.Systems.OfType<RingEffects>().FirstOrDefault() is { } system)
            _care = new(system, medic, patient, Seed(world, world.Tick, effect.Source, target));
    }

    static void AfterTreatment(Care? __state) => _care = __state;

    static void ApplyTreatment(CharacterStats stats, ref float __result)
    {
        if (_care is not { } pair || pair.Medic.Stats != stats) return;
        _care = null;
        var (system, medic, patient, seed) = pair;
        var a = medic.Medical!;
        var b = patient.Medical!;
        var race = patient.Race!;
        var ctx = new MedicalContext(system.Bodies.Constants, system.Bodies.Options, race)
        {
            Strength = patient.Stats?.Strength ?? 50, HasStats = patient.Stats != null
        };
        foreach (var r in system.Active(medic, seed))
        {
            switch (r.Name)
            {
                case "SoulDeadMedic": __result += r.Power; break;
                case "DivineHealing" when FullRecovery(r): b.Heal(ctx); break;
                case "BloodTransfusion" when a != b: Transfer(a, b, 0.01f, 0.115f * r.Fraction); break;
                case "Bloodsucker" when a != b: Transfer(b, a, 0.35f, 0.0147f * r.Fraction); break;
                case "Nanites":
                    foreach (var p in b.Parts)
                        if (p.IsRobotic(race)) p.Wear = Math.Max(0, p.Wear - (0.01f + 0.013f * r.Fraction));
                    break;
            }
        }
        foreach (var r in system.Active(patient, ~seed))
        {
            if (r.Name == "CompliantPatient" && FullRecovery(r)) b.Heal(ctx);
            if (r.Name == "ViolentPatient" && a != b) Transfer(a, b, 0.08f, 0.0147f * r.Fraction);
        }
    }

    // The second roll in 1.0.6 compensates for treatment running repeatedly.
    static bool FullRecovery(Rune rune) => rune.Power > 0 && rune.Roll % 10_000_000 < (ulong)rune.Power;

    static void Transfer(MedicalState giver, MedicalState receiver, float cost, float amount)
    {
        if (amount <= 0 || !receiver.Parts.Any(p => Intact(p) && (p.Flesh < p.MaxHp || p.Stun > 0))) return;
        foreach (var p in giver.Parts)
            if (Intact(p) && p.Flesh > 1) p.Flesh = Math.Max(1, p.Flesh - cost);
        Recover(receiver, 0, flat: amount);
    }

    static void BeforeBite(World world, CaptiveJob j, int c, CharacterCold cc, ref float dt, out bool __state)
    {
        __state = false;
        var system = world.Systems.OfType<RingEffects>().FirstOrDefault();
        if (system == null || cc.Medical is not { Dead: false } || Resolve(world, j.Worker)?.Medical is not { } eater) return;
        foreach (var r in system.Active(cc, Seed(world, world.Tick, c, j.Worker.Slot)))
        {
            switch (r.Name)
            {
                case "IronSkin": dt *= Math.Max(0, 1 - r.Fraction); break;
                case "Poisonous": Hurt(eater, r, dt * r.Power); break;
                case "Paralysis": eater.KnockOut(5 * (1 + r.Fraction)); dt *= 1 + r.Fraction; break;
                case "BeastRevival": __state = true; break;
            }
        }
    }

    static void AfterBite(World world, CaptiveJob j, CharacterCold cc, bool __state)
    {
        if (__state && cc.IsPlayer && cc.Medical is { Dead: true })
            world.Systems.OfType<PopulationSystem>().FirstOrDefault()?.JoinPlayerSquad(world, j.Worker, cc.SquadId);
    }
}
