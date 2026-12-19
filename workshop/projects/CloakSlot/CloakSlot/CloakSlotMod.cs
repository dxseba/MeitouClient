using System.Reflection;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using Meitou.Simulation.Saving;

namespace Meitou.CloakSlot;

/// <summary>
/// Adds a <c>cloak</c> equipment section to characters: one cloak (body ARMOUR named as an outer garment, <see cref="CloakRules"/>) is worn there over
/// the body armour, with its stats and its mesh. The simulation half patches <see cref="InventoryCommands"/>; the window half is <see cref="CloakWindow"/>.
/// </summary>
public sealed class CloakSlotMod : IMod
{
    public void Initialize(ModContext context)
    {
        CloakRules.Load(context.Data);
        AddToWornLook();
        PatchSimulation(context.Harmony);
        bool window = CloakWindow.Patch(context.Harmony);
        context.Log($"Cloak Slot initialized: {CloakRules.Count} cloak records{(window ? "" : ", no interface")}");
    }

    /// <summary>The look (<see cref="SavedKit.LoadoutOf"/>) draws the ARMOUR of the sections in its worn set; the cloak section joins it.</summary>
    static void AddToWornLook()
    {
        var field = AccessTools.Field(typeof(SavedKit), "Worn") ?? throw new MissingFieldException(nameof(SavedKit), "Worn");
        var worn = (HashSet<string>)field.GetValue(null)!;
        worn.Add(CloakRules.Section);
    }

    static void PatchSimulation(Harmony harmony)
    {
        var commands = typeof(InventoryCommands);
        Postfix(harmony, AccessTools.Method(commands, nameof(InventoryCommands.IsEquipmentSection)), nameof(CloakRules.AfterIsEquipmentSection));
        Postfix(harmony, AccessTools.Method(commands, nameof(InventoryCommands.SectionSize)), nameof(CloakRules.AfterSectionSize));
        Postfix(harmony, AccessTools.Method(commands, nameof(InventoryCommands.TryEquip)), nameof(CloakRules.AfterTryEquip));
        Postfix(harmony, SlotRefusalByCount(), nameof(CloakRules.AfterSlotRefusal));

        var transfer = AccessTools.Method(commands, nameof(InventoryCommands.Transfer));
        harmony.Patch(transfer, prefix: new HarmonyMethod(typeof(CloakRules), nameof(CloakRules.BeforeTransfer)));

        // A drag's drop (HeldItems.Place) asks SlotRefusal, which is not told the item: the held record is passed beside it.
        var heldItems = typeof(PlayerSystem).Assembly.GetType("Meitou.Simulation.Player.HeldItems", true)!;
        var place = AccessTools.Method(heldItems, "Place", [typeof(World), typeof(PlayerSeat), typeof(PlaceHeld)]);
        harmony.Patch(place, prefix: new HarmonyMethod(typeof(CloakRules), nameof(CloakRules.BeforePlace)),
            finalizer: new HarmonyMethod(typeof(CloakRules), nameof(CloakRules.ClearPending)));
    }

    static MethodInfo SlotRefusalByCount() => AccessTools.Method(typeof(InventoryCommands), nameof(InventoryCommands.SlotRefusal),
        [typeof(string), typeof(FcsRecordType), typeof(int), typeof(int), typeof(bool)]);

    static void Postfix(Harmony harmony, MethodInfo? target, string patch)
    {
        if (target is null) throw new MissingMethodException(nameof(InventoryCommands), patch);
        harmony.Patch(target, postfix: new HarmonyMethod(typeof(CloakRules), patch));
    }

    /// <summary>Body armour by its <c>slot</c>, as <see cref="AttachSlot"/>.</summary>
    internal const int BodySlot = (int)AttachSlot.Body;
}
