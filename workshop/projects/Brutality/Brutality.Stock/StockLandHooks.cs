using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Meitou.Data.Gameplay.Combat;
using Meitou.Modding;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace Meitou.Brutality;

/// <summary>
/// Hooks <see cref="HitResolver.LandDetailed{TCover}"/> where the combat system calls it. Its value-type instantiations cannot be patched
/// directly with Harmony 3.0.0-rc.7 (Meitou 0.22.2: "is generic"), so each call in <see cref="CombatSystem"/> is redirected to
/// <see cref="Land{TCover}"/>, which runs the hooks around the original.
/// </summary>
internal static class StockLandHooks
{
    internal delegate void Before(MedicalState medical, in MedicalContext ctx, in DamagePacket packet, float toughness, CombatConstants c, bool bolt);

    static readonly List<Before> before = [];
    static readonly List<Action<MedicalState, bool>> after = [];
    static MethodInfo? redirect;
    static bool installed;

    /// <summary>
    /// Adds <paramref name="hook"/> to run before every land, and <paramref name="finish"/> after it (also when it throws); false when the
    /// calls could not be found.
    /// </summary>
    internal static bool Add(ModContext context, Before hook, Action<MedicalState, bool>? finish = null)
    {
        if (!installed && !Install(context)) return false;
        before.Add(hook);
        if (finish is not null) after.Add(finish);
        return true;
    }

    static bool Install(ModContext context)
    {
        var land = typeof(HitResolver).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method.Name == nameof(HitResolver.LandDetailed) && method.IsGenericMethodDefinition);
        redirect = AccessTools.Method(typeof(StockLandHooks), nameof(Land));
        var callers = typeof(CombatSystem).Assembly.GetTypes()
            .Where(type => type == typeof(CombatSystem) || type.DeclaringType == typeof(CombatSystem))
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(method => !method.IsAbstract && !method.ContainsGenericParameters && Calls(method, land))
            .ToArray();
        if (callers.Length == 0) return false;
        var transpiler = new HarmonyMethod(AccessTools.Method(typeof(StockLandHooks), nameof(Redirect)));
        foreach (var caller in callers) context.Harmony.Patch(caller, transpiler: transpiler);
        return installed = true;
    }

    static bool Calls(MethodInfo method, MethodInfo land)
    {
        try
        {
            return PatchProcessor.ReadMethodBody(method).Any(code => code.Value is MethodInfo called
                && called.IsGenericMethod && called.GetGenericMethodDefinition() == land);
        }
        catch (Exception) { return false; }
    }

    static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var code in instructions)
        {
            if ((code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt) && code.operand is MethodInfo { IsGenericMethod: true } called
                && called.Name == nameof(HitResolver.LandDetailed) && called.DeclaringType == typeof(HitResolver))
            {
                code.opcode = OpCodes.Call;
                code.operand = redirect!.MakeGenericMethod(called.GetGenericArguments());
            }
            yield return code;
        }
    }

    static (int Part, HitDamage Damage, ArmourAbsorbed Absorbed, Meitou.Data.Gameplay.Combat.ArmourType? Struck) Land<TCover>(MedicalState medical, in MedicalContext ctx, in DamagePacket packet,
        ReadOnlySpan<ArmourPiece> armour, TCover coverRoll, float toughness, bool lowStrike, bool directionSix, CombatConstants c,
        List<MedicalEvent>? events) where TCover : struct, ICoverRoll
    {
        bool bolt = typeof(TCover).Name == "BoltCover";
        foreach (var hook in before) hook(medical, ctx, packet, toughness, c, bolt);
        try
        {
            return HitResolver.LandDetailed(medical, ctx, packet, armour, coverRoll, toughness, lowStrike, directionSix, c, events);
        }
        finally
        {
            foreach (var finish in after) finish(medical, bolt);
        }
    }
}
