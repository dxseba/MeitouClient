using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.World;
using Meitou.Game.Rendering.Frame;
using Meitou.Game.Rendering.Gpu;
using Meitou.Game.Rendering.Sky;
using Meitou.Game.Rendering.Terrain;
using Meitou.Game.Host;
using Meitou.Modding;

namespace Meitou.Brutality;

/// <summary>
/// Hooks Brutality's wet blood (<see cref="StockBloodRivers"/>, <see cref="StockBloodRibbon"/>) into the stock host, leaving its files as they are:
/// <list type="bullet">
/// <item>after the host's blood update (<c>BloodDecals.UpdateBlood</c>): the rivers run on, and the films are laid for this frame;</item>
/// <item>before the characters are drawn (<c>WorldFrame.DrawSceneCharacters</c>): the films are drawn over the terrain and its blood;</item>
/// <item>while a terrain layer is painted (<c>TerrainDecalRenderer.DrawLayer</c>), with wet pools on: the store's pools are left out (the films
/// take their place) and the layers are painted again when the setting changes;</item>
/// <item>the painted layer's colours darkened by the Ground blood darkness setting;</item>
/// <item>while the store ages (<c>TerrainDecalStore.Age</c>), with wet pools on: the cells round the camera's focus keep their run-out pools, as the
/// painted cells in view keep theirs (the painted cells follow the eye, so tilting the camera let a pool in view go).</item>
/// </list>
/// </summary>
internal static class StockWetBlood
{
    /// <summary>The settings: streams of blood run downhill; pools are drawn wet.</summary>
    internal static Func<bool> Rivers = static () => false, Pools = static () => false, Shown = static () => true;

    /// <summary>How far round the camera's focus run-out pools are kept with the wet pools on, in units.</summary>
    const float KeptReach = 250;

    static readonly StockBloodRivers rivers = new();
    static readonly List<BloodRibbonStrip> strips = [];
    static readonly Random random = new(80421);
    static StockBloodRibbon? renderer;
    static bool rendererFailed;

    static FieldInfo? hostOfBlood, decalStore, hostGpu, hostCamera, hostSession, gpuTerrain, gpuDecals, terrainContext;
    static FieldInfo? spriteIndex, slots;
    static FieldInfo? frameEye, frameRotation, frameLight, frameTime;
    static PropertyInfo? sceneJittered;
    static long lastTick = -1;
    static Vector3 focus;
    static bool poolsHidden, hideAll;
    static uint[]? hiddenPools, savedPools;

