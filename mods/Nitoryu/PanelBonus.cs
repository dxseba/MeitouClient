using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Meitou.Nitoryu;

/// <summary>
/// <c>[Stats] panel_pair_bonus</c> (1 as shipped): the original's character panel counts the second blade in Attack and Defense only by this
/// switch (its hooks on <c>CharStats::getGUIDataForMainInfo</c>). The port applies the pair's part (the second weapon's bonus, the clumsiness,
/// the split guard) as stat modifiers, which the panel shows; with the switch off, a postfix on <c>Meitou.Simulation.Bodies.HudTips.Lines</c>
/// takes that part back out of the panel's Attack and Defense lines (the fight keeps it). A failure logs once and leaves the panel as it is.
/// </summary>
static class PanelBonus
{
    static NitoryuConfig? s_config;
    static ModContext? s_context;
    static int s_failed;

    public static void Patch(ModContext context, NitoryuConfig config)
    {
        (s_context, s_config) = (context, config);
        var lines = AccessTools.Method("Meitou.Simulation.Bodies.HudTips:Lines");
        if (lines is null)
        {
            context.Log("HudTips.Lines not found: the character panel always counts the pair in Attack and Defense");
            return;
        }

        context.Harmony.Patch(lines, postfix: new HarmonyMethod(typeof(PanelBonus), nameof(Lines)));
    }

#pragma warning disable IDE1006 // Harmony's injected parameter names
    static void Lines(CharacterCold cold, List<HudStatLine> __result)
    {
        try
        {
            if (s_config is not { PanelPairBonus: false } || !StatsPane.ByCold.TryGetValue(cold, out var info)) return;

            Shift(__result, "Attack:", info.AttackShift);
            Shift(__result, "Defense:", info.DefenceShift);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (Interlocked.Exchange(ref s_failed, 1) == 0) s_context?.LogError($"panel_pair_bonus failed ({e.GetType().Name}: {e.Message})");
        }
    }
#pragma warning restore IDE1006

    /// <summary>The line <paramref name="label"/> without the port's <paramref name="shift"/> (its value and base).</summary>
    static void Shift(List<HudStatLine> lines, string label, float shift)
    {
        if (shift == 0) return;

        int i = lines.FindIndex(l => l.Label == label);
        if (i < 0) return;

        var line = lines[i];
        lines[i] = line with { Value = MathF.Floor(line.Value - shift), Base = MathF.Floor(line.Base - shift) };
    }
}
