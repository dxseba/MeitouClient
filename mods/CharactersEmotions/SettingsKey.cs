using System.Reflection;
using HarmonyLib;
using Meitou.Game.Host.Input;
using Meitou.Modding;

namespace Meitou.CharactersEmotions;

/// <summary>
/// The original's menu key (its F6 is Meitou's cinema editor): a key action that opens Meitou's Settings on the Mods page with this mod selected,
/// where its settings are. Meitou gives a mod no way to open its settings, so a Harmony prefix on the Settings window's per-frame
/// <c>SettingsMenu.Draw</c> keeps the live window, and a press sets its <c>Visible</c> and calls <c>ModsPage.OpenMod</c> by reflection. A failure
/// logs once and the key then does nothing; the rest of the mod is unaffected.
/// </summary>
static class SettingsKey
{
    const string MenuType = "Meitou.Game.SettingsMenu";

    static WeakReference<object>? s_menu;
    static PropertyInfo? s_visible, s_modsPage;
    static MethodInfo? s_openMod;
    static string s_modName = "";
    static Action<string> s_log = null!;
    static bool s_failed;

    public static void Install(ModContext context)
    {
        s_modName = context.Name;
        s_log = context.LogError;
        // Ctrl+P: P is photo mode's and Shift+P the ban key's; a chord fires before photo mode.
        context.AddKeyAction("open-settings", "Toggle Menu Key", Open, Binding.Of(Key.P).With(KeyModifiers.Ctrl));

        try
        {
            Patch(context);
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    static void Patch(ModContext context)
    {
        var menu = typeof(ModContext).Assembly.GetType(MenuType) ?? throw new MissingMemberException(MenuType);
        var draw = menu.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(IsDraw);

        s_visible = AccessTools.Property(menu, "Visible") ?? throw new MissingMemberException(MenuType, "Visible");
        s_modsPage = AccessTools.Property(menu, "ModsPage") ?? throw new MissingMemberException(MenuType, "ModsPage");
        s_openMod = AccessTools.Method(s_modsPage.PropertyType, "OpenMod", [typeof(string)])
            ?? throw new MissingMethodException(s_modsPage.PropertyType.FullName, "OpenMod");

        context.Harmony.Patch(draw, prefix: new HarmonyMethod(typeof(SettingsKey), nameof(Remember)));
    }

    /// <summary>The window's <c>Draw(width, height, ...)</c>, called every frame the interface is drawn.</summary>
    static bool IsDraw(MethodInfo method) =>
        method.Name == "Draw" && method.GetParameters() is [var width, var height, ..]
            && width.ParameterType == typeof(int) && height.ParameterType == typeof(int);

#pragma warning disable IDE1006 // Harmony's injected parameter name
    static void Remember(object __instance)
    {
        if (s_menu is null) s_menu = new(__instance);
        else if (!s_menu.TryGetTarget(out var known) || !ReferenceEquals(known, __instance)) s_menu.SetTarget(__instance);
    }
#pragma warning restore IDE1006

    /// <summary>Opens Settings on the Mods page with this mod selected, as the settings' own search result does.</summary>
    static void Open(ModKeyContext _)
    {
        if (s_failed || s_visible is null || s_modsPage is null || s_openMod is null) return;

        if (s_menu is null || !s_menu.TryGetTarget(out var menu))
        {
            s_log("the settings window has not been drawn yet; open Settings from the Esc menu's Options");
            return;
        }

        try
        {
            s_visible.SetValue(menu, true);
            s_openMod.Invoke(s_modsPage.GetValue(menu), [s_modName]);
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    static void Fail(Exception e)
    {
        s_failed = true;
        s_log($"the settings key is off: Meitou's settings window is not as this version expects ({e.GetBaseException().Message})");
    }
}
