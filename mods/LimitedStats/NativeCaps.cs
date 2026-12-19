using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.LimitedStats;

static class NativeCaps
{
    static CapBoard? s_board;
    static string s_label = "";

    internal static void Install(ModContext context, CapBoard board, GuiConfig gui)
    {
        s_board = board;
        s_label = gui.Label;
        var type = AccessTools.TypeByName("Meitou.Game.Ui.Hud.MeitouStatsWindow");
        if (type is null) return;
        foreach (var name in new[] { "DrawAttributeCard", "DrawVanillaSkillRow", "TryResolveSelectedStat" })
            if (AccessTools.Method(type, name) is { } method)
                context.Harmony.Patch(method, transpiler: new HarmonyMethod(typeof(NativeCaps), nameof(Annotate)));
    }

    // Only the native stats labels, before the client fits them into their column.
    static IEnumerable<CodeInstruction> Annotate(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        int lead = Array.FindIndex(original.GetParameters(), p => p.ParameterType == typeof(CharacterSnapshot));
        foreach (var op in instructions)
        {
            if (lead < 0 || op.operand is not MethodInfo { Name: "StatLabel", DeclaringType.Name: "StatsWindow" })
            {
                yield return op;
                continue;
            }
            var dup = new CodeInstruction(OpCodes.Dup);
            dup.labels.AddRange(op.labels);
            op.labels.Clear();
            yield return dup;
            yield return op;
            yield return CodeInstruction.LoadArgument(lead);
            yield return new(OpCodes.Ldc_I4, original.Name == "TryResolveSelectedStat" ? 1 : 0);
            yield return CodeInstruction.Call(typeof(NativeCaps), nameof(Label));
        }
    }

    static string Label(StatsEnumerated stat, string name, CharacterSnapshot? lead, bool detail)
    {
        int n = (int)stat;
        if (lead is null || s_board?.Entry(lead.Id) is not { IsAnimal: false } entry ||
            n <= 0 || n >= entry.Caps.Length || entry.Caps[n] < 0) return name;
        float cap = MathF.Round(entry.Caps[n], MidpointRounding.ToEven);
        return detail ? $"{name}   {s_label}{cap:0} ({(entry.Rates[n] - 1) * 100:+0;-0;0}%)" : $"{name} [{cap:0}]";
    }
}
