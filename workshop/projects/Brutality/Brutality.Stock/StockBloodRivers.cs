using System.Numerics;
using Meitou.Data.World;
using System.Reflection;
using HarmonyLib;
using Meitou.Game.Rendering.Terrain;

namespace Meitou.Brutality;

/// <summary>
/// Brutality's wet blood on the ground (the "Blood rivers" and "Wet blood pools" settings): where a fight leaves several bodies' worth of pooled
/// blood in one place, a thin stream runs from it downhill and ends in a pool; while it runs it is a wet, glossy strip (<see cref="StockBloodRibbon"/>)
/// whose front creeps downhill, and behind it the terrain store's own decals (smears, drops, the end pool) stain the ground, so the trail stays
/// painted, ages with the other blood and is saved with it. With wet pools on, every pool of the terrain store is drawn as a glossy film instead of
/// its flat painted decal.
/// </summary>
internal sealed class StockBloodRivers
{
    /// <summary>
    /// The switch is on.
    /// </summary>
    public static bool Enabled { get; set; }

    /// <summary>
    /// The <c>wetpools</c> switch (Meitou, optional, off): the terrain's fresh blood pools are drawn wet, a glossy film over each that dries away as
    /// the pool ages (docs/game/blood-decals.md "Wet pools").
    /// </summary>
    public static bool WetPools { get; set; }

    /// <summary>
    /// How far from the camera's focus pools are drawn wet, in units.
    /// </summary>
    public const float WetReach = 500;

    /// <summary>
    /// How wet the film of a pool is once its life has run out (the store keeps it while it is drawn in view).
    /// </summary>
    public const float OldWet = 0.8f;

    /// <summary>
    /// The most pools drawn wet at once (the nearest).
    /// </summary>
    public const int MaxWetPools = 4096;

    /// <summary>
    /// The film's share of a pool's square: the decal's splash is irregular, and the film covers its solid middle.
    /// </summary>
    public const float WetShare = 0.62f;

    /// <summary>
    /// Points round a wet pool's rim.
    /// </summary>
    const int WetSides = 28;

    /// <summary>
    /// The side of the square patches of ground whose pools are added up, in units.
    /// </summary>
    public const float Patch = 30;

    /// <summary>
    /// The pooled blood a patch needs for a river: the sum of its pools' sizes (a pool grows to <see cref="TerrainDecalStore.PoolMax"/>, so about
    /// two full pools, a few bodies' worth).
    /// </summary>
    public const float Needed = 3;

    /// <summary>
    /// The length of one step of the downhill walk, in units.
    /// </summary>
    public const float Step = 2;

    /// <summary>
    /// The most steps a river takes (its longest, in units: this times <see cref="Step"/>).
    /// </summary>
    public const int MaxSteps = 90;

    /// <summary>
    /// The least fall of a step that still runs on; a river stops after <see cref="FlatSteps"/> steps in a row that fall less.
    /// </summary>
    public const float MinFall = 0.04f;

    /// <summary>
    /// The flat steps in a row that end a river in a pool.
    /// </summary>
    public const int FlatSteps = 3;

    /// <summary>
    /// How fast the stream's front runs downhill, in units a game second.
    /// </summary>
    public const float Speed = 2.5f;

    /// <summary>
    /// The size of each smear laid along the stream.
    /// </summary>
    public const float Width = 0.16f;

    /// <summary>
    /// The size of the drops that gather along the stream every few steps.
    /// </summary>
    public const float Drop = 0.08f;

    /// <summary>
    /// How far the stream wanders to either side of its path, in units.
    /// </summary>
    public const float Wander = 0.5f;

    /// <summary>
    /// The game seconds the pool at the end grows for once the stream arrives.
    /// </summary>
    public const float PoolSeconds = 20;

    /// <summary>
    /// The game seconds the stream stays wet once its end pool has grown, fading out as it dries (the stain under it stays).
    /// </summary>
    public const float DrySeconds = 45;

