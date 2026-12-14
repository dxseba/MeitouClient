using Meitou.Content;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using Meitou.Modding;
using Meitou.Simulation.Items;

namespace Meitou.KenshiRings;

public sealed class KenshiRingsMod : IMod
{
    public void Initialize(ModContext context)
    {
        bool shared = ModSlots.Of("eyes_eyes") != null;
        string layout = shared ? "RingsShared.layout" : "KenshiRing_InventoryCharacterWindow.layout";
        string file = GameFiles.Resolve(Path.Combine(context.Folder, "gui/layout", layout));
        context.AddLayoutReplacement("Kenshi_InventoryCharacterWindow.layout", file);

        // Widgets in the original layout determine the positions. Reuse shared EIS sections.
        void Slot(string name, int slot, int w, int h, int max = 1, bool secondary = true)
        {
            if (ModSlots.Of(name) != null) return;
            ModSlots.Add(new ModSlot(name, slot, w, h, 0, 0)
            {
                Secondary = secondary, MaxItems = max, RollFromClothing = name != "KR_pocket"
            });
        }
        // The shared registry accepts multiple secondary sections for a single attachment type (13).
        Slot("eyes_eyes", 4, 3, 1, secondary: false);
        Slot("eyes_hats", 3, 3, 1);
        Slot("eyes_belts", 14, 3, 1);
        Slot("gloves", 10, 2, 2, 4, false);
        Slot("neck", 11, 2, 2, secondary: false);
        Slot("KR_ears", 2, 3, 1);
        Slot("KR_chain", 11, 3, 1);
        Slot("KR_forearm", 10, 4, 2);
        Slot("KR_shoulders", 1, 4, 3);
        Slot("KR_hip", 6, 2, 2);
        Slot("KR_lowerleg", 9, 2, 3);
        Slot("KR_fingers", 13, 4, 2, 2);
        Slot("KR_toes", 13, 4, 2, 2);
        Slot("KR_pocket", 2059, 2, 4, 8);
        Pocket.Install(context.Harmony);
        RingEffects.Install(context.Harmony);
        var catalog = context.Data.OfType(FcsRecordType.Armour)
            .Where(r => r.GetInt("slot") == 13 && (r.StringId.EndsWith("-KenshiRing.mod", StringComparison.OrdinalIgnoreCase)
                || r.StringId.EndsWith("-KenshiRingMod.mod", StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(r => r.StringId, r => Rune.Parse(r.GetString("description")));
        context.AddSystem("rings", build => new RingEffects(build.Data, build.Find<PopulationSystem>(), catalog), SystemAnchor.End);
        context.Log($"Kenshi Rings equipment initialized. {catalog.Count} ring records, {catalog.Values.Sum(a => a.Length)} effects.");
    }
}
