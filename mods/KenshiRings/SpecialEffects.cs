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
        h.Patch(AccessTools.Method(typeof(CaptiveSystem), "Eat"),
            prefix: new HarmonyMethod(typeof(RingEffects), nameof(BeforeBite)),
            postfix: new HarmonyMethod(typeof(RingEffects), nameof(AfterBite)));
    }

    readonly record struct Bonus(CharacterStats? Stats, float Amount);

    static void BeforeTreatment(World world, in Effect effect, out Bonus __state)
    {
        __state = default;
        var t = world.Characters;
        if (t.Cold(effect.Source) is not { TreatKneels: true, Medical.Incapacitated: false } medic
            || !t.TryResolveNext(medic.TreatTarget, out int target) || target != effect.Target
            || t.Cold(target) is not { Medical.Dead: false } patient) return;
        var system = world.Systems.OfType<RingEffects>().FirstOrDefault();
        if (system == null) return;
        ulong seed = Seed(world, world.Tick, effect.Source, target);
        var a = medic.Medical;
        var b = patient.Medical;
        float bonus = 0;
        foreach (var r in system.Active(medic, seed))
        {
            switch (r.Name)
            {
                case "SoulDeadMedic": bonus += r.Power; break;
                case "DivineHealing" when r.Roll % 100 < (ulong)r.Power: Recover(b, 3); break;
                case "BloodTransfusion" when a != b: Transfer(a, b, r); break;
                case "Bloodsucker" when a != b: Transfer(b, a, r); break;
                case "Nanites":
                    foreach (var p in b.Parts.Where(p => p.Replacement != null))
                        p.Wear = Math.Max(0, p.Wear - r.Fraction);
                    break;
            }
        }
        foreach (var r in system.Active(patient, ~seed))
        {
            if (r.Name == "CompliantPatient" && r.Roll % 100 < (ulong)r.Power) Recover(b, 3);
            if (r.Name == "ViolentPatient" && a != b) Transfer(a, b, r);
        }
        if (bonus > 0 && medic.Stats is { } stats)
        {
            float before = stats[StatsEnumerated.Medic];
            stats[StatsEnumerated.Medic] += bonus;
            __state = new(stats, stats[StatsEnumerated.Medic] - before);
        }
    }

    static void AfterTreatment(Bonus __state)
    {
        if (__state.Stats is { } stats) stats[StatsEnumerated.Medic] -= __state.Amount;
    }

    static void Transfer(MedicalState giver, MedicalState receiver, Rune rune)
    {
        if (receiver.Parts.All(p => !Intact(p) || p.Flesh >= p.MaxHp)) return;
        var donor = giver.Parts.Where(p => Intact(p) && p.Flesh > 1).MaxBy(p => p.Flesh);
        if (donor == null) return;
        float amount = Math.Min(1, donor.Flesh - 1);
        donor.Flesh -= amount;
        var wounded = receiver.Parts.Where(Intact).MaxBy(p => p.MaxHp - p.Flesh)!;
        wounded.Flesh = Math.Min(wounded.MaxHp, wounded.Flesh + amount * (1 + rune.Fraction));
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
