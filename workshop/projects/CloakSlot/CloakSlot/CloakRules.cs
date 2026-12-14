using System.Text.RegularExpressions;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Items;

namespace Meitou.CloakSlot;

/// <summary>
/// What the cloak section takes and the simulation patches enforcing it. A cloak is an ARMOUR of the body slot whose name reads as an outer garment
/// (cloak, cape, poncho, mantle, coat, robe, duster, shawl, cowl): vanilla has no cloak slot or cloak type, its long coats are body armour.
/// </summary>
static partial class CloakRules
{
    public const string Section = "cloak";
    public const int Columns = 4;
    public const int Rows = 6;

    static HashSet<string> cloaks = new(StringComparer.Ordinal);

    /// <summary>The held item's record while a drop is checked (<see cref="BeforePlace"/>, <see cref="CloakWindow"/>): SlotRefusal is told only the type.</summary>
    [ThreadStatic] internal static string? Pending;

    public static int Count => cloaks.Count;

    [GeneratedRegex(@"cloak|cape\b|poncho|mantle|coat|robe|duster|shawl|cowl", RegexOptions.IgnoreCase)]
    private static partial Regex CloakName();

    public static void Load(GameDatabase db)
    {
        cloaks = db.Records.Values
            .Where(r => r.Type == FcsRecordType.Armour && r.GetInt("slot", -1) == CloakSlotMod.BodySlot && CloakName().IsMatch(r.Name))
            .Select(r => r.StringId)
            .ToHashSet(StringComparer.Ordinal);
    }

    public static bool IsCloak(string record) => cloaks.Contains(record);

    public static void AfterIsEquipmentSection(string section, ref bool __result) => __result |= section == Section;

    public static void AfterSectionSize(string section, ref (int Width, int Height) __result)
    {
        if (section == Section)
        {
            __result = (Columns, Rows);
        }
    }

    /// <summary>The section half of a drop: a cloak only, worn by a race that may wear it.</summary>
    public static void AfterSlotRefusal(string section, FcsRecordType type, int attachSlot, bool wearable, ref string? __result)
    {
        if (section != Section) return;
        if (!wearable)
        {
            __result = "Can't wear that item.";
            return;
        }
        bool body = type == FcsRecordType.Armour && attachSlot == CloakSlotMod.BodySlot;
        __result = body && (Pending is null || IsCloak(Pending)) ? null : "Invalid container type.";
    }

    public static void BeforePlace(Meitou.Simulation.Player.PlayerSeat seat) => Pending = seat.Held?.Item.Record;

    public static Exception? ClearPending(Exception? __exception)
    {
        Pending = null;
        return __exception;
    }

    /// <summary>A right click puts a cloak in the cloak section when its body slot is taken (or the race may not wear it there).</summary>
    public static void AfterTryEquip(Inventory root, ItemInstance item, CharacterCold? wearer, ref bool __result)
    {
        if (__result || !IsCloak(item.Record) || item.Quantity != 1 || !item.WearableBy(wearer?.Race?.StringId)) return;
        if (root.Items.Any(i => i.Section == Section)) return;
        Wear(item);
        root.Items.Add(item);
        __result = true;
    }

    /// <summary>A move into the cloak section, by the rules of a clothing slot; other sections run the original.</summary>
    public static bool BeforeTransfer(Inventory from, InventoryItemToken token, Inventory into, string section, CharacterCold? wearer, ref bool __result)
    {
        if (section != Section) return true;
        __result = MoveIn(from, token, into, wearer);
        return false;
    }

    static bool MoveIn(Inventory from, InventoryItemToken token, Inventory into, CharacterCold? wearer)
    {
        if (from.All().ElementAtOrDefault(token.Index) is not { } item || !Matches(item, token)) return false;
        if (!InventoryCommands.IsMovableSection(item.Section) || item.LockedOn && (item.Section != Section || into != from)) return false;
        if (!IsCloak(item.Record) || item.Quantity != 1 || !item.WearableBy(wearer?.Race?.StringId)) return false;
        if (into.Items.Any(i => i != item && i.Section == Section)) return false;

        var owner = from.Items.Contains(item) ? from : from.Backpack?.Contents;
        if (owner is null) return false;
        if (owner != into)
        {
            owner.Items.Remove(item);
            into.Items.Add(item);
        }
        if (into != from) item.Death = false;
        Wear(item);
        return true;
    }

    static bool Matches(ItemInstance item, InventoryItemToken token) =>
        item.Record == token.Record && item.Section == token.Section && item.X == token.X && item.Y == token.Y && item.Quantity == token.Quantity
        && item.Quality == token.Quality;

    static void Wear(ItemInstance item)
    {
        item.Section = Section;
        item.X = 0;
        item.Y = 0;
    }
}
