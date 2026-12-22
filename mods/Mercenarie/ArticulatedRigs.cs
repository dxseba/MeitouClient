using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Data.Ogre;
using Meitou.Modding;

namespace Meitou.Mercenarie;

/// <summary>
/// The original's articulated human skeletons take the body-shape sliders. Its <c>Guild Escort Contracts.mod</c> gives Greenlanders and
/// Scorchlanders <c>human_male_fingers.mesh</c> / <c>human_female_fingers.mesh</c>, whose skeletons are the human one's 30 bones plus 30 finger
/// bones. Kenshi shapes only 30-bone skeletons, so the original's plugin checks its finger skeletons against the vanilla ones and lets them through
/// that count gate (a hook on <c>Ogre::Skeleton::getNumBones</c> in the proportions function). Meitou has the same gate in
/// <see cref="CharacterRigs"/> (<see cref="SkeletonRig.BoneCount"/> against <see cref="CharacterShape.HumanBoneCount"/>, in <c>Shape</c> and
/// <see cref="CharacterRigs.Reshape"/>); a transpiler hands it 30 for a skeleton built like one of the checked ones. README "Facts".
/// </summary>
static class ArticulatedRigs
{
    /// <summary>The skeletons the original's plugin names, each with the vanilla skeleton its first 30 bones must match.</summary>
    static readonly (string File, string Vanilla)[] Skeletons =
    [
        ("human_male_fingers.skeleton", "male_skeleton.skeleton"),
        ("human_female_fingers.skeleton", "female_skeleton.skeleton"),
        ("tmtrn_male_fingers.skeleton", "male_skeleton.skeleton"),
        ("tmtrn_female_fingers.skeleton", "female_skeleton.skeleton"),
    ];

    /// <summary>The checked articulated skeletons of each rig set (the renderer and the simulation each have one).</summary>
    static readonly ConditionalWeakTable<CharacterRigs, IReadOnlyList<OgreSkeleton>> CheckedByRigs = new();

    /// <summary>Whether a body's skeleton is built like a checked one, by skeleton.</summary>
    static readonly ConditionalWeakTable<OgreSkeleton, StrongBox<bool>> ArticulatedBySkeleton = new();

    static readonly ConditionalWeakTable<OgreSkeleton, OgreSkeleton> HumanSources = new();

    // Preserve race and mod clips. Only fill unresolved names on verified human rigs.
#pragma warning disable IDE1006
    static void MissingClip(OgreSkeleton __0, string __1, int __2, ref OgreAnimation? __result)
    {
        if (__2 == 0 && __result is null && HumanSources.TryGetValue(__0, out var human))
            __result = human.Animations.FirstOrDefault(a => a.Name.Equals(__1, StringComparison.OrdinalIgnoreCase));
    }
#pragma warning restore IDE1006

    static ModContext? s_context;
    static int s_logged, s_faulted;

    /// <summary>
    /// Patches the gate in <c>CharacterRigs.Shape</c> and <see cref="CharacterRigs.Reshape"/>; logs and leaves it when they are not found.
    /// </summary>
    public static void Install(ModContext context)
    {
        s_context = context;
        if (AccessTools.Method(typeof(SkeletonRig), "FindOwn", [typeof(OgreSkeleton), typeof(string), typeof(int)]) is { } find)
            context.Harmony.Patch(find, postfix: new HarmonyMethod(typeof(ArticulatedRigs), nameof(MissingClip)));
        Type[] shapeArgs = [typeof(CharacterAppearance), typeof(SkeletonRig), typeof(BodyBuild?)];
        var shape = AccessTools.Method(typeof(CharacterRigs), "Shape", shapeArgs);
        var reshape = AccessTools.Method(typeof(CharacterRigs), nameof(CharacterRigs.Reshape));
        if (shape is null || reshape is null)
        {
            const string message = "CharacterRigs.Shape or Reshape not found: the original's finger skeletons get no body sliders";
            context.LogError($"{message} (the port needs an update)");
            return;
        }

        var transpiler = new HarmonyMethod(typeof(ArticulatedRigs), nameof(Transpiler));
        context.Harmony.Patch(shape, transpiler: transpiler);
        context.Harmony.Patch(reshape, transpiler: transpiler);
    }

