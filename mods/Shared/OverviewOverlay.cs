using HarmonyLib;
using Meitou.Modding;

namespace Meitou.ModUi;

/// <summary>The native Overview draws above UiSlots.Overlay. Close it before showing a mod overlay from its toolbar.</summary>
internal static class OverviewOverlay
{
    internal static void Register(ModContext context, MeitouOverviewTab tab, string id, string caption, Action open, string tip)
    {
        // ModInterface exposes OpenScreen and IsOpen but no CloseScreen on 0.37.
        var ui = AccessTools.Property(typeof(ModFrame), "Ui");
        var screens = ui is null ? null : AccessTools.Field(ui.PropertyType, "FaithfulScreens");
        var close = screens is null ? null : AccessTools.Method(screens.FieldType, "Close", [typeof(string)]);
        if (ui is null || screens is null || close is null)
        {
            context.Log($"Cannot close Overview. Skipping {caption} toolbar button.");
            return;
        }

        bool pending = false;
        context.MeitouUi.AddOverviewTabButton(tab, id, caption, null, _ => pending = true, tip);
        context.AddFrame(frame =>
        {
            if (!pending) return;
            pending = false;
            if (screens.GetValue(ui.GetValue(frame)) is not { } host) return;
            close.Invoke(host, ["overview"]);
            open();
        });
    }
}
