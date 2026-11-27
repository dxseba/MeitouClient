using System.Linq.Expressions;
using System.Numerics;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Modding;

namespace Meitou.Nitoryu;

/// <summary>
/// The left arm mirrors the right one (the original's pose engine, a hook on <c>Ogre::Skeleton::_updateTransforms</c>: twin blades hold the left
/// arm as the right one's mirror image), so the second blade is held in a guard and swings with the first, not hanging from the free hand of
/// a one-handed clip. Display only, for a character drawn with the second blade in its left hand (<see cref="OffHandLook"/>).
/// <para>
/// After the clips are blended, each bone from <c>Bip01 L Clavicle</c> down takes its <c>R</c> partner's local transform reflected
/// (<see cref="Reflection"/>), weighted by what the port's own two-blade tracks (the <c>nitoryu </c> clips, which pose both arms themselves) leave
/// of the pose, so the change follows the clips' cross-fades.
/// </para>
/// Harmony: a prefix and a finalizer on <c>CharacterRenderer.Repose</c> (which character is posed, on its thread), prefixes on
/// <c>PoseScratch.BindLocal</c> (a pose starts) and <c>PoseScratch.Derive</c> (the local pose is complete); the layers' weights come from
/// <see cref="Mirror"/>'s prefix on <c>PoseScratch.AddLayer</c>.
/// </summary>
static class ArmMirror
{
    const string ClavicleBone = "Bip01 L Clavicle";

    static readonly ConditionalWeakTable<SkeletonRig, int[]> Arms = [];
    static AccessTools.FieldRef<PoseScratch, SkeletonRig>? s_rig;
    static AccessTools.FieldRef<PoseScratch, Vector3[]>? s_pos;
    static AccessTools.FieldRef<PoseScratch, Vector3[]>? s_scale;
    static AccessTools.FieldRef<PoseScratch, Quaternion[]>? s_rot;
    static Func<object, CharacterAppearance?>? s_look;
    static ModContext? s_context;
    static int s_failed;

    /// <summary>The character being posed on this thread holds the second blade; the weight of the port's own tracks in its pose so far.</summary>
    [ThreadStatic] static bool s_dual;
    [ThreadStatic] static float s_own;

    public static void Patch(ModContext context)
    {
        s_context = context;
        var renderer = AccessTools.TypeByName("Meitou.Game.Rendering.Characters.CharacterRenderer");
        var repose = renderer is null ? null : AccessTools.Method(renderer, "Repose");
        var bind = AccessTools.Method(typeof(PoseScratch), "BindLocal");
        var derive = AccessTools.Method(typeof(PoseScratch), "Derive");
        s_look = renderer is null ? null : LookGetter(renderer);
        if (repose is null || bind is null || derive is null || s_look is null || AccessTools.Field(typeof(PoseScratch), "_rig") is null)
        {
            context.Log("CharacterRenderer.Repose or PoseScratch's members not found: the left arm is not mirrored");
            return;
        }

        s_rig = AccessTools.FieldRefAccess<PoseScratch, SkeletonRig>("_rig");
        s_pos = AccessTools.FieldRefAccess<PoseScratch, Vector3[]>("_pos");
        s_scale = AccessTools.FieldRefAccess<PoseScratch, Vector3[]>("_scale");
        s_rot = AccessTools.FieldRefAccess<PoseScratch, Quaternion[]>("_rot");
        context.Harmony.Patch(repose, prefix: new HarmonyMethod(typeof(ArmMirror), nameof(ReposePrefix)),
            finalizer: new HarmonyMethod(typeof(ArmMirror), nameof(ReposeFinalizer)));
        context.Harmony.Patch(bind, prefix: new HarmonyMethod(typeof(ArmMirror), nameof(BindPrefix)));
        context.Harmony.Patch(derive, prefix: new HarmonyMethod(typeof(ArmMirror), nameof(DerivePrefix)));
    }