    /// <summary>
    /// Replaces the one read of <see cref="SkeletonRig.BoneCount"/> with <see cref="ShapeBoneCount"/>; any other count leaves the method.
    /// </summary>
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = instructions.ToList();
        var boneCount = AccessTools.Field(typeof(SkeletonRig), nameof(SkeletonRig.BoneCount));
        var reads = code.FindAll(i => i.LoadsField(boneCount));
        if (reads.Count != 1)
        {
            s_context?.LogError($"CharacterRigs.{original.Name} reads the bone count {reads.Count} times, not once: left unpatched");
            return code;
        }

        // The rig is on the stack: the field read becomes ldarg.0 (the rig set) and the call, which keeps the read's labels.
        int at = code.IndexOf(reads[0]);
        code[at].opcode = OpCodes.Ldarg_0;
        code[at].operand = null;
        code.Insert(at + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ArticulatedRigs), nameof(ShapeBoneCount))));
        return code;
    }

    /// <summary>The bone count the body-shape gate sees: 30 for a skeleton built like a checked articulated one, else the rig's own.</summary>
    public static int ShapeBoneCount(SkeletonRig rig, CharacterRigs rigs)
    {
        if (rig.BoneCount <= CharacterShape.HumanBoneCount) return rig.BoneCount;

        try
        {
            return IsArticulated(rig.Skeleton, rigs) ? CharacterShape.HumanBoneCount : rig.BoneCount;
        }
        catch (Exception e)
        {
            if (Interlocked.Exchange(ref s_faulted, 1) == 0)
                s_context?.LogError($"the finger skeleton check failed, they keep the vanilla gate: {e}");

            return rig.BoneCount;
        }
    }

    static bool IsArticulated(OgreSkeleton skeleton, CharacterRigs rigs) =>
        ArticulatedBySkeleton.GetValue(skeleton, s => new StrongBox<bool>(Checked(rigs).Any(c => SameBones(s, c)))).Value;

    static IReadOnlyList<OgreSkeleton> Checked(CharacterRigs rigs) => CheckedByRigs.GetValue(rigs, Check);

    /// <summary>The original's finger skeletons in the install that pass its plugin's check, logged once.</summary>
    static IReadOnlyList<OgreSkeleton> Check(CharacterRigs rigs)
    {
        var passed = new List<OgreSkeleton>();
        var notes = new List<string>();
        foreach (var (file, vanilla) in Skeletons)
        {
            if (rigs.Rig(file) is not { } rig) continue;

            var human = rigs.Rig(vanilla);
            bool ok = human is not null && Extends(rig.Skeleton, human.Skeleton);
            if (ok)
            {
                passed.Add(rig.Skeleton);
                HumanSources.GetValue(rig.Skeleton, _ => human!.Skeleton);
            }
            notes.Add($"{file} ({rig.Skeleton.Bones.Count} bones) {(ok ? "takes the body sliders" : $"does not match {vanilla}: vanilla gate")}");
        }

        string found = notes.Count == 0 ? "none found" : string.Join("; ", notes);
        if (Interlocked.Exchange(ref s_logged, 1) == 0) s_context?.Log($"finger skeletons: {found}");

        return passed;
    }

    /// <summary>
    /// The port's check (the plugin's own tables are not ported): 45 or 60 bones, the first 30 named and parented as <paramref name="human"/>'s,
    /// every further bone parented to an earlier one.
    /// </summary>
    static bool Extends(OgreSkeleton articulated, OgreSkeleton human)
    {
        var bones = articulated.Bones.ToDictionary(b => (int)b.Handle);
        if (bones.Count is not (45 or 60) || human.Bones.Count != CharacterShape.HumanBoneCount) return false;

        foreach (var b in human.Bones)
        {
            if (!bones.TryGetValue(b.Handle, out var a) || a.Name != b.Name || a.Parent != b.Parent) return false;
        }

        return bones.Values.All(a => a.Handle < CharacterShape.HumanBoneCount || (a.Parent is { } p && p < a.Handle));
    }

    /// <summary>Whether two skeletons have the same bones: handles, names and parents.</summary>
    static bool SameBones(OgreSkeleton a, OgreSkeleton b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a.Bones.Count != b.Bones.Count) return false;

        var other = b.Bones.ToDictionary(x => (int)x.Handle);
        return a.Bones.All(x => other.TryGetValue(x.Handle, out var y) && x.Name == y.Name && x.Parent == y.Parent);
    }
}