    /// <summary>
    /// The half width of the wet strip, in units, swelling and thinning along it.
    /// </summary>
    public const float StripHalfWidth = 0.42f;

    /// <summary>
    /// How far above the sampled ground the wet strip lies, in units (and the depth bias), so the drawn terrain does not show through it.
    /// </summary>
    public const float Lift = 0.03f;

    /// <summary>
    /// How far above the sampled ground a wet pool's film lies, in units: a pool is wider than a stream, and the drawn ground's relief rises more
    /// within it.
    /// </summary>
    public const float PoolLift = 0.03f;

    /// <summary>How far the films are drawn toward the eye (<c>uPull</c>): clear of the drawn ground and its relief, with no parallax.</summary>
    internal static float Pull => 0.3f + ReliefLift;

    /// <summary>
    /// How far a film must also lie over the sampled ground where the ground relief moves the drawn terrain up by its depth (<c>GroundRelief</c>,
    /// 2 units by default): below that its rocks and ridges showed through the blood as holes.
    /// </summary>
    static float ReliefLift => GroundRelief.Enabled && GroundRelief.DisplaceActive ? GroundRelief.Depth : 0;

    /// <summary>
    /// The texel size of a decal's texture (<c>TerrainDecalStore.Texels</c>, private), for a pool's size and reach.
    /// </summary>
    static readonly MethodInfo? texels = AccessTools.Method(typeof(TerrainDecalStore), "Texels");

    /// <summary>
    /// The most rivers running at once.
    /// </summary>
    public const int MaxRivers = 4;

    /// <summary>
    /// How far from the camera's focus pools are looked for, in units.
    /// </summary>
    public const float Reach = 400;

    /// <summary>
    /// The game seconds between looks for pooled blood.
    /// </summary>
    public const float ScanSeconds = 2;

    /// <summary>
    /// The game seconds a patch that started a river waits before it may start another (past the 99 s life of the pools that made it).
    /// </summary>
    public const float PatchRest = 120;

    /// <summary>
    /// A stream on its way: its path, its colour, how far its front has run and how many smears are laid, and how long its end pool has grown.
    /// </summary>
    sealed class River(long who, Vector2[] path, uint colour)
    {
        public readonly long Who = who;
        public readonly Vector2[] Path = path;
        public readonly uint Colour = colour;
        public readonly float Seed = (who & 1023) * 0.37f;
        public float Front;
        public int Laid;
        public float Pooled;
        public float Dried;
        public BloodRibbonVertex[] Strip = [];
    }

    /// <summary>
    /// The stream's sideways offset at path point <paramref name="i"/>: across the path, a slow wave of <see cref="Wander"/> (none at the source).
    /// </summary>
    static Vector2 Side(River r, int i)
    {
        if (i == 0) return Vector2.Zero;
        var along = r.Path[Math.Min(i, r.Path.Length - 1)] - r.Path[i - 1];
        if (along.LengthSquared() < 1e-6f) return Vector2.Zero;
        along = Vector2.Normalize(along);
        return new Vector2(-along.Y, along.X) * Wander * MathF.Sin(i * 0.55f + r.Seed) * MathF.Min(1, i / 4f);
    }

    readonly List<River> _rivers = [];
    readonly Dictionary<(int, int), double> _resting = [];
    double _clock, _nextScan;
    long _serial;

