using System.Collections.Immutable;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace Meitou.Earthworks;

/// <summary>Sets an Earthworks building's area (width across its facing, depth along it, game units).</summary>
public sealed record SetAreaCommand(string Site, float Width, float Depth) : SimCommand, IPausedCommand;

/// <summary>Sets a Leveling's floor height (game units), or NaN for the automatic one (the ground at its centre).</summary>
public sealed record SetLevelCommand(string Site, float Height) : SimCommand, IPausedCommand;

/// <summary>
/// The world's Earthworks state, saved in the mod's sidecar and hashed, published for the host as immutable maps: each building's area, each
/// Leveling's chosen height, and the Levelings and Passages whose building was completed (their ground stays when the building goes). And the
/// shovel the original's engineers dig with, hung on the right hand of each character working an Earthworks site.
/// </summary>
sealed class AreaSystem : ITickSystem, IModSaveData, IStateHashed, IPausedCommandHandler
{
    /// <summary>The original's shovel mesh (its <c>assets</c> folder; found by bare name in the mods' folders).</summary>
    const string Shovel = "TerrainLabShovel7.mesh";

    const string ShovelKey = "dxseba.earthworks.shovel";

    /// <summary>The areas by building site id, sorted.</summary>
    readonly SortedDictionary<string, Vector2> _areas = new(StringComparer.Ordinal);

    /// <summary>The Levelings' chosen heights by site id (none: automatic).</summary>
    readonly SortedDictionary<string, float> _heights = new(StringComparer.Ordinal);

    /// <summary>The sites of Levelings and Passages completed while their ground was shaped.</summary>
    readonly SortedSet<string> _done = new(StringComparer.Ordinal);

    /// <summary>Characters the shovel was hung on, by slot.</summary>
    readonly HashSet<int> _digging = [];

    /// <summary>The areas as last published (host reads).</summary>
    public static volatile ImmutableDictionary<string, Vector2> Published = ImmutableDictionary<string, Vector2>.Empty;

    /// <summary>The Levelings' chosen heights as last published (host reads).</summary>
    public static volatile ImmutableDictionary<string, float> Heights = ImmutableDictionary<string, float>.Empty;

    /// <summary>The completed Levelings and Passages as last published (host reads).</summary>
    public static volatile ImmutableHashSet<string> Done = ImmutableHashSet<string>.Empty;

    public AreaSystem()
    {
        Published = ImmutableDictionary<string, Vector2>.Empty;
        Heights = ImmutableDictionary<string, float>.Empty;
        Done = ImmutableHashSet<string>.Empty;
    }

    public string Name => "dxseba.earthworks.areas";

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        bool changed = false;
        foreach (var command in commands)
        {
            changed |= command switch
            {
                SetAreaCommand set => SetArea(world, set),
                SetLevelCommand level => SetLevel(world, level),
                _ => false,
            };
        }

