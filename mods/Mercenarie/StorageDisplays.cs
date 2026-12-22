using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Data.Ogre;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Game.Rendering.Objects;
using Meitou.Simulation;

namespace Meitou.Mercenarie;

// Publish immutable display descriptions. Only the render thread touches runtime
// placements. None of the decorations enter the ground item list or the save.
sealed class StorageDisplays
{
    const string Suffix = "-The Mercenarie - Meubles.mod";
    const string MeshRoot = "mods/Guild Escort Contracts/furniture/meshes/";
    sealed record Piece(string Key, string Record, string Material, Vector3 At, Quaternion Turn, string? Mesh, bool Vertical);
    volatile Piece[] _pieces = [];

    public void Capture(World world)
    {
        List<Piece>? next = null;
        foreach (var m in world.Machines.All)
        {
            if (m.Storage is not { Items.Count: > 0 } storage || !m.Data.Id.EndsWith(Suffix, StringComparison.Ordinal)
                || world.Buildings.Find(m.Site) is not { Complete: true, Destroyed: false } site) continue;

            string kind = m.Data.Id[..^Suffix.Length];
            string key = "ground:merc-display-" + m.Site;
            string? fill = kind switch
            {
                "1800" => "hopper_stone", "1810" => "hopper_iron", "1820" => "hopper_copper",
                "1860" => "materials_fill", "1870" => "plates_iron", "1880" => "plates_copper",
                _ => null
            };
            if (fill is not null)
            {
                int count = storage.Items.Sum(item => item.Quantity);
                int stage = fill.StartsWith("hopper", StringComparison.Ordinal) ? Math.Min(5, (count + 19) / 20) : Math.Min(30, (count + 1) / 2);
                if (stage > 0) (next ??= []).Add(new(key, storage.Items[0].Record, "", site.Position, site.Rotation,
                    MeshRoot + $"vss_{fill}_{stage}.mesh", false));
                continue;
            }

            int n = 0;
            foreach (var item in storage.Items)
            {
                if (n == 3) break;
                if (item.Type != FcsRecordType.Weapon) continue;
                Vector3? slot = kind switch
                {
                    "1000" => new(0, 1.4f + 1.76f * n, 0.72f),
                    "1700" => new(0, 2.5f + 3.25f * n, 1.6f),
                    "1730" => new((n - 1) * 3.5f, 8, 1.2f),
                    "1740" => new((n - 1) * 3.7f, 11, 1.1f),
                    "1750" => new((n - 1) * 4f, 11, 1.2f),
                    "1760" => new((n - 1) * 3f, 8, 1.2f),
                    "1770" => new((n - 1) * 4.5f, 8, 2),
                    _ => null
                };
                if (slot is null) break;
                (next ??= []).Add(new(key + "-" + n++, item.Record, item.MaterialId,
                    site.Position + Vector3.Transform(slot.Value, site.Rotation), site.Rotation, null, kind is not ("1000" or "1700")));
            }
        }
        var prior = _pieces;
        if (next is null) { if (prior.Length > 0) _pieces = []; }
        else if (!next.SequenceEqual(prior)) _pieces = next.ToArray();
    }

    static FieldInfo? s_host;
    static PropertyInfo? s_space;
    static MethodInfo? s_add, s_remove, s_bounds;
    static readonly WeakReference<object> LastSpace = new(null!);
    static Piece[] s_shown = [];

    public static void Install(ModContext context)
    {
        var sync = typeof(ModContext).Assembly.GetType("Meitou.Game.Host.WorldSync.GroundItemSync");
        if (sync is null) return;
        s_host = AccessTools.GetDeclaredFields(sync).FirstOrDefault(f => f.FieldType.FullName == "Meitou.Game.GameHost");
        if (s_host is null || (s_space = AccessTools.Property(s_host.FieldType, "ObjectSpace")) is null) return;
        s_add = AccessTools.Method(s_space.PropertyType, "AddRuntime");
        s_remove = AccessTools.Method(s_space.PropertyType, "RemoveRuntime");
        s_bounds = AccessTools.Method(sync, "BoundsOf");
        if (s_add is null || s_remove is null || s_bounds is null || AccessTools.Method(sync, "UpdateGroundItems") is not { } target) return;
        if (AccessTools.Method(typeof(MaterialResolver), nameof(MaterialResolver.Candidates)) is { } candidates)
            context.Harmony.Patch(candidates, postfix: new HarmonyMethod(typeof(StorageDisplays), nameof(FillTexture)));
        context.Harmony.Patch(target, postfix: new HarmonyMethod(typeof(StorageDisplays), nameof(Update)));
    }

#pragma warning disable IDE1006 // Harmony parameters.
    static void FillTexture(string meshFile, List<SurfaceMaterial> __result)
    {
        if (!meshFile.StartsWith(MeshRoot, StringComparison.Ordinal)) return;
        string file = meshFile[MeshRoot.Length..];
        string? texture = file switch
        {
            _ when file.StartsWith("vss_hopper_stone_", StringComparison.Ordinal) => "vss_hopper_stone_d.png",
            _ when file.StartsWith("vss_hopper_copper_", StringComparison.Ordinal) => "vss_hopper_copper_d.png",
            _ when file.StartsWith("vss_hopper_iron_", StringComparison.Ordinal) => "vss_hopper_iron_d.png",
            _ when file.StartsWith("vss_plates_", StringComparison.Ordinal) => "vss_plates_atlas.png",
            _ when file.StartsWith("vss_materials_fill_", StringComparison.Ordinal) => "tm_meubles_rack_d.png",
            _ => null
        };
        if (texture is not null)
            __result.Insert(0, new SurfaceMaterial { Description = "Mercenarie storage", Diffuse = "mods/Guild Escort Contracts/furniture/textures/" + texture });
    }

    static void Update(object __instance)
#pragma warning restore IDE1006
    {
        var pieces = GuildSystem.Running?.Displays._pieces ?? [];
        if (ReferenceEquals(pieces, s_shown)) return;
        if (s_space!.GetValue(s_host!.GetValue(__instance)) is not { } space) return;
        bool same = LastSpace.TryGetTarget(out var prior) && ReferenceEquals(space, prior);
        if (same)
            foreach (var old in s_shown)
                if (!pieces.Contains(old)) s_remove!.Invoke(space, [old.Key]);
        foreach (var p in pieces)
        {
            if (same && s_shown.Contains(p)) continue;
            var at = p.At;
            var turn = p.Turn;
            if (p.Mesh is null && s_bounds!.Invoke(__instance, [p.Record]) is OgreBounds box)
            {
                var size = box.Max - box.Min;
                var axis = size.X >= size.Y && size.X >= size.Z ? Vector3.UnitX : size.Y >= size.Z ? Vector3.UnitY : Vector3.UnitZ;
                var aim = p.Vertical ? Vector3.UnitY : Vector3.UnitX;
                if (axis != aim) turn *= Quaternion.CreateFromAxisAngle(Vector3.Cross(axis, aim), MathF.PI / 2);
                at -= Vector3.Transform((box.Min + box.Max) / 2, turn);
            }
            var placement = new BuildingPlacement(WorldLayout.ZoneOf(at.X, at.Z), p.Key, p.Record, at, turn, null, at.Y)
                { Key = p.Key, ItemMaterial = p.Material, ItemMesh = p.Mesh };
            s_add!.Invoke(space, [placement]);
        }
        s_shown = pieces;
        LastSpace.SetTarget(space);
    }
}
