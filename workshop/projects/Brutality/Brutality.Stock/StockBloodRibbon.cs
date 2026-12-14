using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Meitou.Game.Rendering.Gpu;
using Meitou.Game.Rendering.Sky;
using Meitou.Game.Rendering.Terrain;

namespace Meitou.Brutality;

/// <summary>
/// One vertex of a wet blood film (<see cref="StockBloodRibbon"/>): its world position, across the strip (-1 at one edge to 1 at the other; a
/// pool's rings run 0 at the middle to 1 at the rim) and the distance along it, the downhill direction (X/Z, zero for a still pool), and how wet it
/// still is (1 running, 0 dried away).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BloodRibbonVertex(Vector3 position, float across, float along, Vector2 flow, float wet)
{
    public const int Size = 32;
    public Vector3 Position = position;
    public float Across = across;
    public float Along = along;
    public Vector2 Flow = flow;
    public float Wet = wet;
}

/// <summary>One wet strip to draw: its vertices in strip order and its blood colour (0..1 RGB).</summary>
internal sealed record BloodRibbonStrip(BloodRibbonVertex[] Vertices, int Count, Vector3 Colour);

/// <summary>
/// Draws Brutality's wet blood (<see cref="StockBloodRivers"/>): the running streams and the films over the pools, in the open scene pass after
/// the terrain and its blood, before the characters. A thin film just above the drawn ground, lit as the world's objects (Meitou's
/// <c>kenshiLight</c>, taken from its atmosphere functions), kept in the blood's dark hue from every side, with the sun's glint, a faint rippled
/// reflection of the sky and an edge sheen; blended over the scene, colour only, depth tested and not written.
/// </summary>
internal sealed unsafe class StockBloodRibbon : IDisposable
{
    const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec2 aCoord;
        layout(location = 2) in vec2 aFlow;
        layout(location = 3) in float aWet;
        uniform mat4 uViewProjection;   // from the camera-relative world
        uniform vec3 uEye;
        uniform float uPull;   // how far the film is drawn toward the eye, along its ray: over the drawn ground's relief, without floating above it
        out vec3 vWorld;
        out vec2 vCoord;
        out vec2 vFlow;
        out float vWet;
        void main()
        {
            vWorld = aPos + uEye;
            vCoord = aCoord;
            vFlow = aFlow;
            vWet = aWet;
            float d = max(length(aPos), 1e-3);
            gl_Position = uViewProjection * vec4(aPos * max(0.25, 1.0 - uPull / d), 1.0);
        }
        """;

    const string FragmentBody = """
        in vec3 vWorld;
        in vec2 vCoord;
        in vec2 vFlow;
        in float vWet;
        out vec4 fragColour;
        uniform vec3 uEye;
        uniform vec3 uLightDir;
        uniform float uTime;
        uniform vec3 uBloodColour;
        uniform vec3 uSunColour;
        uniform vec3 uAmbientSky;
        uniform vec3 uAmbientGround;
        uniform float uReflect;   // the Blood pool reflections setting, 0..1
        void main()
        {
            float across = abs(vCoord.x);
            bool still = length(vFlow) < 1e-4;   // a pool: no flow
            float rim = still ? 0.96 : 0.78 + 0.18 * sin(vCoord.y * 1.9 + 1.3 * sin(vCoord.y * 0.7));
            float edge = still ? 1.0 - smoothstep(rim * 0.8, rim, across) : 1.0 - smoothstep(rim * 0.55, rim, across);
            float alpha = edge * clamp(vWet, 0.0, 1.0) * 0.92;
            // A pool ends at a clean edge, a little of the ground showing through.
            if (still) { if (edge < 0.5) discard; alpha = clamp(vWet, 0.0, 1.0) * 0.85; }
            if (alpha < 0.01) discard;

            vec2 flow = still ? vec2(0.0, 1.0) : normalize(vFlow);
            vec3 down = vec3(flow.x, 0.0, flow.y);
            vec3 side = vec3(-flow.y, 0.0, flow.x);
            // A stream's waves run down its length; a pool's shimmer lies in the world, so its rings' spokes do not show.
            float w1 = still ? cos(vWorld.x * 0.9 + vWorld.z * 0.4 - uTime * 1.2) : cos(vCoord.y * 2.6 - uTime * 3.4 + vCoord.x * 1.4);
            float w2 = still ? cos(vWorld.z * 1.3 - vWorld.x * 0.6 + uTime * 0.9) : cos(vCoord.y * 6.3 - uTime * 5.1 - vCoord.x * 2.7);
            vec3 n = still
                ? normalize(vec3(0.035 * w1 + 0.02 * cos(vWorld.x * 2.3 + vWorld.z * 1.7 + uTime * 0.7), 1.0, 0.03 * w2 + 0.02 * cos(vWorld.z * 2.9 - vWorld.x * 1.1 - uTime * 0.6)))
                : normalize(vec3(0.0, 1.0, 0.0) + side * (vCoord.x * 0.45) + down * (0.06 * w1 + 0.035 * w2) + side * (0.03 * w2));

            vec3 v = normalize(uEye - vWorld);
            // Thick blood is dark; its thin edge shows a little more of the colour.
            vec3 albedo = uBloodColour * (still ? mix(0.15, 0.24, across) : mix(0.15, 0.26, across));
            float gloss = 0.93;
            vec3 colour;
            if (uAtmoParams.x > 0.5)
            {
                vec3 nl = vec3(clamp(dot(n, uAtmoLight.xyz), 0.0, 1.0));
                // The film as seen from straight above it: no brighter than this from any side.
                vec3 above = kenshiLight(albedo, n, n, gloss, vWorld, nl);
                colour = kenshiLight(albedo, n, v, gloss, vWorld, nl);
                // Marked to the screen-space reflections with a specular colour of its own, as a metal would be (kenshiLight's GI word: red and
                // green in z, blue and bit 28 in w): a dielectric's 4 % left the pool all but unreflecting seen from above, as the reflection pass
                // weighs what it mirrors by this colour; the blood's tint brings the mirrored scene back stained red, as in a dark liquid.
                if ((giAlbedoOut.w & (63u << 10)) != 0u)
                {
                    vec3 spec = mix(vec3(0.04), clamp(uBloodColour * 1.6, 0.0, 1.0) * 0.75, uReflect);
                    uvec3 sb = uvec3(sqrt(clamp(spec, 0.0, 1.0)) * 255.0 + 0.5);
                    giAlbedoOut.z = (giAlbedoOut.z & 0xFFFFu) | (sb.r << 16) | (sb.g << 24);
                    giAlbedoOut.w = (giAlbedoOut.w & ~(255u << 20)) | (sb.b << 20) | 268435456u;
                }
                // The screen-space reflections read a duller film than the sun does: at a low view they mirrored the sunlit ground over the
                // whole pool, and it turned orange.
                uint glossBits = 63u << 10;
                if ((giAlbedoOut.w & glossBits) != 0u) giAlbedoOut.w = (giAlbedoOut.w & ~glossBits) | ((uint(mix(0.35, 0.95, uReflect) * 62.0 + 0.5) + 1u) << 10);
                // Kept in the blood's hue and no brighter than from above: at a low view the sky's sheen turned it orange or purple.
                float lum = dot(colour, vec3(0.299, 0.587, 0.114));
                vec3 hue = albedo / max(dot(albedo, vec3(0.299, 0.587, 0.114)), 1e-4);
                lum = min(lum, dot(above, vec3(0.299, 0.587, 0.114)) * 1.15);
                colour = hue * lum;
                // The sky mirrored in the film, bent by its ripples: faint looking down, stronger edge on, as on water.
                float sheen = pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 4.0);
                float fres = 0.03 + 0.97 * sheen * (1.0 - clamp(dot(n, v), 0.0, 1.0));
                // The sky mirrored as a dark liquid mirrors it: its own colour, darkened and stained by the red under it, so the pool reflects
                // without turning orange or purple.
                // Through a calmer normal than the shimmer's: the ripples' full slope broke the sky into bright bars at a low view.
                vec3 calm = normalize(mix(vec3(0.0, 1.0, 0.0), n, 0.35));
                vec3 mirrored = atmoIrradiance(reflect(-v, calm));
                mirrored = mix(mirrored, dot(mirrored, vec3(0.299, 0.587, 0.114)) * hue * 0.35, 0.45) * 0.6;
                colour += mirrored * fres * mix(0.15, 1.0, uReflect);
                // The sun's glint, white and sharp, sparkling on the ripples.
                vec3 hs = normalize(v + uAtmoLight.xyz);
                colour += uAtmoSunLight * pow(max(dot(n, hs), 0.0), 300.0) * 1.2 * atmoCloudShadow(vWorld) * step(0.0, uAtmoLight.y);
            }
            else
            {
                vec3 ambient = mix(uAmbientGround, uAmbientSky, 0.5 + 0.5 * n.y);
                vec3 l = normalize(uLightDir);
                vec3 h = normalize(l + v);
                colour = albedo * (ambient + max(dot(n, l), 0.0) * uSunColour) + uSunColour * pow(max(dot(n, h), 0.0), 80.0) * 0.6;
            }
            fragColour = vec4(atmoApply(colour, uEye, vWorld), alpha);
        }
        """;

    /// <summary>The "Blood pool reflections" setting, in percent.</summary>
    internal static Func<int> Reflection = static () => 60;

    readonly IGpuContext gpu;
    readonly LegacyProgram program;
    readonly UniformHandle reflectUniform, pullUniform;
    readonly UniformHandle viewProjection, eyeUniform, lightDir, time, bloodColour, sunColour, ambientSky, ambientGround;
    readonly VertexArrayBindings attributes;
    readonly Dictionary<AttachmentFormats, GpuPipeline> pipelines = [];

    /// <summary>
    /// Meitou's atmosphere shader functions (<c>AtmosphereShaders.Functions</c>, internal): the lighting, fog and sky the film is lit with.
    /// </summary>
    static string AtmosphereFunctions() =>
        AccessTools.TypeByName("Meitou.Game.Rendering.Sky.AtmosphereShaders")?.GetField("Functions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            ?.GetValue(null) as string ?? throw new MissingFieldException("AtmosphereShaders", "Functions");

    /// <summary>
    /// The fragment with Meitou's GI outputs (<c>GiResolveShaders.WithAlbedo</c>, internal): the film's own albedo and gloss where it draws, so the
    /// GI resolve lights the blood, not the sand under it (without them the pools came out orange-brown).
    /// </summary>
    static string WithAlbedo(string fragment) =>
        AccessTools.Method(AccessTools.TypeByName("Meitou.Game.Rendering.Gi.GiResolveShaders"), "WithAlbedo")?.Invoke(null, [fragment, false, false]) as string
            ?? fragment;

    public StockBloodRibbon(IGpuContext gpu)
    {
        this.gpu = gpu;
        gpu.EnsureFrame();
        program = LegacyProgram.Create(gpu, Vertex, WithAlbedo("#version 330 core\n" + AtmosphereFunctions() + FragmentBody), "Brutality wet blood");
        viewProjection = program.Uniform("uViewProjection"); eyeUniform = program.Uniform("uEye");
        lightDir = program.Uniform("uLightDir"); time = program.Uniform("uTime"); bloodColour = program.Uniform("uBloodColour");
        sunColour = program.Uniform("uSunColour"); ambientSky = program.Uniform("uAmbientSky"); ambientGround = program.Uniform("uAmbientGround");
        reflectUniform = program.Uniform("uReflect"); pullUniform = program.Uniform("uPull");
        const uint stride = BloodRibbonVertex.Size;
        attributes = new([new LegacyProgram.Attribute(default, InternalFormat.Rgb32F, stride, false), new LegacyProgram.Attribute(default, InternalFormat.Rg32F, stride, false),
            new LegacyProgram.Attribute(default, InternalFormat.Rg32F, stride, false), new LegacyProgram.Attribute(default, InternalFormat.R32F, stride, false)], default);
    }

    public void Dispose() => program.Dispose();

    /// <summary>
    /// Draws <paramref name="strips"/> in the open scene pass. <paramref name="relative"/> is the scene's view projection from the camera-relative
    /// world; <paramref name="seconds"/> the time the ripples run on.
    /// </summary>
    public void Draw(IReadOnlyList<BloodRibbonStrip> strips, Matrix4x4 relative, Vector3 eye, in WorldLighting light, float seconds)
    {
        if (strips.Count == 0) return;
        var targets = gpu.CurrentTargets();
        if (targets.Formats.Colour == InternalFormat.None) return;
        var cmd = gpu.BeginGuest("Brutality wet blood");
        var state = gpu.CurrentState() with
        {
            Cull = CullMode.None, DepthTest = targets.Formats.Depth != InternalFormat.None, DepthWrite = false,
            Blend = new BlendState(true, BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha),
            ColourMask = ColorMask.R | ColorMask.G | ColorMask.B,
        };
        if (!pipelines.TryGetValue(targets.Formats, out var pipeline))
            pipelines[targets.Formats] = pipeline = gpu.Pipelines.Get(state.Pipeline(program.Program, program.VertexLayout(attributes.Attributes),
                PrimitiveType.TriangleStrip, targets.Formats, "Brutality wet blood"));
        cmd.SetViewport(targets.Viewport); cmd.SetScissor(targets.Scissor);
        cmd.SetRaster(state.Cull, state.Front); cmd.SetDepth(state.DepthTest, state.DepthWrite, state.Compare);
        // A small bias keeps the film over the ground it lies a little above.
        cmd.SetDepthBias(true, -6, -4);
        cmd.BindPipeline(pipeline);
        program.ApplyGlobals();
        program.Set(viewProjection, relative); program.Set(eyeUniform, eye); program.Set(lightDir, light.SunDirection); program.Set(time, seconds);
        program.Set(sunColour, light.SunColour); program.Set(ambientSky, light.AmbientSky); program.Set(ambientGround, light.AmbientGround);
        program.Set(reflectUniform, Math.Clamp(Reflection(), 0, 100) / 100f);
        program.Set(pullUniform, StockBloodRivers.Pull);
        var bindings = new GpuBufferBinding[4];
        // The strips of one colour joined into one draw (a repeated vertex at each join makes degenerate triangles between them): a big fight's
        // hundreds of pools are a few draws, not one each.
        foreach (var group in strips.GroupBy(strip => strip.Colour))
        {
            var rows = new List<BloodRibbonVertex>();
            foreach (var strip in group)
            {
                int n = Math.Min(strip.Count, strip.Vertices.Length);
                if (n < 4) continue;
                if (rows.Count > 0)
                {
                    rows.Add(rows[^1]);
                    var first = strip.Vertices[0];
                    first.Position -= eye;
                    rows.Add(first);
                    if ((rows.Count & 1) != 0) rows.Add(first);   // keep each strip's winding even (culling is off, but the strip order stays)
                }
                for (int i = 0; i < n; i++)
                {
                    var v = strip.Vertices[i];
                    v.Position -= eye;   // relative to the eye
                    rows.Add(v);
                }
            }
            if (rows.Count < 4) continue;

            var buffer = gpu.Frame.WriteConstants(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(rows)), 16);
            bindings[0] = new(buffer.Handle, buffer.Offset); bindings[1] = new(buffer.Handle, buffer.Offset + 12);
            bindings[2] = new(buffer.Handle, buffer.Offset + 20); bindings[3] = new(buffer.Handle, buffer.Offset + 28);
            program.Set(bloodColour, group.Key);
            cmd.BindVertexBuffers(0, bindings); program.Flush(cmd); cmd.Draw((uint)rows.Count);
        }

        cmd.SetDepthBias(false, 0, 0);
        gpu.EndGuest(cmd);
    }
}