    internal static void Install(ModContext context)
    {
        try
        {
            var host = AccessTools.TypeByName("Meitou.Game.GameHost") ?? throw new TypeLoadException("GameHost");
            var blood = AccessTools.TypeByName("Meitou.Game.Effects.BloodDecals") ?? throw new TypeLoadException("BloodDecals");
            var frame = AccessTools.TypeByName("Meitou.Game.Rendering.Frame.WorldFrame") ?? throw new TypeLoadException("WorldFrame");
            hostOfBlood = AccessTools.GetDeclaredFields(blood).FirstOrDefault(f => f.FieldType == host) ?? throw new MissingFieldException("BloodDecals", "host");
            decalStore = Need(blood, "DecalStore");
            hostGpu = Need(host, "Gpu");
            hostCamera = Need(host, "Camera");
            hostSession = Need(host, "Session");
            gpuTerrain = Need(hostGpu.FieldType, "Terrain");
            gpuDecals = Need(hostGpu.FieldType, "Decals");
            terrainContext = Need(typeof(TerrainRenderer), "_gpu");
            spriteIndex = Need(typeof(TerrainDecalRenderer), "_spriteIndex");
            slots = Need(typeof(TerrainDecalRenderer), "_slots");

            var characters = AccessTools.Method(frame, "DrawSceneCharacters") ?? throw new MissingMethodException("WorldFrame", "DrawSceneCharacters");
            var state = characters.GetParameters()[0].ParameterType.GetElementType()!;
            var scene = characters.GetParameters()[1].ParameterType.GetElementType()!;
            frameEye = Need(state, "Eye");
            frameRotation = Need(state, "RelativeRotation");
            frameLight = Need(state, "Light");
            frameTime = Need(state, "Time");
            sceneJittered = AccessTools.Property(scene, "Jittered") ?? throw new MissingMemberException(scene.Name, "Jittered");

            context.Harmony.Patch(AccessTools.Method(blood, "UpdateBlood"), postfix: new(typeof(StockWetBlood), nameof(AfterBlood)));
            context.Harmony.Patch(AccessTools.Method(blood, "BloodForNewWorld"), postfix: new(typeof(StockWetBlood), nameof(NewWorld)));
            context.Harmony.Patch(characters, prefix: new(typeof(StockWetBlood), nameof(BeforeCharacters)));
            context.Harmony.Patch(AccessTools.Method(typeof(TerrainDecalRenderer), "DrawLayer"),
                prefix: new(typeof(StockWetBlood), nameof(BeforeLayer)), postfix: new(typeof(StockWetBlood), nameof(AfterLayer)));
            context.Harmony.Patch(AccessTools.Method(typeof(TerrainDecalRenderer), "DrawChangedLayers"), prefix: new(typeof(StockWetBlood), nameof(BeforeLayers)));
            context.Harmony.Patch(AccessTools.Method(typeof(TerrainDecalRenderer), "DrawLayer"), transpiler: new(typeof(StockWetBlood), nameof(ShadeLayer)));
            context.Harmony.Patch(AccessTools.Method(typeof(TerrainDecalStore), nameof(TerrainDecalStore.Age)), prefix: new(typeof(StockWetBlood), nameof(BeforeAge)));
            foreach (var name in new[] { nameof(TerrainDecalStore.Add), nameof(TerrainDecalStore.Bleed) })
                context.Harmony.Patch(AccessTools.Method(typeof(TerrainDecalStore), name, name == nameof(TerrainDecalStore.Bleed)
                    ? [typeof(long), typeof(Vector3), typeof(float), typeof(float), typeof(uint), typeof(Random)]
                    : [typeof(TerrainDecalType), typeof(Vector3), typeof(Vector2), typeof(float), typeof(uint), typeof(float), typeof(Random)]),
                    prefix: new(typeof(StockWetBlood), nameof(OnGround)));
            context.Log("Brutality wet blood initialized");
        }
        catch (Exception error)
        {
            context.Log($"Brutality wet blood unavailable: {error.GetBaseException().Message}");
        }
    }

    static FieldInfo Need(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);

    static void AfterBlood(object __instance)
    {
        try
        {
            StockBloodRivers.Enabled = Rivers();
            StockBloodRivers.WetPools = Pools() && Shown();
            hideAll = !Shown();
            var host = hostOfBlood!.GetValue(__instance);
            var gpu = host is null ? null : hostGpu!.GetValue(host);
            if (gpu is null || gpuTerrain!.GetValue(gpu) is not TerrainRenderer terrain || decalStore!.GetValue(__instance) is not TerrainDecalStore store)
            {
                strips.Clear();
                return;
            }

            if (hostCamera!.GetValue(host) is WorldCamera camera) focus = camera.Target;
            float dt = 0;
            if (hostSession!.GetValue(host) is WorldSession { World: { } world })
            {
                if (lastTick >= 0 && world.Tick > lastTick) dt = (world.Tick - lastTick) * world.TickSeconds;
                lastTick = world.Tick;
            }

            Func<float, float, float> height = terrain.HeightAt;
            ground = height;
            if (dt > 0) rivers.Update(store, focus, dt, height, WorldWater.Height, random);
            rivers.Strips(strips, height, store, focus);
        }
        catch (Exception error)
        {
            strips.Clear();
            Log(error);
        }
    }

    /// <summary>How far under the terrain blood may land and still be the terrain's, in units (a cave or a dug-in interior lies deeper).</summary>
    const float Underground = 3;

    static Func<float, float, float>? ground;

    /// <summary>
    /// Blood landing well under the terrain (a floor inside a rock, a cave) is not the terrain's: the host's surface decals draw it there, while the
    /// terrain store laid it on the slope above (krackatit's interior, Discord). The store is not given it.
    /// </summary>
    static bool OnGround(Vector3 at)
    {
        try { return ground is null || at.Y >= ground(at.X, at.Z) - Underground; }
        catch { return true; }
    }

    static void NewWorld()
    {
        rivers.Clear();
        strips.Clear();
        lastTick = -1;
    }

