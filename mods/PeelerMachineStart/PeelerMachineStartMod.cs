using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.PeelerMachineStart;

/// <summary>
/// Port of Peeler Machine Start (Workshop 3796118486; RE_Kenshi plugin, author not named, no licence stated): on a fresh run of its game start
/// the player's character is locked in the nearest free Peeler Machine, the clock goes to 22:45, blood to 50 and the first knock-out is cut
/// short. The start itself (money, relations, race, wounds, stats, towns) is the original's <c>PeelerMachineStart.mod</c>, a required item.
/// </summary>
public sealed class PeelerMachineStartMod : IMod
{
    /// <summary>
    /// Registers the start system and the clock patch.
    /// </summary>
    public void Initialize(ModContext context)
    {
        bool clock = ClockPatch.Apply(context);
        if (!clock)
        {
            context.Log("the game clock's tick was not found: the start keeps the start's own time of day");
        }

        context.AddSystem("peeler-start", _ => new PeelerStartSystem(context.Log), SystemAnchor.End);
        context.Log("Peeler Machine Start initialized");
    }
}
