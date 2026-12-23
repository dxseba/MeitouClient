using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.Nitoryu;

/// <summary>
/// Where the pose engine runs (the original hooks <c>Ogre::Skeleton::_updateTransforms</c>: after the game's clips are blended into the bones'
/// local transforms and before the world transforms are derived from them). Meitou's counterpart is <c>PoseScratch.Derive</c>, called once per
/// character pose on the renderer's pose threads; the engine (<see cref="ArmsPose"/>) edits the scratch's local rotations and positions there
/// and the derivation carries them down the skeleton. Display only.
/// <para>
/// Harmony: on <c>CharacterRenderer.Repose</c> a prefix (the frame's layers and game clock, read from the renderer's fields), a transpiler that
/// hands the posed character's key and layer range to <see cref="Begin"/>, and a finalizer; a prefix on <c>PoseScratch.Derive</c>. The state is
/// kept per draw key (the hidden copies the host poses for portraits and next looks have their own) and forgotten 10 s after its last pose.
/// A rig the engine refuses (<see cref="ArmsRig.Failure"/>) is logged once and its character drawn with the fixed grip.
/// </para>
/// </summary>
static class ArmsHook
{
    /// <summary>
    /// The characters whose rig the engine refused (their second blade takes the fixed grip, <see cref="OffHandLook"/>).
    /// </summary>
    public static readonly ConcurrentDictionary<CharacterId, byte> Refused = new();

    const double ForgetSeconds = 10;

    static readonly ConcurrentDictionary<long, ArmsPose> States = new();
    static readonly ConcurrentDictionary<string, byte> Logged = new();
    static AccessTools.FieldRef<PoseScratch, SkeletonRig>? s_rig;
    static AccessTools.FieldRef<PoseScratch, Vector3[]>? s_pos;
    static AccessTools.FieldRef<PoseScratch, Quaternion[]>? s_rot;
    // Newer renderers build layers on the posing thread and pack local transforms in BoneLanes.
    static FieldInfo? s_threadLayers;
    static AccessTools.FieldRef<PoseScratch, float[]>? s_local;
    static Func<ReadOnlySpan<float>, int, Quaternion>? s_readRotation;
    static Func<ReadOnlySpan<float>, int, Vector3>? s_readPosition;
    static Action<Span<float>, int, Quaternion>? s_writeRotation;
    static Action<Span<float>, int, Vector3>? s_writePosition;
    [ThreadStatic] static Quaternion[]? s_rotations;
    [ThreadStatic] static Vector3[]? s_positions;
    static FieldInfo? s_key, s_layerStart, s_layerCount;
    static NitoryuConfig? s_config;
    static ModContext? s_context;
    static int s_failed, s_poses;

    [ThreadStatic] static bool s_on;
    [ThreadStatic] static long s_drawKey;
    [ThreadStatic] static int s_start, s_count;
    [ThreadStatic] static ActiveLayer[]? s_layers;
    [ThreadStatic] static double s_now;

    #region Patch

    public static void Patch(ModContext context, NitoryuConfig config)
    {
        s_context = context;
        s_config = config;
        ArmsClips.Load(context.Data);
        if (!config.MirrorPose)
        {
            context.Log("[OffHand] mirror_pose = 0: pose engine off; the second blade hangs in the left hand with a fixed grip");
            return;
        }

        var renderer = AccessTools.TypeByName("Meitou.Game.Rendering.Characters.CharacterRenderer");
        var repose = renderer is null ? null : AccessTools.Method(renderer, "Repose");
        var derive = AccessTools.Method(typeof(PoseScratch), "Derive");
        var live = renderer is null ? null : AccessTools.Inner(renderer, "Live");
        (s_key, s_layerStart, s_layerCount) = live is null ? (null, null, null)
            : (AccessTools.Field(live, "Key"), AccessTools.Field(live, "LayerStart"), AccessTools.Field(live, "LayerCount"));
        if (live is not null && s_layerStart is null && s_layerCount is null)
            s_threadLayers = AccessTools.Field(renderer, "s_layers");
        if (repose is null || derive is null || s_key is null ||
            ((s_layerStart is null || s_layerCount is null) && s_threadLayers?.FieldType != typeof(List<ActiveLayer>)) || !Fields(renderer!))
        {
            context.LogError("CharacterRenderer.Repose or PoseScratch.Derive not found: pose engine off, the second blade takes the fixed grip");
            return;
        }

        context.Harmony.Patch(repose, prefix: new HarmonyMethod(typeof(ArmsHook), s_threadLayers is null ? nameof(ReposePrefix) : nameof(ThreadPrefix)),
            finalizer: new HarmonyMethod(typeof(ArmsHook), nameof(ReposeFinalizer)),
            transpiler: new HarmonyMethod(typeof(ArmsHook), nameof(ReposeTranspiler)));
        context.Harmony.Patch(derive, prefix: new HarmonyMethod(typeof(ArmsHook), nameof(DerivePrefix)));
    }

