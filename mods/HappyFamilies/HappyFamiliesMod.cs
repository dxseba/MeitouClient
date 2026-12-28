using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.HappyFamilies;

/// <summary>
/// Port of Happy Families (Natural Childbirth) (workshop 3800064617, a KenshiLua script plus data): a couple in one bed building may have a child
/// that looks like both, inherits half their average stats and grows up over ten game days; Shift+F opens a family window (F, the original's
/// key, is the game's focus key). The original's
/// <c>HF_Random&lt;race&gt;</c> templates come from its own data mod, a required item.
/// </summary>
public sealed class HappyFamiliesMod : IMod
{
    public void Initialize(ModContext context)
    {
        context.AddSettings(Genetics.Timing);
        context.AddSystem("families", _ => new FamilySystem(context), SystemAnchor.End);

        var window = new FamilyWindow(context);
        context.AddUi(window);
        context.AddFrame(window.Follow);
        context.AddKeyAction("family-tree", "Family tree", key => window.Toggle(key.Selected), Binding.Of(Key.F).With(KeyModifiers.Shift));
        context.Log("HappyFamilies initialized");
        WarnMissingTemplates(context);
    }

    /// <summary>Logs the original's <c>HF_Random&lt;race&gt;</c> templates not in the loaded data: without one, that race has no children.</summary>
    static void WarnMissingTemplates(ModContext context)
    {
        var names = context.Data.OfType(Data.Fcs.FcsRecordType.Character).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
        var missing = Genetics.Races.Values.Select(n => Genetics.TemplatePrefix + n).Where(n => !names.Contains(n)).ToList();
        if (missing.Count == 0) return;

        context.Log($"missing {string.Join(", ", missing)}: activate the original Happy Families mod (HappyFamilies.mod, workshop 3800064617) "
            + "in the load order; without them no child is possible");
    }
}
