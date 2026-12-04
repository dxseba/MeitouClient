using System.Globalization;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation.Construction;

namespace Meitou.Earthworks;

/// <summary>
/// Shapes the ground for each Leveling and Passage building, as the original does when a project is confirmed (README "Shaping"): placing the
/// building sets its terrain patch at once, a new size or height shapes it again, losing the building before it is complete takes the patch away,
/// and a completed one keeps it for good. Host thread (the mod's frame); the patches go to the world as commands and are saved by the engine.
/// </summary>
sealed class Shaping(ModTerrain terrain)
{
    /// <summary>The original's most projects a save.</summary>
    public const int MaxProjects = 256;

    /// <summary>How long a set or removal may take to show in the patches in force before it is sent again (seconds).</summary>
    const double Patience = 5;

    /// <summary>
    /// How long after a world change nothing is sent (seconds), and how long a project's building must be missing before its patch goes: the
    /// screen's snapshot may still be the old world's for a moment while the patches in force are the new one's.
    /// </summary>
    const double Settling = 3, Missing = 1;

    /// <summary>The world the state below belongs to.</summary>
    int _world = -1;

    /// <summary>Sites with a set (its patch id) or a removal (null) sent and not yet in force, with when it was sent.</summary>
    readonly Dictionary<string, (string? Expect, double Sent)> _pending = new(StringComparer.Ordinal);

    /// <summary>Projects already reported as refused (site and size), so the notice is shown once.</summary>
    readonly HashSet<string> _told = new(StringComparer.Ordinal);

    /// <summary>Projects whose building is missing, with when it was first missed.</summary>
    readonly Dictionary<string, double> _missing = new(StringComparer.Ordinal);

    double _clock, _settled;

    public void Frame(ModFrame frame)
    {
        _clock += frame.Seconds;
        if (frame.WorldNumber != _world)
        {
            _world = frame.WorldNumber;
            _pending.Clear();
            _told.Clear();
            _missing.Clear();
            _settled = _clock + Settling;
        }

        if (_clock < _settled) return;

        var projects = InForce(terrain);
        Settle(projects);
        var live = Sites(frame.Snapshot.Buildings);
        foreach (var building in live.Values) Follow(frame, building, projects);

        Undo(projects, live);
    }

    /// <summary>Takes away the patch of a project whose building has been gone a while before it was completed (a cancel or a dismantle).</summary>
    void Undo(Dictionary<string, Project> projects, Dictionary<string, BuildingSnapshot> live)
    {
        foreach (string site in _missing.Keys.Where(s => live.ContainsKey(s) || !projects.ContainsKey(s)).ToList()) _missing.Remove(site);

        foreach (var project in projects.Values)
        {
            if (live.ContainsKey(project.Site) || AreaSystem.Done.Contains(project.Site)) continue;

            double since = _missing.TryAdd(project.Site, _clock) ? _clock : _missing[project.Site];
            if (_clock - since >= Missing) Send(project.Site, null, () => terrain.Remove(project.Id));
        }
    }

    /// <summary>This mod's projects in force, by site.</summary>
    public static Dictionary<string, Project> InForce(ModTerrain? terrain)
    {
        var projects = new Dictionary<string, Project>(StringComparer.Ordinal);
        foreach (string id in terrain?.Ids ?? [])
        {
            if (Project.Parse(id) is { } p) projects[p.Site] = p;
        }

        return projects;
    }

    /// <summary>The Leveling and Passage buildings on screen, by site.</summary>
    static Dictionary<string, BuildingSnapshot> Sites(IEnumerable<BuildingSnapshot> buildings) =>
        buildings.Where(b => Clearings.Kinds.GetValueOrDefault(b.Record) is "Leveling" or "Passage").ToDictionary(b => b.Id, StringComparer.Ordinal);

    /// <summary>Forgets the sends that show in force, and those that took too long (sent again next).</summary>
    void Settle(Dictionary<string, Project> projects)
    {
        foreach (var (site, (expect, sent)) in _pending.ToList())
        {
            string? now = projects.GetValueOrDefault(site)?.Id;
            if (now == expect || _clock - sent > Patience) _pending.Remove(site);
        }
    }

    /// <summary>Brings one building's ground to its project: shaped once placed, shaped again for a new size or height, kept once complete.</summary>
    void Follow(ModFrame frame, BuildingSnapshot building, Dictionary<string, Project> projects)
    {
        if (building.Complete || AreaSystem.Done.Contains(building.Id) || _pending.ContainsKey(building.Id)) return;

        var wanted = Wanted(building);
        if (projects.TryGetValue(building.Id, out var shaped))
        {
            if (!shaped.Fits(new Vector2(wanted.Width, wanted.Depth), wanted.Auto ? float.NaN : wanted.Target))
                Send(building.Id, null, () => terrain.Remove(shaped.Id));
            return;
        }

        if (!EarthworksMod.Settings.Shape) return;
        if (projects.Count >= MaxProjects)
        {
            Tell(frame, building.Id, $"Earthworks: at most {MaxProjects} projects a save; this one changes nothing.");
            return;
        }

        var levels = projects.Values.Where(p => p.Kind == ProjectKind.Leveling).ToList();
        var (project, shape) = Shapes.Make(wanted, new Ground(terrain), levels);
        if (shape.Patch is not { } patch)
        {
            string text = $"{Name(project)} not shaped: {shape.Refusal}. Dismantle it, or change its size.";
            Tell(frame, $"{building.Id}|{wanted.Width}|{wanted.Depth}", text);
            return;
        }

        Send(building.Id, patch.Id, () => terrain.Set(patch));
        Warn(frame, project, shape);
    }

    /// <summary>The project a building asks for: its place and turn, its area (clamped to its kind's limits) and its chosen height.</summary>
    static Project Wanted(BuildingSnapshot building)
    {
        string kind = Clearings.Kinds[building.Record];
        var size = AreaSystem.Clamp(kind, AreaSystem.Published.TryGetValue(building.Id, out var own) ? own : EarthworksMod.Settings.DefaultSize);
        bool auto = !AreaSystem.Heights.TryGetValue(building.Id, out float height);
        var at = new Vector2(building.Position.X, building.Position.Z);
        var type = kind == "Passage" ? ProjectKind.Passage : ProjectKind.Leveling;
        return new Project(building.Id, type, at, Project.AngleOf(building.Rotation), size.X, size.Y, auto ? 0 : height, auto);
    }

    void Send(string site, string? expect, Func<bool> send)
    {
        if (_pending.ContainsKey(site) || !send()) return;

        _pending[site] = (expect, _clock);
    }

    /// <summary>The original's warning for a cut or fill over 18 m.</summary>
    static void Warn(ModFrame frame, Project project, Shape shape)
    {
        if (shape.Cut <= 180 && shape.Fill <= 180) return;

        frame.Notify(string.Create(CultureInfo.InvariantCulture,
            $"{Name(project)}: cut up to {shape.Cut / 10:0.0} m, fill up to {shape.Fill / 10:0.0} m. Check the ground round it."));
    }

    void Tell(ModFrame frame, string key, string text)
    {
        if (_told.Add(key)) frame.Notify(text, error: true);
    }

    static string Name(Project project) => project.Kind == ProjectKind.Leveling ? "Leveling" : "Passage";

    /// <summary>The ground in force, through the mod's terrain reads.</summary>
    sealed class Ground(ModTerrain terrain) : Shapes.IGround
    {
        public float HeightAt(float x, float z) => terrain.HeightAt(x, z);

        public ushort[] Read(int column0, int row0, int columns, int rows) => terrain.ReadSamples(column0, row0, columns, rows);
    }
}
