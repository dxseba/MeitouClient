using System.Reflection;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Modding;
using Meitou.Simulation.Production;

namespace Meitou.OrganizeCraftingStations;

/// <summary>Use the native text box and filter the same research nodes for both tree and list.</summary>
static class NativeResearch
{
    static MethodInfo? s_draw;
    static FieldInfo? s_layout, s_source, s_fit;
    static string s_query = "", s_filter = "";

    internal static void Install(ModContext context)
    {
        var type = AccessTools.TypeByName("Meitou.Game.Ui.Hud.OverviewTechTreeTab");
        var helpers = AccessTools.TypeByName("Meitou.Game.Ui.Hud.MeitouPanelHelpers");
        if (type is null || helpers is null) return;
        s_draw = AccessTools.Method(helpers, "DrawSearchBox");
        s_layout = AccessTools.Field(type, "_layout");
        s_source = s_layout is null ? null : AccessTools.Field(s_layout.FieldType, "SourceTree");
        s_fit = AccessTools.Field(type, "_needsFit");
        if (s_draw?.GetParameters().Length != 8 || s_layout is null || s_source is null || s_fit is null
            || AccessTools.Method(type, "DrawTopControls") is not { } controls
            || AccessTools.Method(type, "MatchesCategory") is not { } match) return;
        context.Harmony.Patch(match, postfix: new HarmonyMethod(typeof(NativeResearch), nameof(Filter)));
        context.Harmony.Patch(controls, prefix: new HarmonyMethod(typeof(NativeResearch), nameof(Search)));
    }

#pragma warning disable IDE1006 // Harmony arguments
    static void Filter(ResearchTreeNode node, ref bool __result)
    {
        if (__result && s_filter.Length > 0) __result = SearchText.Matches(node.Name, s_filter);
    }

    static void Search(object __instance, object canvas, ref UiRect r, float s)
    {
        string text = "";
        if (ListFilter.Active() && r.Width >= 540 * s)
        {
            float width = Math.Min(190 * s, r.Width / 4);
            var box = r with { Width = width };
            r = r with { X = r.X + width + 6 * s, Width = r.Width - width - 6 * s };
            text = (string?)s_draw!.Invoke(null, [canvas, 0x73535201UL, 0x73535202UL, box, s_query, "Search research", s, true]) ?? "";
        }
        if (text == s_query) return;
        s_query = text;
        s_filter = SearchText.Normalize(text);
        // EnsureLayout runs before the toolbar. Refresh the cached graph on the next frame.
        s_source!.SetValue(s_layout!.GetValue(__instance), Array.Empty<ResearchTreeNode>());
        s_fit!.SetValue(__instance, true);
    }
#pragma warning restore IDE1006
}