    /// <summary>
    /// The path a stream takes from <paramref name="from"/>: steepest descent on <paramref name="height"/> in <see cref="Step"/>-unit steps over 16
    /// directions, ending after <see cref="FlatSteps"/> steps in a row that fall less than <see cref="MinFall"/>, at the water (below
    /// <paramref name="water"/>), or after <see cref="MaxSteps"/>. Its points, the start first; only the start when nothing falls away from it.
    /// </summary>
    public static List<Vector2> Downhill(Vector2 from, Func<float, float, float> height, float water)
    {
        var path = new List<Vector2> { from };
        var at = from;
        float here = height(at.X, at.Y);
        int flat = 0;
        for (int i = 0; i < MaxSteps && here > water; i++)
        {
            var best = at;
            float lowest = float.PositiveInfinity;
            for (int k = 0; k < 16; k++)
            {
                float a = k * MathF.Tau / 16;
                var next = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * Step;
                float h = height(next.X, next.Y);
                if (float.IsFinite(h) && h < lowest) (best, lowest) = (next, h);
            }

            if (!(lowest < here)) break;   // a hollow: nowhere lower to go
            flat = here - lowest < MinFall ? flat + 1 : 0;
            if (flat >= FlatSteps || path.Count == 1 && flat > 0) break;   // levelled out, or nothing to run down from the start
            path.Add(best);
            (at, here) = (best, lowest);
        }

        return path;
    }

    /// <summary>
    /// Forgets every river (a new world).
    /// </summary>
    public void Clear()
    {
        _rivers.Clear();
        _resting.Clear();
        _clock = _nextScan = 0;
    }

    /// <summary>
    /// Once a frame, with the game seconds <paramref name="dt"/> since the last: every couple of seconds a patch near <paramref name="focus"/> with
    /// enough pooled blood starts a river, and each running river lays its stream on to its front and grows its end pool.
    /// </summary>
    public void Update(TerrainDecalStore store, Vector3 focus, float dt, Func<float, float, float> height, float water, Random random)
    {
        if (!Enabled)
        {
            if (_rivers.Count > 0) Clear();
            return;
        }

        if (dt <= 0) return;
        _clock += dt;
        if (_clock >= _nextScan)
        {
            _nextScan = _clock + ScanSeconds;
            Start(store, new Vector2(focus.X, focus.Z), height, water);
        }

        for (int i = _rivers.Count - 1; i >= 0; i--)
        {
            var r = _rivers[i];
            r.Front += Speed * dt;
            for (; r.Laid < r.Path.Length - 1 && (r.Laid + 1) * Step <= r.Front; r.Laid++)
            {
                // A slow wander side to side and a width that swells and thins, so the stream reads as running blood, not a ruled line; a drop
                // gathers now and then along it.
                var a = r.Path[r.Laid] + Side(r, r.Laid);
                var b = r.Path[r.Laid + 1] + Side(r, r.Laid + 1);
                var mid = (a + b) / 2;
                float width = Width * (1 + 0.45f * MathF.Sin(r.Laid * 1.3f + r.Seed * 2));
                store.Add(TerrainDecalType.Smear, new Vector3(mid.X, height(mid.X, mid.Y), mid.Y), b - a, width, r.Colour, TerrainDecalStore.NewLife, random);
                if (r.Laid % 4 == 3)
                    store.Add(TerrainDecalType.Pool, new Vector3(b.X, height(b.X, b.Y), b.Y), b - a, Drop * (0.6f + 0.8f * random.NextSingle()), r.Colour,
                        TerrainDecalStore.NewLife, random);
            }

            if (r.Laid < r.Path.Length - 1) continue;
            var end = r.Path[^1];
            if (r.Pooled < PoolSeconds)
                store.Bleed(r.Who, new Vector3(end.X, height(end.X, end.Y), end.Y), 1, dt, r.Colour, random);
            if (r.Pooled < PoolSeconds)
            {
                r.Pooled += dt;
                if (r.Pooled >= PoolSeconds) store.Stanch(r.Who);
                continue;
            }

            r.Dried += dt;
            if (r.Dried >= DrySeconds) _rivers.RemoveAt(i);
        }
    }