        if (changed) Publish();
    }

    bool SetArea(World world, SetAreaCommand set)
    {
        if (KindOf(world, set.Site) is not { } kind) return false;

        _areas[set.Site] = Clamp(kind, new Vector2(set.Width, set.Depth));
        return true;
    }

    bool SetLevel(World world, SetLevelCommand level)
    {
        if (KindOf(world, level.Site) != "Leveling") return false;

        if (float.IsNaN(level.Height)) _heights.Remove(level.Site);
        else _heights[level.Site] = Math.Clamp(level.Height, 0, Meitou.Data.World.WorldLayout.MaxHeight);
        return true;
    }

    static string? KindOf(World world, string site) =>
        world.Buildings.Find(site) is { } s && Clearings.Kinds.TryGetValue(s.Record, out var kind) ? kind : null;

    /// <summary>
    /// Within the original's planner limits: 144 to 1152 units a side (14.4 to 115.2 m); a Passage 72 to 1152 wide and 144 to 9216 long
    /// (the original's <c>TerrainLab_ProjectLimits</c>).
    /// </summary>
    public static Vector2 Clamp(string? kind, Vector2 size) => kind == "Passage"
        ? Vector2.Clamp(size, RoadLeast, RoadMost)
        : Vector2.Clamp(size, new(EarthworksSettings.Least), new(EarthworksSettings.Most));

    static readonly Vector2 RoadLeast = new(EarthworksSettings.RoadNarrowest, EarthworksSettings.Least);
    static readonly Vector2 RoadMost = new(EarthworksSettings.Most, EarthworksSettings.RoadLongest);

    public void SlowWorld(World world)
    {
        DropGone(world);
        FollowProjects(world);
        HangShovels(world);
    }

    /// <summary>Areas and heights of buildings no longer in the world are forgotten.</summary>
    void DropGone(World world)
    {
        var gone = _areas.Keys.Concat(_heights.Keys).Where(id => world.Buildings.Find(id) is null).Distinct().ToList();
        foreach (string id in gone)
        {
            _areas.Remove(id);
            _heights.Remove(id);
        }

        if (gone.Count > 0) Publish();
    }

    /// <summary>
    /// The shaped projects whose building is complete become lasting (the original makes the edit permanent on completion); a lasting project
    /// whose patch is no longer in force is forgotten.
    /// </summary>
    void FollowProjects(World world)
    {
        var sites = new HashSet<string>(StringComparer.Ordinal);
        bool changed = false;
        foreach (var patch in world.Terrain.Patches.All)
        {
            if (!patch.Id.StartsWith(PatchPrefix, StringComparison.Ordinal) || Project.Parse(patch.Id[PatchPrefix.Length..]) is not { } p) continue;

            sites.Add(p.Site);
            if (world.Buildings.Find(p.Site) is { Complete: true }) changed |= _done.Add(p.Site);
        }

        changed |= _done.RemoveWhere(site => !sites.Contains(site)) > 0;
        if (changed) Publish();
    }

    /// <summary>The prefix the engine gives this mod's patch ids (its id and a slash).</summary>
    const string PatchPrefix = "dxseba.earthworks/";

    /// <summary>The shovel on each character whose build task works an Earthworks site; off again when it stops.</summary>
    void HangShovels(World world)
    {
        var table = world.Characters;
        var previous = table.Previous;
        for (int slot = 0; slot < previous.Length; slot++)
        {
            var cold = table.Cold(slot);
            bool digging = cold is not null && EarthworksMod.Settings.Shovel && previous[slot].Task == (byte)CharacterTask.Build
                && cold.BuildSite is { } id && world.Buildings.Find(id) is { } site && Clearings.Kinds.ContainsKey(site.Record);
            if (digging && _digging.Add(slot))
                cold!.SetBoneMesh(new BoneMesh(ShovelKey, Shovel, "Bip01 R Hand", Vector3.Zero, Quaternion.Identity));
            else if (!digging && _digging.Remove(slot))
                cold?.RemoveBoneMesh(ShovelKey);
        }
    }

    void Publish()
    {
        Published = _areas.ToImmutableDictionary(StringComparer.Ordinal);
        Heights = _heights.ToImmutableDictionary(StringComparer.Ordinal);
        Done = _done.ToImmutableHashSet(StringComparer.Ordinal);
    }

    static void HashText(ref StateHasher h, string text)
    {
        h.Add(text.Length);
        foreach (char c in text) h.Add((int)c);
    }

    public void Hash(ref StateHasher h)
    {
        foreach (var (id, size) in _areas)
        {
            HashText(ref h, id);
            h.Add(size);
        }

        foreach (var (id, height) in _heights)
        {
            HashText(ref h, id);
            h.Add(height);
        }

        foreach (string id in _done) HashText(ref h, id);
    }

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(2);
        w.Write(_areas.Count);
        foreach (var (id, size) in _areas)
        {
            w.Write(id);
            w.Write(size.X);
            w.Write(size.Y);
        }

        w.Write(_heights.Count);
        foreach (var (id, height) in _heights)
        {
            w.Write(id);
            w.Write(height);
        }

        w.Write(_done.Count);
        foreach (string id in _done) w.Write(id);
    }

    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int version = r.ReadInt32();
        if (version is not (1 or 2)) return;

        _areas.Clear();
        _heights.Clear();
        _done.Clear();
        int count = r.ReadInt32();
        for (int i = 0; i < count; i++) _areas[r.ReadString()] = new Vector2(r.ReadSingle(), r.ReadSingle());
        if (version == 2) ReadProjects(r);

        Publish();
    }

    /// <summary>Version 2's heights and completed projects.</summary>
    void ReadProjects(BinaryReader r)
    {
        int heights = r.ReadInt32();
        for (int i = 0; i < heights; i++) _heights[r.ReadString()] = r.ReadSingle();

        int done = r.ReadInt32();
        for (int i = 0; i < done; i++) _done.Add(r.ReadString());
    }
}
