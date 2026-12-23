using Meitou.Game.Host;
using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Meitou.Brutality;

internal static class StockTargetUi
{
    static FieldInfo? player, menu, mouse;
    static PropertyInfo? session;
    static MethodInfo? buildMenu;

    static object? Open(object window, string title, Vector2 at, List<(string, Action)> entries)
    {
        if (buildMenu is null) return null;
        var parameters = buildMenu.GetParameters();
        var args = new object?[parameters.Length];
        args[0] = title; args[1] = at; args[2] = entries;
        for (int i = 3; i < args.Length; i++) args[i] = parameters[i].DefaultValue;
        return buildMenu.Invoke(window, args);
    }

    internal static void Install(ModContext context)
    {
        if (AccessTools.TypeByName("Meitou.Game.PlayerInterface") is not { } ui
            || AccessTools.TypeByName("Meitou.Game.Ui.ContextMenuWindow") is not { } window) return;
        player = AccessTools.Field(window, "<player>P");
        session = AccessTools.Property(ui, "Session");
        menu = AccessTools.Field(window, "OpenMenu");
        mouse = AccessTools.Field(ui, "Mouse");
        // The host's menu builder by its first three parameters: 0.22.2-nightly.20261123 added an optional fourth (the offered verbs), and an exact
        // match left the body-part menu unavailable there. Later optional parameters take their defaults (Open).
        buildMenu = AccessTools.GetDeclaredMethods(window).Where(m => m.Name == "Menu" && m.GetParameters() is { Length: >= 3 } p
                && p[0].ParameterType == typeof(string) && p[1].ParameterType == typeof(Vector2) && p[2].ParameterType == typeof(List<(string, Action)>)
                && p.Skip(3).All(q => q.HasDefaultValue))
            .OrderBy(m => m.GetParameters().Length).FirstOrDefault();
        var verbs = AccessTools.Method(window, "Verbs", [typeof(CharacterSnapshot)]);
        if (player is null || session is null || menu is null || mouse is null || buildMenu is null || verbs is null)
        { context.Log("Brutality body-part menu unavailable on this host"); return; }
        context.Harmony.Patch(verbs, postfix: new HarmonyMethod(typeof(StockTargetUi), nameof(TargetVerbs)));
    }

    static bool CanTarget(CharacterSnapshot target) => !target.IsPlayer && target.HostileToPlayer
        && target.CarriedBy.IsNone && !target.Imprisoned && target.Prison is null && StockTargetSystem.Helpless(target);

    static CharacterId[] Attackers(ClientSession active, CharacterSnapshot target) => active.CurrentSnapshot.Characters
        .Where(actor => actor.Selected && actor.IsPlayer && !actor.Animal && actor.Id != target.Id && actor.CarriedBy.IsNone
            && !actor.Imprisoned && actor.Turret is null && actor.Body is { Dead: false, Unconscious: false, Coma: false })
        .Select(actor => actor.Id).ToArray();

    static void TargetVerbs(object __instance, CharacterSnapshot target, List<(string Caption, Action Give)> __result)
    {
        if (!CanTarget(target) || player?.GetValue(__instance) is not { } ui
            || session?.GetValue(ui) is not ClientSession active || Attackers(active, target).Length == 0) return;
        if (!active.HasWorld && active.CurrentSnapshot.Extra<StockTargetSystem.TargetMenus>() is null) return;
        __result.RemoveAll(verb => verb.Caption is "Attack Target" or "Attack All" or "Attack Unprovoked");
        __result.Add(("Attack body part...", () => Open(__instance, target.Id)));
    }

    static void Open(object window, CharacterId id)
    {
        if (player?.GetValue(window) is not { } ui || session?.GetValue(ui) is not ClientSession active
            || active.CurrentSnapshot.Characters.FirstOrDefault(actor => actor.Id == id) is not { } target || !CanTarget(target)) return;
        var attackers = Attackers(active, target);
        if (attackers.Length == 0) return;
        var entries = new List<(string Caption, Action Give)>();
        void Add(string caption, int part, string? template = null) => entries.Add((caption, () =>
        {
            if (ReferenceEquals(session?.GetValue(ui), active))
                active.Enqueue(new StockTargetOrder(attackers, id, part, template) { Tick = active.CommandTick });
        }));
        Add("Any body part", -1);
        if (target.HealthParts.Count != 0)
        {
            for (int index = 0; index < target.HealthParts.Count; index++)
            {
                var part = target.HealthParts[index];
                if (part.Limb != LimbState.Stump) Add(part.Name.Length != 0 ? part.Name : part.Type.ToString(), index, part.Id);
            }
        }
        else
        {
            IReadOnlyList<StockTargetSystem.MenuPart> parts = active is WorldSession local
                ? local.World.Systems.OfType<StockTargetSystem>().FirstOrDefault()?.MenuParts(id) ?? []
                : active.CurrentSnapshot.Extra<StockTargetSystem.TargetMenus>()?.Rows.FirstOrDefault(r => r.Id == id)?.Parts ?? [];
            for (int index = 0; index < parts.Count; index++)
                if (parts[index].Present) Add(parts[index].Name, index, parts[index].Template);
        }
        var at = mouse?.GetValue(ui) is Vector2 cursor ? cursor : Vector2.Zero;
        menu?.SetValue(window, Open(window, target.Name + " — Attack", at, entries));
    }
}
