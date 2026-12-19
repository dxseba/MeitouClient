using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Meitou.KillCounter;

static class NativeStats
{
    internal static void Install(Meitou.Modding.ModContext context)
    {
        var type = AccessTools.TypeByName("Meitou.Game.Ui.Hud.MeitouStatsWindow");
        if (type is not null && AccessTools.Method(type, "DrawHeader") is { } header)
            context.Harmony.Patch(header, transpiler: new HarmonyMethod(typeof(NativeStats), nameof(Header)));
    }

    // Append before FitText so the close button and drag region remain unchanged.
    static IEnumerable<CodeInstruction> Header(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.operand is MethodInfo { Name: "ShownName" })
            {
                yield return new(OpCodes.Ldarg_3);
                yield return CodeInstruction.Call(typeof(NativeStats), nameof(WithCounts));
            }
        }
    }

    static string WithCounts(string name, Meitou.Simulation.CharacterSnapshot? lead)
    {
        if (lead is null) return name;
        var tally = lead.LastingId.IsNone || KillCounterSystem.Current is not { } counter
            ? default : counter.Published.GetValueOrDefault(lead.LastingId.Value);
        return $"{name}     Kills {tally.Kills}     KOs {tally.Knockouts}     Limbs removed {tally.Limbs}";
    }
}
