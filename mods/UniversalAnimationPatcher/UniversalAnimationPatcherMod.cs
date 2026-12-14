using Meitou.Modding;

namespace Meitou.UniversalAnimationPatcher;

/// <summary>
/// Port of "Universal Animation Patcher" (Workshop 3849648370): as the game data loads, the animation packs mods have added to the Greenlander are
/// added to every race a mod made that is not an animal, so modded races play the same animations without a compatibility patch each. The
/// original does it after the game's data post-processing; here it runs in Meitou's late data pass, once every mod's data and data phase are
/// merged.
/// </summary>
public sealed class UniversalAnimationPatcherMod : IMod, IModDataPhase
{
    public void EditData(ModDataContext context)
    {
    }

    public void EditLateData(ModDataContext context) => AnimationPatch.Apply(context);

    public void Initialize(ModContext context)
    {
    }
}
