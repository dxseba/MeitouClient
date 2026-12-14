using System.Collections;
using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.World;
using Meitou.Game.Host;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.Brutality;

/// <summary>
/// Bloody footprints by the ground walked (the "Blood rivers" and "Wet blood pools" settings' companion): the stock host leaves a print where
/// the posed body's foot settles, but its feet are not fitted to the ground, so on a slope one stays under the terrain and the other above it, a
/// walker raised a footfall every 30 units or so and seldom stepped in a pool at all (Observed, testgame1). Instead every walker the host tracks
/// (<c>BloodFootprints.Update</c>) steps once per <see cref="Stride"/> of ground covered, left and right foot in turn, each
/// <see cref="FootSide"/> to its side of the path, through the host's own <c>Deposit</c>: a step in a pool or splash wets that foot, a step on dry
/// ground while it is still wet leaves a print. The posed footfalls are then dropped, so no step leaves two prints.
/// </summary>
internal static class StockStridePrints
{
    internal static Func<bool> Enabled = static () => false;

    /// <summary>The ground covered between one foot's step and the other's, and how far either foot lies to the side of the path, in units.</summary>
    const float Stride = 2.4f, FootSide = 0.45f, MaxMovement = 24;

    sealed class Walker
    {
        public Vector3 From;
        public float Walked;
        public bool NextRight;
        /// <summary>The prints each foot has left beyond the host's four since it was last wetted.</summary>
        public int ExtraLeft, ExtraRight;
    }

    /// <summary>
    /// The prints a wetted foot leaves beyond the host's four (its sole keeps one step's blood for each), fading as the host's last one, and how
    /// much stronger every print is laid: the host's alone were few and faint once its steps came by the ground walked.
    /// </summary>
    const int ExtraSteps = 5;
    const float Strength = 1.35f;

    static FieldInfo? soleLeft, soleRight, soleSteps;
    static FieldInfo? trailsField, tickField, nowField, hostField, sessionField, trailPosition, trailSeen;
    static MethodInfo? walks, hasFoot, boot, deposit;
    static readonly Dictionary<CharacterId, Walker> walkers = [];
    static readonly Dictionary<CharacterId, Vector3> before = [];

    internal static void Install(ModContext context)
    {
        try
        {
            var prints = AccessTools.TypeByName("Meitou.Game.Effects.BloodFootprints") ?? throw new TypeLoadException("BloodFootprints");
            var host = AccessTools.TypeByName("Meitou.Game.GameHost") ?? throw new TypeLoadException("GameHost");
            var trail = AccessTools.Inner(prints, "Trail") ?? throw new TypeLoadException("BloodFootprints.Trail");
            trailsField = Need(prints, "_trails");
            tickField = Need(prints, "_tick");
            nowField = Need(prints, "_now");
            hostField = AccessTools.GetDeclaredFields(prints).FirstOrDefault(f => f.FieldType == host) ?? throw new MissingFieldException("BloodFootprints", "host");
            sessionField = Need(host, "Session");
            trailPosition = Need(trail, "Position");
            trailSeen = Need(trail, "Seen");
            soleLeft = Need(trail, "Left");
            soleRight = Need(trail, "RightSole");
            soleSteps = AccessTools.Field(soleLeft.FieldType, "<Steps>k__BackingField") ?? Need(soleLeft.FieldType, "Steps");
            var surfaces = AccessTools.TypeByName("Meitou.Game.Rendering.Terrain.TerrainDecalRenderer");
            context.Harmony.Patch(AccessTools.Method(surfaces, "AddFootprint"), prefix: new(typeof(StockStridePrints), nameof(BeforePrint)));
            walks = AccessTools.Method(prints, "Walks") ?? throw new MissingMethodException("BloodFootprints", "Walks");
            hasFoot = AccessTools.Method(prints, "HasFoot") ?? throw new MissingMethodException("BloodFootprints", "HasFoot");
            boot = AccessTools.Method(prints, "Boot") ?? throw new MissingMethodException("BloodFootprints", "Boot");
            deposit = AccessTools.Method(prints, "Deposit") ?? throw new MissingMethodException("BloodFootprints", "Deposit");
            context.Harmony.Patch(AccessTools.Method(prints, "Update"),
                prefix: new(typeof(StockStridePrints), nameof(BeforeUpdate)), postfix: new(typeof(StockStridePrints), nameof(AfterUpdate)));
            context.Harmony.Patch(AccessTools.Method(prints, "Footfall"), prefix: new(typeof(StockStridePrints), nameof(BeforeFootfall)));
            context.Harmony.Patch(AccessTools.Method(prints, "Clear"), postfix: new(typeof(StockStridePrints), nameof(Cleared)));
        }
        catch (Exception error)
        {
            context.Log($"Brutality stride footprints unavailable: {error.GetBaseException().Message}");
            deposit = null;
        }
    }

