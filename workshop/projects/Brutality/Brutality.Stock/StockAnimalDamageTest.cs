using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation.Combat;

namespace Meitou.Brutality;

/// <summary>
/// Test aid: MEITOU_BRUTALITY_ANIMAL_DAMAGE=n multiplies every animal's damage output by n, so animal gore can be seen quickly in a battle.
/// Unset (players), nothing is patched.
/// </summary>
static class StockAnimalDamageTest
{
    static float factor = 1;

    internal static void Install(ModContext context)
    {
        // MEITOU_BRUTALITY_TEST_CHEST=1: every blow lands on the chest.
        if (Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_TEST_CHEST") == "1")
        {
            context.Harmony.Patch(AccessTools.Method(typeof(Meitou.Simulation.Bodies.MedicalState), "ChoosePart"),
                postfix: new HarmonyMethod(typeof(StockAnimalDamageTest), nameof(Chest)));
            Console.WriteLine("Brutality test: every blow on the chest");
        }

        if (!float.TryParse(Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_ANIMAL_DAMAGE"),
                System.Globalization.CultureInfo.InvariantCulture, out factor) || factor <= 0 || factor == 1) return;
        var getter = AccessTools.PropertyGetter(typeof(Fighter), nameof(Fighter.DamageOutput));
        context.Harmony.Patch(getter, postfix: new HarmonyMethod(typeof(StockAnimalDamageTest), nameof(Scale)));
        Console.WriteLine($"Brutality test: animal damage x{factor}");
    }

    static void Chest(Meitou.Simulation.Bodies.MedicalState __instance, ref int __result)
    {
        var parts = __instance.Parts;
        for (int i = 0; i < parts.Count; i++)
            if (parts[i].Template.Name == "Chest") { __result = i; return; }
    }

    static void Scale(Fighter __instance, ref float __result)
    {
        if (__instance.IsAnimal) __result = (__result > 0 ? __result : 1) * factor;
    }
}
