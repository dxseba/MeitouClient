using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;

namespace Meitou.CraftASkeleton;

/// <summary>
/// Port of "Craft a Skeleton!" (Workshop 3779513209): an Undeployed Skeleton laid on the ground boots up as a skeleton in the player's active
/// squad. The original's data (<c>CraftASkeleton!.mod</c>: the research, the Skeleton Assembly Cradle, the parts and the skeleton's template)
/// arrives with it as a required item; its plugin is never loaded.
/// </summary>
public sealed class CraftASkeletonMod : IMod
{
    /// <summary>
    /// The CHARACTER the original spawns (its <c>STANDARD_SKELETON_TEMPLATE_STRING_ID</c>, "Crafted Standard Skeleton").
    /// </summary>
    const string Template = "19-CraftASkeleton!.mod";

    public void Initialize(ModContext context)
    {
        if (context.Data.Find(Template) is not { Type: FcsRecordType.Character })
        {
            context.Log($"Craft a Skeleton: no CHARACTER {Template} (is the original's Workshop item enabled?); chassis stay undeployed");
            return;
        }

        context.AddSystem("deploy", build => Build(build, context.Log), SystemAnchor.End);
        context.Log("Craft a Skeleton initialized");
    }

    /// <summary>
    /// The world's deploy system, with the standard systems it spawns and speaks through.
    /// </summary>
    static DeploySystem Build(SystemBuildContext build, Action<string> log) =>
        new(Template, build.Find<Simulation.Population.PopulationSystem>(), build.Find<DialogueSystem>(), log);
}
