using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Brutality.Effects;
using Meitou.Data.Particles;
using Meitou.Data.World;
using Meitou.Game.Rendering.Particles;
using Meitou.Game.Rendering.Terrain;

namespace Meitou.Brutality;

/// <summary>
/// Blood spurting from the stumps of a severed limb and of a body cut in two, as the host's neck spurts after a decapitation
/// (<c>Decapitation.Spurt</c>: pulses of its <c>HackBlood-system</c> spray out of the neck, each weaker than the one before, each splashing the
/// ground out along it): the same spray, out of each cut surface along its normal (followed as the part moves), with fewer and weaker pulses for a
/// limb, and a small pool under each splash.
/// </summary>
internal static class StockStumpSpurts
{
    const string Spray = "HackBlood-system";
    const float Gap = .35f, Reach = 18;

    sealed class Spurt
    {
        public required Func<int, CutFluidContact?> Follow;
        public required int Half;
        public required Vector3? Recolour;
        public required uint Colour;
        public required int Pulses;
        public required float Strength;
        public double Next = double.NaN;
        public int Left;
        public EffectUnit? Emitting;
        public Vector3 Jitter, At, Along = Vector3.UnitY;
    }

    /// <summary>The "Stump blood spurts" setting.</summary>
    internal static Func<bool> Enabled = static () => true;

    static readonly List<Spurt> spurts = [];
    static readonly Random random = new(41771);
    static FieldInfo? particlesField;

    /// <summary>
    /// Starts both stumps of a cut spurting: <paramref name="follow"/>(0) the body's, (1) the severed part's. A limb: 4 pulses at 70 %; a body
    /// cut in two: the neck's 6 at 85 %.
    /// </summary>
    internal static void Start(Func<int, CutFluidContact?> follow, uint bloodRgb, bool limb)
    {
        if (!Enabled()) return;
        if (spurts.Count > 48) spurts.RemoveRange(0, spurts.Count - 48);
        uint rgb = bloodRgb & 0xFFFFFF;
        var recolour = rgb == 0x800000 ? (Vector3?)null : new Vector3(rgb >> 16 & 0xFF, rgb >> 8 & 0xFF, rgb & 0xFF) / 0x80;
        uint abgr = 0xFF000000 | (rgb >> 16 & 0xFF) | (rgb & 0xFF00) | (rgb & 0xFF) << 16;
        for (int half = 0; half < 2; half++)
        {
            int pulses = limb ? 4 : 6;
            spurts.Add(new Spurt { Follow = follow, Half = half, Recolour = recolour, Colour = abgr, Pulses = pulses, Left = pulses,
                Strength = (limb ? .7f : .85f) * (half == 0 ? 1 : .75f) });
        }
    }

    internal static void Clear() => spurts.Clear();

    /// <summary>Once a frame at the shown game time <paramref name="now"/>: follows each stump and fires the pulses due.</summary>
    internal static void Advance(object gpu, TerrainRenderer terrain, TerrainDecalStore? store, double now)
    {
        if (spurts.Count == 0) return;
        particlesField ??= AccessTools.Field(gpu.GetType(), "Particles");
        var particles = particlesField?.GetValue(gpu) as ParticleRenderer;
        for (int i = spurts.Count - 1; i >= 0; i--)
        {
            var s = spurts[i];
            if (double.IsNaN(s.Next)) s.Next = now;
            if (s.Follow(s.Half) is { } contact && Finite(contact.Position) && contact.Normal.LengthSquared() > 1e-6f)
                (s.At, s.Along) = (contact.Position, Vector3.Normalize(contact.Normal));
            else if (s.Left == s.Pulses) { spurts.RemoveAt(i); continue; }   // never placed

            if (s.Left > 0 && now >= s.Next)
            {
                Pulse(s, particles, terrain, store);
                s.Next += Gap;
                s.Left--;
            }
            else if (s.Emitting is { Stopped: false } unit)
                particles?.MoveBurst(unit, s.At, Turn(Vector3.UnitZ, Direction(s)));
            if (s.Left <= 0 && (s.Emitting is null or { Stopped: true } || now >= s.Next)) spurts.RemoveAt(i);
            if (now - s.Next > 5) spurts.Remove(s);   // a long pause or a new world
        }
    }