    static int Steps(object trail, FieldInfo sole) => (int)soleSteps!.GetValue(sole.GetValue(trail))!;

    /// <summary>Every bloody print laid a little stronger (its alpha, the host's 50 + 45 a step of blood left, times <see cref="Strength"/>).</summary>
    static void BeforePrint(ref uint abgr)
    {
        if (deposit is null || !Enabled()) return;
        uint alpha = (uint)Math.Min(255, (abgr >> 24) * Strength);
        abgr = alpha << 24 | (abgr & 0xFFFFFF);
    }

    static FieldInfo Need(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);

    static bool BeforeFootfall() => deposit is null || !Enabled();

    static void Cleared() => walkers.Clear();

    static void BeforeUpdate(object __instance)
    {
        before.Clear();
        if (deposit is null || !Enabled() || trailsField!.GetValue(__instance) is not IDictionary trails) return;
        foreach (DictionaryEntry e in trails) before[(CharacterId)e.Key] = (Vector3)trailPosition!.GetValue(e.Value)!;
    }

    static void AfterUpdate(object __instance, TerrainDecalStore? store)
    {
        if (deposit is null || !Enabled() || store is null || trailsField!.GetValue(__instance) is not IDictionary trails) return;
        try
        {
            long tick = (long)tickField!.GetValue(__instance)!;
            double now = (double)nowField!.GetValue(__instance)!;
            if (hostField!.GetValue(__instance) is not { } host || sessionField!.GetValue(host) is not WorldSession session) return;
            var actors = new Dictionary<CharacterId, CharacterSnapshot>();
            foreach (var c in session.CurrentSnapshot.Characters) actors[c.Id] = c;

            foreach (DictionaryEntry e in trails)
            {
                var id = (CharacterId)e.Key;
                if ((long)trailSeen!.GetValue(e.Value)! != tick || !actors.TryGetValue(id, out var actor)) continue;
                if (!walkers.TryGetValue(id, out var walker))
                {
                    walkers[id] = new Walker { From = actor.Position };
                    continue;
                }

                var from = before.TryGetValue(id, out var seen) ? seen : walker.From;
                walker.From = actor.Position;
                Walk(__instance, store, e.Value!, actor, from, walker, now);
            }

            foreach (var id in walkers.Keys.Where(id => !trails.Contains(id)).ToArray()) walkers.Remove(id);
        }
        catch (Exception error)
        {
            deposit = null;
            Console.Error.WriteLine($"Brutality stride footprints: {error}");
        }
    }

    static void Walk(object prints, TerrainDecalStore store, object trail, CharacterSnapshot actor, Vector3 from, Walker walker, double now)
    {
        var path = new Vector2(actor.Position.X - from.X, actor.Position.Z - from.Z);
        float moved = path.Length();
        if (moved < 1e-3f || moved > MaxMovement) return;
        var args = new object?[] { actor, null };
        if (!(bool)walks!.Invoke(null, args)! || args[1] is not { } look) return;

        var along = path / moved;
        var across = new Vector2(along.Y, -along.X);
        walker.Walked += moved;
        while (walker.Walked >= Stride)
        {
            walker.Walked -= Stride;
            bool right = walker.NextRight;
            walker.NextRight = !right;
            if (!(bool)hasFoot!.Invoke(null, [actor, right])!) continue;

            // Where the step landed: back along the path by what was walked past it, to that foot's side.
            var at = new Vector2(actor.Position.X, actor.Position.Z) - along * walker.Walked + across * (right ? FootSide : -FootSide);
            var foot = new Vector3(at.X, actor.Position.Y, at.Y);
            var sole = right ? soleRight! : soleLeft!;
            int stepsBefore = Steps(trail, sole);
            deposit!.Invoke(prints, [store, trail, right, foot, across, boot!.Invoke(null, [look]), look, now]);
            int stepsAfter = Steps(trail, sole);
            ref int extra = ref right ? ref walker.ExtraRight : ref walker.ExtraLeft;
            if (stepsAfter > stepsBefore) extra = ExtraSteps;   // wetted in a pool
            else if (stepsAfter == 0 && stepsBefore == 1 && extra > 0)
            {
                // The host's last print: the sole keeps one more step's blood while the extra last.
                extra--;
                var boxed = sole.GetValue(trail)!;
                soleSteps!.SetValue(boxed, 1);
                sole.SetValue(trail, boxed);
            }
        }
    }
}