    static void BeforeCharacters(object[] __args)
    {
        if (strips.Count == 0 || rendererFailed) return;
        try
        {
            object f = __args[0], s = __args[1];
            if (renderer is null)
            {
                // The host's GPU context, through the terrain renderer every world frame has.
                var gpuObject = AccessTools.Field(f.GetType(), "Gpu")?.GetValue(f);
                if (gpuObject is null || gpuTerrain!.GetValue(gpuObject) is not TerrainRenderer terrain
                    || terrainContext!.GetValue(terrain) is not IGpuContext context) return;
                renderer = new StockBloodRibbon(context);
            }

            var eye = (Vector3)frameEye!.GetValue(f)!;
            var relative = (Matrix4x4)frameRotation!.GetValue(f)! * (Matrix4x4)sceneJittered!.GetValue(s)!;
            var light = (WorldLighting)frameLight!.GetValue(f)!;
            // The host's world time is in days of 600 seconds (WorldFrame.SecondsPerTimeUnit).
            float seconds = (float)((float)frameTime!.GetValue(f)! * 600.0 % 3600);
            renderer.Draw(strips, relative, eye, light, seconds);
        }
        catch (Exception error)
        {
            rendererFailed = true;
            Log(error);
        }
    }

    /// <summary>Pools shown or hidden: every painted layer is drawn again.</summary>
    static void BeforeLayers(TerrainDecalRenderer __instance)
    {
        bool hide = StockBloodRivers.WetPools || hideAll;
        float wanted = 1 - Math.Clamp(Darkness(), 0, 90) / 100f;
        if (hide == poolsHidden && wanted == shade) return;
        poolsHidden = hide;
        shade = wanted;
        if (slots!.GetValue(__instance) is (uint Key, int Version, int Rewrite, int Appended)[] table)
            for (int i = 0; i < table.Length; i++) table[i].Version = 0;
    }

    /// <summary>The store's pools left out of the painted layer (their sprites read as unknown), the films drawn in their place.</summary>
    static void BeforeLayer(TerrainDecalRenderer __instance)
    {
        if (!(StockBloodRivers.WetPools || hideAll) || spriteIndex!.GetValue(__instance) is not uint[][] indices) return;
        int pool = (int)TerrainDecalType.Pool;
        if (pool >= indices.Length) return;
        savedPools = indices[pool];
        if (hiddenPools is null || hiddenPools.Length != savedPools.Length) hiddenPools = Enumerable.Repeat(uint.MaxValue, savedPools.Length).ToArray();
        indices[pool] = hiddenPools;
    }

    static void AfterLayer(TerrainDecalRenderer __instance)
    {
        if (savedPools is null || spriteIndex!.GetValue(__instance) is not uint[][] indices) return;
        indices[(int)TerrainDecalType.Pool] = savedPools;
        savedPools = null;
    }

    /// <summary>How much darker the painted ground blood is drawn, in percent (the "Ground blood darkness" setting).</summary>
    internal static Func<int> Darkness = static () => 0;

    static float shade = 1;

    /// <summary>
    /// The painted layer reads each decal's colour through <see cref="Shaded"/>: the ground's blood (splashes, smears, drops, prints) darkened by
    /// the setting, the same for every decal however it was laid, and for those already saved.
    /// </summary>
    static IEnumerable<CodeInstruction> ShadeLayer(IEnumerable<CodeInstruction> instructions)
    {
        var colour = AccessTools.PropertyGetter(typeof(TerrainDecal), nameof(TerrainDecal.Colour));
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.Calls(colour)) yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(StockWetBlood), nameof(Shaded)));
        }
    }

    static uint Shaded(uint abgr)
    {
        if (shade >= 0.999f) return abgr;
        uint Part(int shift) => (uint)((abgr >> shift & 0xFF) * shade) << shift;
        return (abgr & 0xFF000000) | Part(16) | Part(8) | Part(0);
    }

    static void BeforeAge(ref Func<uint, bool> drawn)
    {
        if (!StockBloodRivers.WetPools) return;
        var kept = new HashSet<uint>();
        float step = TerrainDecalCells.Size;
        for (float x = focus.X - KeptReach; x <= focus.X + KeptReach + step; x += step)
            for (float z = focus.Z - KeptReach; z <= focus.Z + KeptReach + step; z += step)
                kept.Add(TerrainDecalCells.Key(x, z));
        var inner = drawn;
        drawn = key => inner(key) || kept.Contains(key);
    }

    static int logged;

    static void Log(Exception error)
    {
        if (logged++ < 3) Console.Error.WriteLine($"Brutality wet blood: {error}");
    }
}
