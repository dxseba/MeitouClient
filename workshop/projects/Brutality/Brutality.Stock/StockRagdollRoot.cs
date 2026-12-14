using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Modding;
using Meitou.Simulation.Ragdolls;

namespace Meitou.Brutality.Physics;

/// <summary>
/// Places the skeleton root of a ragdoll whose physics file has no actor on it. The native pose writes each simulated body's
/// orientation into its bone and a position only into a parentless one. Without a <c>Bip01</c> actor (the cannibals' ragdoll
/// file, among others), the root stays where the character node is put (the first body, a thigh) with its standing offsets,
/// and the drawn body floats above its own bodies lying on the ground. Here the root is set from the simulated body nearest
/// to it in the skeleton, through their offset in the binding pose, so the unsimulated pelvis follows the lying trunk.
/// </summary>
internal static class StockRagdollRoot
{
    static FieldInfo? setup, definition;

    internal static void Install(ModContext context)
    {
        try
        {
            var system = typeof(RagdollSystem);
            var ragdoll = AccessTools.Inner(system, "Ragdoll") ?? throw new MissingMemberException(system.Name, "Ragdoll");
            setup = AccessTools.Field(ragdoll, "Setup") ?? throw new MissingFieldException(ragdoll.Name, "Setup");
            definition = AccessTools.Field(ragdoll, "Definition") ?? throw new MissingFieldException(ragdoll.Name, "Definition");
            var build = AccessTools.Method(system, "Build", [ragdoll, typeof(Matrix4x4)])
                ?? throw new MissingMethodException(system.Name, "Build");
            context.Harmony.Patch(build, postfix: new HarmonyMethod(typeof(StockRagdollRoot), nameof(Built)));
        }
        catch (Exception error)
        {
            context.LogError($"Brutality ragdoll root placement unavailable: {error.GetBaseException().Message}");
        }
    }

    static void Built(object r, BonePose? __result)
    {
        if (__result is not { } pose || setup?.GetValue(r) is not CharacterPoseSetup { Rig: { } rig }
            || rig.Handle("Bip01") is not int root || root >= pose.Set.Length || pose.Set[root] || HasBody(r, root)) return;
        // The simulated bone closest to the root, the trunk before a limb at the same depth.
        int anchor = -1, best = int.MaxValue;
        for (int h = 0; h < pose.Set.Length; h++)
        {
            if (!pose.Set[h]) continue;
            int depth = 0;
            int at = h;
            while (at >= 0 && at != root && depth < 64) { at = rig.Parent[at]; depth++; }
            if (at != root) continue;
            string name = rig.ByHandle[h]?.Name ?? "";
            int score = depth * 2 + (name.Contains("Spine", StringComparison.Ordinal) || name.Contains("Pelvis", StringComparison.Ordinal) ? 0 : 1);
            if (score < best) (best, anchor) = (score, h);
        }
        if (anchor < 0) return;
        var rootBind = Quaternion.Inverse(rig.BindRotationInverse[root]);
        var anchorBind = Quaternion.Inverse(rig.BindRotationInverse[anchor]);
        var relative = Quaternion.Normalize(Quaternion.Inverse(rootBind) * anchorBind);
        var offset = Vector3.Transform(rig.BindPosition[anchor] - rig.BindPosition[root], Quaternion.Inverse(rootBind));
        var rotation = Quaternion.Normalize(pose.Rotation[anchor] * Quaternion.Inverse(relative));
        var position = pose.Position[anchor] - Vector3.Transform(offset, rotation);
        if (!float.IsFinite(position.X + position.Y + position.Z) || !float.IsFinite(rotation.W)) return;
        pose.Set[root] = true;
        pose.Rotation[root] = rotation;
        pose.Position[root] = position;
    }

    /// <summary>
    /// Whether the ragdoll file has an actor on <paramref name="root"/>. A partial ragdoll (a hit limb, a body being lifted) leaves
    /// that actor's bone unset while the animation still drives it, so only a file without the actor is placed here.
    /// </summary>
    static bool HasBody(object r, int root)
    {
        if (definition?.GetValue(r) is not RagdollDefinition { Bodies: { } bodies }) return true;
        foreach (var body in bodies)
            if (body.Bone == root) return true;
        return false;
    }
}
