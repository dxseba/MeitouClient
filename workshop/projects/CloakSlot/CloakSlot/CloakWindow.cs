using System.Globalization;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Simulation.Items;

namespace Meitou.CloakSlot;

/// <summary>
/// The cloak slot in the character's inventory and loot windows (<c>Kenshi_InventoryCharacterWindow</c>): a clothing-slot widget under OPEN BAG, as wide as
/// the button and as tall as fits above the weapon slot, a drop target, and the worn cloak's icon scaled to fit it.
/// </summary>
static class CloakWindow
{
    /// <summary>The cloak slots laid in the screen being built (the inventory and a loot window may both show); the interface's thread only.</summary>
    static readonly List<UiRect> slots = [];

    /// <summary>False when no interface is loaded (a headless run): the simulation half works alone.</summary>
    public static bool Patch(Harmony harmony)
    {
        if (AccessTools.TypeByName("Meitou.Game.PlayerInterface") is not { } ui) return false;
        Hook(harmony, ui.Assembly.GetType("Meitou.Game.Ui.ScreenRouter", true)!, "AddFaithfulContent", prefix: nameof(BeginScreen));
        Hook(harmony, ui.Assembly.GetType("Meitou.Game.Ui.InventoryLayout", true)!, "ArrangeEquipmentGrid", postfix: nameof(AddSlot));
        Hook(harmony, ui.Assembly.GetType("Meitou.Game.Ui.InventoryWindows", true)!, "SectionsOf", postfix: nameof(AddSection));
        Hook(harmony, ui.Assembly.GetType("Meitou.Game.Ui.ItemCells", true)!, "AddItemCell", prefix: nameof(FitItem));
        Hook(harmony, ui.Assembly.GetType("Meitou.Game.Ui.InventoryWindows", true)!, "Spot", prefix: nameof(BeforeSpot), finalizer: nameof(CloakRules.ClearPending));
        return true;
    }

    static void Hook(Harmony harmony, Type type, string method, string? prefix = null, string? postfix = null, string? finalizer = null)
    {
        var target = AccessTools.Method(type, method) ?? throw new MissingMethodException(type.FullName, method);
        harmony.Patch(target, Of(prefix), Of(postfix), finalizer: Of(finalizer));
    }

    static HarmonyMethod? Of(string? name)
    {
        if (name is null) return null;
        var owner = name == nameof(CloakRules.ClearPending) ? typeof(CloakRules) : typeof(CloakWindow);
        return new HarmonyMethod(owner, name);
    }

    static void BeginScreen() => slots.Clear();

    static void BeforeSpot(HeldItemView h) => CloakRules.Pending = h.Record;

    static void AddSection(ref (string Widget, string Section)[] __result)
    {
        if (!__result.Any(s => s.Section == "armour") || __result.Any(s => s.Section == CloakRules.Section)) return;
        __result = [.. __result, (CloakRules.Section, CloakRules.Section)];
    }

    static void AddSlot(List<UiControl> controls)
    {
        controls.RemoveAll(c => c.Name is CloakRules.Section or Label);
        var head = controls.Find(c => c.Name == "head");
        var headLabel = controls.Find(c => c.Name == "lbHead");
        var data = controls.Find(c => c.Name == "datapanel");
        var title = controls.Find(c => c.Name == "InventoryMainTitle");
        if (head is null || headLabel is null || data is null || title is null) return;

        float cell = CellOf(head);
        float top = data.Bounds.Y + data.Bounds.Height + cell / 4;
        var labelBounds = new UiRect(title.Bounds.X, top, title.Bounds.Width, title.Bounds.Height);
        if (Place(labelBounds, title, cell) is not { } bounds) return;

        slots.Add(bounds);
        int at = controls.IndexOf(head) + 1;
        controls.Insert(at, head with { Name = CloakRules.Section, Bounds = bounds });
        controls.Insert(at, headLabel with { Name = Label, Caption = "CLOAK", Bounds = labelBounds });
    }

    const string Label = "lbCloak";

    /// <summary>
    /// In the right column between the data panel and the INVENTORY title (the vanilla layout leaves it empty), under its label, centred, whole cells
    /// only; null when not even one row fits.
    /// </summary>
    static UiRect? Place(UiRect label, UiControl title, float cell)
    {
        float top = label.Y + label.Height;
        int columns = Math.Clamp((int)(title.Bounds.Width / cell), 1, CloakRules.Columns);
        int rows = Math.Min(CloakRules.Rows, (int)((title.Bounds.Y - cell / 4 - top) / cell));
        if (rows < 1) return null;
        float x = title.Bounds.X + (title.Bounds.Width - columns * cell) / 2;
        return new UiRect(x, top, columns * cell, rows * cell);
    }

    /// <summary>The cell size ArrangeEquipmentGrid gave the slots (its <c>TileSize</c>, "w h").</summary>
    static float CellOf(UiControl slot)
    {
        string size = slot.Properties.GetValueOrDefault("TileSize", "25 25");
        return float.Parse(size.Split(' ')[0], CultureInfo.InvariantCulture);
    }

    /// <summary>A worn cloak's cell starts at the slot's corner; one larger than the slot is scaled down and centred in it.</summary>
    static void FitItem(ref UiRect area, UiRect? clip)
    {
        foreach (var slot in slots)
        {
            if (clip != slot || area.X != slot.X || area.Y != slot.Y) continue;
            if (area.Width <= slot.Width && area.Height <= slot.Height) return;
            float scale = MathF.Min(slot.Width / area.Width, slot.Height / area.Height);
            float w = area.Width * scale, h = area.Height * scale;
            area = new UiRect(slot.X + (slot.Width - w) / 2, slot.Y + (slot.Height - h) / 2, w, h);
            return;
        }
    }
}
