using System.Globalization;
using System.Numerics;
using Meitou.Game.Ui;

namespace Meitou.Earthworks;

/// <summary>
/// The selected Earthworks building's panel until it is complete: its area's width and depth in metres, each a button that widens it in the
/// original's 7.2 m grid and wraps round at the kind's limit; and a Leveling's floor height (raise, lower, take a neighbouring floor's height,
/// back to automatic). The building's own rotation, chosen when placing it, turns the area.
/// </summary>
sealed class AreaPanel : IUiExtension
{
    const float Step = 72;

    /// <summary>A Passage's length grows by this past 115.2 m (57.6 m), so its 921.6 m are within reach.</summary>
    const float LongStep = 576;

    /// <summary>A Leveling's height step (1.8 m).</summary>
    const float Rise = 18;

    public string Id => "dxseba.earthworks.ui";

    public void Register(UiRegistration registration) => registration.AddBuildingActions(Actions);

    static IEnumerable<UiBuildingAction> Actions(UiBuildingContext context)
    {
        var building = context.Building;
        if (building.Record is not { } record || !Clearings.Kinds.TryGetValue(record, out var kind))
            return [];

        if (building.SiteId is not { } site || !building.Owned)
            return [];

        if (kind != "Clearing" && (AreaSystem.Done.Contains(site) || context.Snapshot.Buildings.Any(b => b.Id == site && b.Complete))) return [];

        var size = AreaSystem.Clamp(kind, AreaSystem.Published.TryGetValue(site, out var own) ? own : EarthworksMod.Settings.DefaultSize);
        List<UiBuildingAction> actions = [.. Sides(context, site, kind, size)];
        if (kind == "Leveling") actions.AddRange(Heights(context, site));

        return actions;
    }

    static IEnumerable<UiBuildingAction> Sides(UiBuildingContext context, string site, string kind, Vector2 size)
    {
        bool road = kind == "Passage";
        float least = road ? EarthworksSettings.RoadNarrowest : EarthworksSettings.Least;
        yield return new UiBuildingAction($"Width: {Metres(size.X)} m", $"Widen the area by 7.2 m (back to {Metres(least)} m after 115.2 m).",
            () => context.Enqueue(new SetAreaCommand(site, Next(size.X, least, EarthworksSettings.Most), size.Y) { Tick = context.Tick }));

        string name = road ? "Length" : "Depth";
        float most = road ? EarthworksSettings.RoadLongest : EarthworksSettings.Most;
        yield return new UiBuildingAction($"{name}: {Metres(size.Y)} m", $"Lengthen the area (back to 14.4 m after {Metres(most)} m).",
            () => context.Enqueue(new SetAreaCommand(site, size.X, Next(size.Y, EarthworksSettings.Least, most)) { Tick = context.Tick }));
    }

    /// <summary>The floor height's buttons, once the Leveling has shaped the ground (its height is known then).</summary>
    static IEnumerable<UiBuildingAction> Heights(UiBuildingContext context, string site)
    {
        var projects = Shaping.InForce(Clearings.Terrain);
        if (!projects.TryGetValue(site, out var level)) yield break;

        void Set(float height) => context.Enqueue(new SetLevelCommand(site, height) { Tick = context.Tick });

        string how = level.Auto ? "automatic" : "chosen";
        yield return new UiBuildingAction($"Raise floor: {Metres(level.Target)} m", $"Raise the floor by 1.8 m (its height is {how}).",
            () => Set(level.Target + Rise));
        yield return new UiBuildingAction("Lower floor", "Lower the floor by 1.8 m.", () => Set(level.Target - Rise));

        var next = projects.Values.Where(p => p.Kind == ProjectKind.Leveling && p.Site != site && level.Near(p))
            .OrderBy(p => MathF.Abs(p.Target - level.Target)).FirstOrDefault();
        if (next is not null && next.Target != level.Target)
            yield return new UiBuildingAction($"Match floor: {Metres(next.Target)} m", "Take the height of the nearest floor beside this one.",
                () => Set(next.Target));

        if (!level.Auto) yield return new UiBuildingAction("Automatic height", "Level at the ground's height at the centre.", () => Set(float.NaN));
    }

    /// <summary>
    /// The side after <paramref name="side"/>: 7.2 m more (57.6 m past 115.2 m), back to <paramref name="least"/> past <paramref name="most"/>.
    /// </summary>
    static float Next(float side, float least, float most)
    {
        float next = side + (side >= EarthworksSettings.Most ? LongStep : Step);
        return next > most + .5f ? least : Math.Min(next, most);
    }

    static string Metres(float units) => (units / 10).ToString("0.0", CultureInfo.InvariantCulture);
}