    static bool Fields(Type renderer)
    {
        if ((s_threadLayers is null && AccessTools.Field(renderer, "_layers") is null) || AccessTools.Field(renderer, "_motionSeconds") is null) return false;
        if (AccessTools.Field(typeof(PoseScratch), "_rig") is null) return false;

        s_rig = AccessTools.FieldRefAccess<PoseScratch, SkeletonRig>("_rig");
        if (AccessTools.Field(typeof(PoseScratch), "_local")?.FieldType == typeof(float[]))
        {
            var lanes = typeof(PoseScratch).Assembly.GetType(typeof(PoseScratch).Namespace + ".BoneLanes");
            if (lanes is null) return false;
            s_readRotation = lanes.GetMethod("Rotation")?.CreateDelegate<Func<ReadOnlySpan<float>, int, Quaternion>>();
            s_readPosition = lanes.GetMethod("Position")?.CreateDelegate<Func<ReadOnlySpan<float>, int, Vector3>>();
            s_writeRotation = lanes.GetMethod("SetRotation")?.CreateDelegate<Action<Span<float>, int, Quaternion>>();
            s_writePosition = lanes.GetMethod("SetPosition")?.CreateDelegate<Action<Span<float>, int, Vector3>>();
            s_local = AccessTools.FieldRefAccess<PoseScratch, float[]>("_local");
            return s_readRotation != null && s_readPosition != null && s_writeRotation != null && s_writePosition != null;
        }
        s_pos = AccessTools.FieldRefAccess<PoseScratch, Vector3[]>("_pos");
        s_rot = AccessTools.FieldRefAccess<PoseScratch, Quaternion[]>("_rot");
        return true;
    }

    /// <summary>
    /// <c>Begin(l.Key, l.LayerStart, l.LayerCount)</c> at the start of <c>Repose(ref Live l, CharState state)</c>.
    /// </summary>
    static IEnumerable<CodeInstruction> ReposeTranspiler(IEnumerable<CodeInstruction> code)
    {
        yield return new CodeInstruction(OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Ldfld, s_key);
        if (s_layerStart is null) yield return new CodeInstruction(OpCodes.Ldc_I4_0);
        else
        {
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Ldfld, s_layerStart);
        }
        if (s_layerCount is null) yield return new CodeInstruction(OpCodes.Ldc_I4_0);
        else
        {
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Ldfld, s_layerCount);
        }
        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ArmsHook), nameof(Begin)));
        foreach (var instruction in code) yield return instruction;
    }

    #endregion

    #region Hooks

#pragma warning disable IDE1006 // Harmony's injected parameter names
    static void ThreadPrefix(double ____motionSeconds)
    {
        s_now = ____motionSeconds;
        s_on = false;
    }

    static void ReposePrefix(ActiveLayer[] ____layers, double ____motionSeconds)
    {
        s_layers = ____layers;
        s_now = ____motionSeconds;
        s_on = false;
    }

    static Exception? ReposeFinalizer(Exception? __exception)
    {
        s_on = false;
        s_layers = null;
        return __exception;
    }

    static void DerivePrefix(PoseScratch __instance)
    {
        if (!s_on || s_failed != 0) return;

        s_on = false;
        try
        {
            Run(__instance);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (Interlocked.Exchange(ref s_failed, 1) == 0) s_context?.LogError($"pose engine failed ({e.GetType().Name}: {e.Message}); it is off");
        }
    }
#pragma warning restore IDE1006

    /// <summary>
    /// The character the renderer is about to pose on this thread (called from <c>Repose</c>'s first instructions).
    /// </summary>
    public static void Begin(long key, int start, int count)
    {
        (s_drawKey, s_start, s_count) = (key, start, count);
        s_on = PoseRequests.Table.Count > 0;
    }

    #endregion

    #region Run

    /// <summary>
    /// The engine's frame for the character being posed, when it has a request and its rig builds.
    /// </summary>
    static void Run(PoseScratch scratch)
    {
        var id = PoseRequests.Character(s_drawKey);
        if (!PoseRequests.Table.TryGetValue(id, out var request) || s_config is not { } config) return;

        var skeleton = s_rig!(scratch);
        var rig = ArmsRig.Of(skeleton);
        if (rig.Failure is { } failure)
        {
            Refuse(id, failure);
            return;
        }

        var pose = States.AddOrUpdate(s_drawKey, _ => new ArmsPose(rig), (_, kept) => kept.Rig == rig ? kept : new ArmsPose(rig));
        var layers = s_layers is { } all && s_start >= 0 && s_start + s_count <= all.Length ? all.AsSpan(s_start, s_count) : [];
        if (s_threadLayers?.GetValue(null) is List<ActiveLayer> current)
            layers = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(current);
        if (s_local is not null)
        {
            int count = skeleton.BoneCount;
            if (s_rotations?.Length != count) s_rotations = new Quaternion[count];
            if (s_positions?.Length != count) s_positions = new Vector3[count];
            var packed = s_local(scratch);
            for (int i = 0; i < count; i++)
            {
                s_rotations[i] = s_readRotation!(packed, i);
                s_positions[i] = s_readPosition!(packed, i);
            }
            pose.Frame(s_rotations, s_positions, request, s_now, new ArmsFrame(config, ArmsClips.Of(skeleton), layers));
            for (int i = 0; i < count; i++)
            {
                s_writeRotation!(packed, i, s_rotations[i]);
                s_writePosition!(packed, i, s_positions[i]);
            }
        }
        else pose.Frame(s_rot!(scratch), s_pos!(scratch), request, s_now, new ArmsFrame(config, ArmsClips.Of(skeleton), layers));
        if (Interlocked.Increment(ref s_poses) % 4096 == 0) Forget(s_now);
    }

    static void Refuse(CharacterId id, string failure)
    {
        Refused.TryAdd(id, 0);
        if (Logged.TryAdd(failure, 0)) s_context?.Log($"pose engine refused a rig ({failure}): its second blade takes the fixed grip");
    }

    /// <summary>
    /// Forgets the states not posed for 10 s (characters gone or out of view).
    /// </summary>
    static void Forget(double now)
    {
        foreach (var (key, pose) in States)
        {
            if (!(now - pose.LastPosed < ForgetSeconds) || now < pose.LastPosed - ForgetSeconds) States.TryRemove(key, out _);
        }
    }

    #endregion
}