    /// <summary>A layer of weight <paramref name="w"/> was added to the pose on this thread (from <see cref="Mirror"/>'s prefix).</summary>
    public static void Note(string label, float w)
    {
        if (s_dual && label.StartsWith(NitoryuData.ClipPrefix, StringComparison.Ordinal)) s_own += w;
    }

    /// <summary><c>state => ((CharState)state).Asset?.Appearance</c>, compiled (the renderer's types are internal).</summary>
    static Func<object, CharacterAppearance?>? LookGetter(Type renderer)
    {
        var stateType = AccessTools.Inner(renderer, "CharState");
        var asset = stateType is null ? null : AccessTools.Field(stateType, "Asset");
        var look = asset is null ? null : AccessTools.Field(asset.FieldType, "Appearance");
        if (look is null) return null;

        var state = Expression.Parameter(typeof(object), "state");
        var assetValue = Expression.Field(Expression.Convert(state, stateType!), asset!);
        var body = Expression.Condition(Expression.Equal(assetValue, Expression.Constant(null, asset!.FieldType)),
            Expression.Constant(null, typeof(CharacterAppearance)), Expression.Field(assetValue, look));
        return Expression.Lambda<Func<object, CharacterAppearance?>>(body, state).Compile();
    }

#pragma warning disable IDE1006 // Harmony's injected parameter names
    static void ReposePrefix(object state)
    {
        s_dual = s_failed == 0 && NitoryuMod.Settings.MirrorArm && s_look!(state) is { } look && OffHandLook.Holds(look);
    }

    static Exception? ReposeFinalizer(Exception? __exception)
    {
        s_dual = false;
        return __exception;
    }

    static void BindPrefix() => s_own = 0;

    static void DerivePrefix(PoseScratch __instance)
    {
        if (!s_dual) return;

        try
        {
            float w = Math.Clamp(1 - s_own, 0, 1);
            if (w > 0.001f) MirrorArm(__instance, w);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (Interlocked.Exchange(ref s_failed, 1) == 0) s_context?.LogError($"left arm mirror failed ({e.GetType().Name}: {e.Message})");
        }
    }
#pragma warning restore IDE1006

    static void MirrorArm(PoseScratch scratch, float w)
    {
        var rig = s_rig!(scratch);
        var pos = s_pos!(scratch);
        var rot = s_rot!(scratch);
        var scale = s_scale!(scratch);
        var reflection = Reflection.Of(rig);
        foreach (int h in Arms.GetValue(rig, Arm))
        {
            int p = reflection.Partner[h];
            var q = reflection.Rotation(h, rot[p]);
            if (Quaternion.Dot(rot[h], q) < 0) q = -q;

            rot[h] = w >= 1 ? q : Quaternion.Normalize(Quaternion.Lerp(rot[h], q, w));
            pos[h] = Vector3.Lerp(pos[h], reflection.Position(h, pos[p]), w);
            scale[h] = Vector3.Lerp(scale[h], scale[p], w);
        }
    }

    /// <summary>The left arm's bones (<c>Bip01 L Clavicle</c> and below) that have a mirrored partner.</summary>
    static int[] Arm(SkeletonRig rig)
    {
        var reflection = Reflection.Of(rig);
        if (rig.Handle(ClavicleBone) is not { } clavicle) return [];

        var arm = new List<int>();
        for (int h = 0; h < rig.ByHandle.Length; h++)
        {
            if (reflection.Partner[h] is >= 0 and var p && p != h && Below(rig, h, clavicle)) arm.Add(h);
        }

        s_context?.Log($"left arm mirror: {arm.Count} bones from {ClavicleBone}");
        return [.. arm];
    }

    static bool Below(SkeletonRig rig, int h, int root)
    {
        for (int b = h; b >= 0; b = rig.Parent[b])
        {
            if (b == root) return true;
        }

        return false;
    }
}
