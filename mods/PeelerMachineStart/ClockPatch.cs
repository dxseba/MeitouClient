using System.Reflection;
using HarmonyLib;
using Meitou.Game.Host;
using Meitou.Modding;

namespace Meitou.PeelerMachineStart;

/// <summary>
/// Sets the time of day for the start. The code-mod API has no clock setter (the host copies its clock into <c>World.GameHours</c> before every
/// tick), so a Harmony prefix on <c>WorldSession.SimulationTick</c> moves the session's clock at the next tick, keeping the day.
/// </summary>
static class ClockPatch
{
    /// <summary>
    /// The hour of day asked for and not yet set, or NaN for none (written on the simulation thread, read there by the next tick).
    /// </summary>
    static double s_pending = double.NaN;

    /// <summary>
    /// Patches the session's tick; false when the method is not there.
    /// </summary>
    public static bool Apply(ModContext context)
    {
        MethodInfo? tick = AccessTools.Method(typeof(WorldSession), "SimulationTick");
        if (tick is null)
        {
            return false;
        }

        context.Harmony.Patch(tick, prefix: new HarmonyMethod(typeof(ClockPatch), nameof(Prefix)));
        return true;
    }

    /// <summary>
    /// Asks for <paramref name="hour"/> (0 to 24) at the next tick.
    /// </summary>
    public static void Request(double hour) => Volatile.Write(ref s_pending, hour);

#pragma warning disable IDE1006 // Harmony's injected parameter name
    /// <summary>
    /// Harmony prefix: sets a pending hour on the ticking session's clock, before the tick copies the clock into the world.
    /// </summary>
    static void Prefix(WorldSession __instance)
    {
        double hour = Interlocked.Exchange(ref s_pending, double.NaN);
        if (!double.IsNaN(hour))
        {
            __instance.Clock.SetHourOfDay(hour);
        }
    }
#pragma warning restore IDE1006
}
