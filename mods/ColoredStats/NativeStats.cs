using System.Numerics;
using System.Reflection;
using HarmonyLib;

namespace Meitou.ColoredStats;

static class NativeStats
{
    internal static void Install(Meitou.Modding.ModContext context)
    {
        var type = AccessTools.TypeByName("Meitou.Game.Ui.Hud.MeitouStatsWindow");
        if (type is null) return;
        foreach (var name in new[] { "DrawAttributeCard", "DrawSkillRowCore", "DrawDetailLeftPane" })
            if (AccessTools.Method(type, name) is { } target)
                context.Harmony.Patch(target, transpiler: new HarmonyMethod(typeof(NativeStats), nameof(Colours)));
    }

    // Only the numeric PaperLight calls within the three native stat renderers.
    // Preserve label, percentage, delta, selection and theme colours.
    static IEnumerable<CodeInstruction> Colours(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var locals = original.GetMethodBody()?.LocalVariables;
        var code = instructions.ToList();
        CodeInstruction? text = null;
        for (int i = 0; i < code.Count; i++)
        {
            var op = code[i];
            yield return op;
            if (op.operand is MethodInfo { Name: "get_Renderer" })
                text = i + 1 < code.Count && code[i + 1].IsLdloc() ? code[i + 1] : null;
            if (text is null || op.operand is not MethodInfo { Name: "get_PaperLight" }) continue;
            if (locals is null || locals[text.LocalIndex()].LocalType != typeof(string)) continue;
            if (!code.Skip(i + 1).Take(6).Any(c => c.operand is MethodInfo { Name: "DrawText" })) continue;
            yield return new CodeInstruction(text.opcode, text.operand);
            yield return CodeInstruction.Call(typeof(NativeStats), nameof(Ink));
        }
    }

    static Vector4 Ink(Vector4 original, string? text)
    {
        if (!int.TryParse(text, out int value)) return original;
        int rgb = Convert.ToInt32(StatColours.ColourOf(value)[1..], 16);
        return new((rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, original.W);
    }
}