    /// <summary>
    /// The wet strips of the running rivers into <paramref name="strips"/> (emptied first): each river's path from its source to its front, two
    /// vertices a point a little above <paramref name="height"/>, the strip swelling and thinning, tapering to a point at the front and at the source,
    /// and fading as it dries. Nothing with the switch off.
    /// </summary>
    public void Strips(List<BloodRibbonStrip> strips, Func<float, float, float> height, TerrainDecalStore? store = null, Vector3 focus = default)
    {
        strips.Clear();
        if (WetPools && store is not null) Pools(strips, store, focus, height);
        if (!Enabled) return;

        foreach (var r in _rivers)
        {
            float wet = 1 - Math.Clamp(r.Dried / DrySeconds, 0, 1);
            int last = Math.Min(r.Path.Length - 1, (int)MathF.Floor(r.Front / Step));
            if (last < 1 || wet <= 0) continue;

            // The path up to the front, the last point part way along its step so the front creeps on smoothly.
            float tip = Math.Clamp(r.Front / Step - last, 0, 1);
            int points = last + (last < r.Path.Length - 1 ? 2 : 1);
            if (r.Strip.Length < points * 2) r.Strip = new BloodRibbonVertex[r.Path.Length * 2];
            float front = MathF.Min(r.Front, (r.Path.Length - 1) * Step);
            for (int i = 0; i < points; i++)
            {
                var at = i <= last ? r.Path[i] + Side(r, i) : Vector2.Lerp(r.Path[last] + Side(r, last), r.Path[last + 1] + Side(r, last + 1), tip);
                var prev = r.Path[Math.Max(0, Math.Min(i, r.Path.Length - 1) - 1)];
                var next = r.Path[Math.Min(r.Path.Length - 1, i + 1)];
                var flow = next - prev;
                flow = flow.LengthSquared() > 1e-6f ? Vector2.Normalize(flow) : Vector2.UnitY;
                var across = new Vector2(-flow.Y, flow.X);
                float along = i <= last ? i * Step : front;
                // Swelling and thinning; a point at the source and a rounded front.
                float half = StripHalfWidth * (1 + 0.35f * MathF.Sin(along * 0.9f + r.Seed)) * MathF.Min(1, along / 3)
                    * MathF.Min(1, MathF.Max(0.15f, (front - along) / 2.5f + 0.15f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var p = at + across * (half * side);
                    float y = height(p.X, p.Y) + Lift;
                    r.Strip[i * 2 + (side + 1) / 2] = new BloodRibbonVertex(new Vector3(p.X, y, p.Y), side, along, flow, wet);
                }
            }

            strips.Add(new BloodRibbonStrip(r.Strip, points * 2, Colour(r.Colour)));
        }
    }

    /// <summary>
    /// A wet film over each fresh pool near <paramref name="focus"/>, the nearest first: a disc of the pool's colour, solid in the middle and thin at
    /// its wavering rim, a little above <paramref name="height"/>; its wetness falls from 1 to 0 over the pool's last the pool's life seconds.
    /// Laid as one strip running from the middle to each rim point in turn.
    /// </summary>
    void Pools(List<BloodRibbonStrip> strips, TerrainDecalStore store, Vector3 focus, Func<float, float, float> height)
    {
        var centre = new Vector2(focus.X, focus.Z);
        var pools = PoolsNear(store, centre, WetReach, expired: true);
        pools.Sort((a, b) => Vector2.DistanceSquared(a.At, centre).CompareTo(Vector2.DistanceSquared(b.At, centre)));
        // Each pool its own film, the nearest first, every one of them up to the cap (the store's pools are not drawn, so a pool left out would be
        // gone: skipping those that seemed covered made pools come and go as the camera moved). Opaque, neighbours run together where they
        // overlap; one film grown over a cluster spread far past the blood and hid the footprints left beside it.
        var films = new List<(Vector2 At, float Radius, uint Colour, float Wet)>();
        foreach (var (at, _, colour, reach, life) in pools)
        {
            // The film takes the pool's place (the store's pool is not drawn): wet through its life, a little duller once it has run out and is only
            // kept because it is in view, as the game keeps the blood it has drawn.
            float wet = life > 0 ? 1 : OldWet;
            if (reach < 0.08f) continue;
            float radius = reach * WetShare;
            if (films.Count >= MaxWetPools) break;
            films.Add((at, radius, colour, wet));
        }

        // A pool lying within a bigger one of its colour is left out: two films there stacked into a darker patch with the smaller's rim showing.
        // Decided by the pools alone (not the camera), so a film does not come and go as the view moves.
        var grid = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < films.Count; i++)
        {
            var key = ((int)MathF.Floor(films[i].At.X / 4), (int)MathF.Floor(films[i].At.Y / 4));
            if (!grid.TryGetValue(key, out var cell)) grid[key] = cell = [];
            cell.Add(i);
        }
        bool Inside((Vector2 At, float Radius, uint Colour, float Wet) f)
        {
            int cx = (int)MathF.Floor(f.At.X / 4), cz = (int)MathF.Floor(f.At.Y / 4), span = 2;
            for (int x = cx - span; x <= cx + span; x++)
                for (int z = cz - span; z <= cz + span; z++)
                    if (grid.TryGetValue((x, z), out var cell))
                        foreach (int j in cell)
                        {
                            var g = films[j];
                            if (g.Radius > f.Radius && g.Colour == f.Colour && Vector2.Distance(g.At, f.At) + f.Radius <= g.Radius * 1.05f) return true;
                        }
            return false;
        }
        films = films.Where(f => !Inside(f)).ToList();

        foreach (var (at, radius, colour, wet) in films)
        {
            float seed = (at.X * 0.37f + at.Y * 0.71f) % 6.283f;
            // Concentric rings that follow the ground, so its bumps between the middle and the rim do not show through a flat fan.
            // Keep the full mesh close up. Distant films still replace their decal, with fewer terrain samples and strips.
            float distance2 = Vector2.DistanceSquared(at, centre);
            int rings = distance2 > 160 * 160 ? 1 : distance2 > 70 * 70 ? 2 : 4;
            int sides = rings == 4 ? WetSides : rings == 2 ? 18 : 12;
            BloodRibbonVertex[]? previous = null;
            float centreHeight = height(at.X, at.Y) + PoolLift;
            for (int k = 0; k < rings; k++)
            {
                var vertices = new BloodRibbonVertex[(sides + 1) * 2];
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * MathF.Tau / sides;
                    // A lobed rim, as a splash of blood spreads.
                    float rim = radius * (0.86f + 0.1f * MathF.Sin(a * 3 + seed) + 0.06f * MathF.Sin(a * 5 - seed * 2));
                    var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                    for (int edge = 0; edge < 2; edge++)
                    {
                        if (edge == 0 && previous is not null)
                        {
                            vertices[i * 2] = previous[i * 2 + 1];
                            continue;
                        }
                        float t = (k + edge) / (float)rings;
                        var p = at + dir * (rim * t);
                        vertices[i * 2 + edge] = new BloodRibbonVertex(new Vector3(p.X, t == 0 ? centreHeight : height(p.X, p.Y) + PoolLift, p.Y), t, a * radius, Vector2.Zero, wet);
                    }
                }

                previous = vertices;
                strips.Add(new BloodRibbonStrip(vertices, vertices.Length, Colour(colour)));
            }
        }
    }

    /// <summary>
    /// The pools whose centres lie within <paramref name="radius"/> of <paramref name="centre"/> (X/Z), each once though a pool over a cell border is
    /// stored in every cell it reaches (pools within 2 units count once): its centre, its size (as the store's Add and Bleed take it), its colour,
    /// the half extent of its square in units and the game seconds of life it has left (negative once run out while the cell keeps it: listed only
    /// with <paramref name="expired"/>).
    /// </summary>
    static readonly Dictionary<(TerrainDecalType, int), (int, int)> sizes = [];

    internal static List<(Vector2 At, float Size, uint Colour, float Reach, float Life)> PoolsNear(TerrainDecalStore store, Vector2 centre, float radius,
        bool expired = false)
    {
        var pools = new List<(Vector2, float, uint, float, float)>();
        if (texels is null) return pools;
        var seen = new HashSet<(int, int)>();
        float reach = radius + TerrainDecalCells.Size;
        var args = new object[1];
        for (float x = centre.X - reach; x <= centre.X + reach; x += TerrainDecalCells.Size)
            for (float z = centre.Y - reach; z <= centre.Y + reach; z += TerrainDecalCells.Size)
            {
                uint key = TerrainDecalCells.Key(x, z);
                var decals = store.In(key);
                if (decals.IsEmpty) continue;
                var (x0, z0) = TerrainDecalCells.Origin(key);
                foreach (var d in decals)
                {
                    float life = store.LifeLeft(d);
                    if (d.Type != TerrainDecalType.Pool || !expired && life <= 0) continue;
                    var at = new Vector2(x0 + d.LocalX / 1000f * TerrainDecalCells.Size, z0 + d.LocalZ / 1000f * TerrainDecalCells.Size);
                    if (Vector2.DistanceSquared(at, centre) > radius * radius || !seen.Add(((int)MathF.Round(at.X / 2), (int)MathF.Round(at.Y / 2))))
                        continue;
                    // The texture size depends on the decal's type and variant alone: asked once each.
                    if (!sizes.TryGetValue((d.Type, d.Variant), out var wh))
                    {
                        args[0] = d;
                        sizes[(d.Type, d.Variant)] = wh = ((int, int))texels.Invoke(store, args)!;
                    }
                    var (w, h) = wh;
                    if (w <= 0 || h <= 0) continue;
                    float size = d.HalfWidth / (w * 10f);
                    pools.Add((at, size, d.Colour, size * MathF.Min(w, h) * TerrainDecalCells.Size / 4096, life));
                }
            }

        return pools;
    }

    /// <summary>
    /// A decal colour (0xAABBGGRR) as 0..1 RGB.
    /// </summary>
    static Vector3 Colour(uint abgr) => new((abgr & 255) / 255f, (abgr >> 8 & 255) / 255f, (abgr >> 16 & 255) / 255f);

    /// <summary>
    /// Starts a river from each patch near <paramref name="focus"/> whose pools add up to <see cref="Needed"/>, at its biggest pool, while fewer
    /// than <see cref="MaxRivers"/> run and the patch is not resting.
    /// </summary>
    void Start(TerrainDecalStore store, Vector2 focus, Func<float, float, float> height, float water)
    {
        foreach (var key in _resting.Where(p => p.Value <= _clock).Select(p => p.Key).ToArray()) _resting.Remove(key);
        if (_rivers.Count >= MaxRivers) return;

        var patches = new Dictionary<(int, int), (float Sum, Vector2 At, float Biggest, uint Colour)>();
        foreach (var (at, size, colour, _, _) in PoolsNear(store, focus, Reach))
        {
            var key = ((int)MathF.Floor(at.X / Patch), (int)MathF.Floor(at.Y / Patch));
            var p = patches.GetValueOrDefault(key);
            p.Sum += size;
            if (size > p.Biggest) (p.At, p.Biggest, p.Colour) = (at, size, colour);
            patches[key] = p;
        }

        foreach (var (key, p) in patches.OrderByDescending(p => p.Value.Sum))
        {
            if (_rivers.Count >= MaxRivers) break;
            if (p.Sum < Needed || _resting.ContainsKey(key)) continue;
            _resting[key] = _clock + PatchRest;
            var path = Downhill(p.At, height, water);
            if (path.Count < 4) continue;   // flat ground: the blood stays in its pools
            _rivers.Add(new River(long.MinValue + ++_serial, [.. path], p.Colour | 0xFF000000));
        }
    }
}
