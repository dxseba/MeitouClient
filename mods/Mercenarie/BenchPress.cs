using System.Numerics;
using HarmonyLib;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.Mercenarie;

// The press animation is authored around the bench, not the approach marker.
// Adjust only the published pose. Leave pathfinding and the operator's orders alone.
static class BenchPress
{
    static readonly Action<CharacterSnapshot, Vector3> SetPosition =
        AccessTools.PropertySetter(typeof(CharacterSnapshot), nameof(CharacterSnapshot.Position)).CreateDelegate<Action<CharacterSnapshot, Vector3>>();
    static readonly Action<CharacterSnapshot, float> SetFacing =
        AccessTools.PropertySetter(typeof(CharacterSnapshot), nameof(CharacterSnapshot.DrawYaw)).CreateDelegate<Action<CharacterSnapshot, float>>();

    public static void Install(ModContext context)
    {
        if (AccessTools.DeclaredMethod(typeof(World), "FillIdentity") is not { } target) return;
        context.Harmony.Patch(target, postfix: new HarmonyMethod(typeof(BenchPress), nameof(Align)));
        // The leg solver otherwise pulls the lying athlete down to uneven ground.
        var feed = typeof(ModContext).Assembly.GetType("Meitou.Game.Host.WorldSync.CharacterFeed");
        if (feed is not null && AccessTools.DeclaredMethod(feed, "IkModeOf") is { } ik &&
            ik.ReturnType.IsEnum && Enum.GetName(ik.ReturnType, Activator.CreateInstance(ik.ReturnType)!) == "None")
            context.Harmony.Patch(ik, prefix: new HarmonyMethod(typeof(BenchPress), nameof(UseTerrainIk)));
    }

    static bool UseTerrainIk(CharacterSnapshot c)
    {
        for (int i = 0; i < c.Animations.Count; i++)
            if (c.Animations[i].Name is "tn_press_0" or "tn_press_1" or "tn_press_2") return false;
        return true;
    }

#pragma warning disable IDE1006 // Harmony injects the instance by name.
    static void Align(World __instance, CharacterSnapshot s, int i)
#pragma warning restore IDE1006
    {
        if (__instance.Characters.Cold(i) is not { Operating: true, OperateSite: { } key, CarriedBy.IsNone: true }
            || __instance.Buildings.Find(key) is not { Record: "1000-Entrainement.mod" } site) return;

        SetPosition(s, site.Position + Vector3.Transform(new Vector3(0, 1, -0.5f), site.Rotation));
        SetFacing(s, TownBuildings.YawOf(site.Rotation));
    }
}