    static Vector3 Direction(Spurt s) => Vector3.Normalize(s.Along + s.Jitter + new Vector3(0, .3f, 0));

    static void Pulse(Spurt s, ParticleRenderer? particles, TerrainRenderer terrain, TerrainDecalStore? store)
    {
        float strength = s.Strength * s.Left / s.Pulses;
        s.Jitter = new Vector3(random.NextSingle() - .5f, random.NextSingle() * .5f, random.NextSingle() - .5f) * .6f;
        var dir = Direction(s);
        s.Emitting = particles is null ? null : Burst(particles, Spray, s.At, Turn(Vector3.UnitZ, dir), .15f + .25f * strength, .8f + .6f * strength, 1.5f, s.Recolour);
        if (store is null) return;

        // The splash out along the spray, nearer for a weaker pulse, and a small pool under it.
        var flat = new Vector2(dir.X, dir.Z);
        if (flat.LengthSquared() < 1e-6f) { float a = random.NextSingle() * MathF.Tau; flat = new(MathF.Cos(a), MathF.Sin(a)); }
        flat = Vector2.Normalize(flat);
        float far = Reach * .6f * strength * (.5f + random.NextSingle() * .5f);
        var at = s.At + new Vector3(flat.X, 0, flat.Y) * far;
        at.Y = terrain.HeightAt(at.X, at.Z);
        if (s.At.Y - at.Y > 6) return;   // a stump high up (a roof, a cliff): no ground under the spray
        store.Add(TerrainDecalType.Splash, at, flat, .15f + .25f * strength, s.Colour, TerrainDecalStore.NewLife, random);
        store.Add(TerrainDecalType.Pool, at, flat, .1f + .2f * strength, s.Colour, TerrainDecalStore.NewLife, random);
    }

    static MethodInfo? burst;
    static bool burstFound;

    /// <summary>
    /// The host's <c>ParticleRenderer.Burst</c>, called by reflection: its parameters changed between Meitou nightlies (0.22.2-nightly.20261121
    /// added <c>scatters</c>), and a direct call bound to one of them failed on the others with a MissingMethodException at the first spurt.
    /// The trailing parameters past the recolour take their defaults.
    /// </summary>
    /// <summary>Looks the host's Burst up once at start-up and logs which one was found (or that the spurts are off).</summary>
    internal static void Install(Meitou.Modding.ModContext context)
    {
        Resolve();
        context.Log(burst is null ? "Brutality stump spurts unavailable: no ParticleRenderer.Burst this mod can call"
            : $"Brutality stump spurts initialized (Burst with {burst.GetParameters().Length} parameters)");
    }

    static void Resolve()
    {
        if (burstFound) return;
        burstFound = true;
        burst = typeof(ParticleRenderer).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name == "Burst" && m.GetParameters() is { Length: >= 7 } p && p[0].ParameterType == typeof(string)
                && p[6].ParameterType == typeof(Vector3?) && p.Skip(7).All(q => q.HasDefaultValue))
            .OrderBy(m => m.GetParameters().Length).FirstOrDefault();
    }

    static EffectUnit? Burst(ParticleRenderer particles, string system, Vector3 at, Quaternion turn, float seconds, float size, float life, Vector3? recolour)
    {
        Resolve();
        if (burst is null) return null;
        var parameters = burst.GetParameters();
        var args = new object?[parameters.Length];
        args[0] = system; args[1] = at; args[2] = turn; args[3] = seconds; args[4] = size; args[5] = life; args[6] = recolour;
        for (int i = 7; i < args.Length; i++) args[i] = parameters[i].DefaultValue;
        return burst.Invoke(particles, args) as EffectUnit;
    }

    static Quaternion Turn(Vector3 from, Vector3 to)
    {
        float d = Vector3.Dot(from, to);
        if (d > .9999f) return Quaternion.Identity;
        if (d < -.9999f) return Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        var axis = Vector3.Normalize(Vector3.Cross(from, to));
        return Quaternion.CreateFromAxisAngle(axis, MathF.Acos(Math.Clamp(d, -1, 1)));
    }

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
