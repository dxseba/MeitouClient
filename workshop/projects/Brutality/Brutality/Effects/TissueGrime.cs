namespace Meitou.Brutality.Effects;

/// <summary>
/// Blood and grime over exposed insides: smeared fresh blood, dark clots, wet dark patches and fine spatter, from a 3D value noise in the
/// mesh's own space (so it stays put on the tissue as it moves). Shared by the character tissue shader and the bowel pass.
/// </summary>
internal static class TissueGrime
{
    /// <summary>GLSL: <c>brutalityGrime(inout vec3 albedo, inout float gloss, vec3 p, float amount, float cut)</c>. <c>p</c> is in metres,
    /// <c>amount</c> 0..1, <c>cut</c> 1 on a section face (more pooled blood) and 0 on an organ's surface.</summary>
    internal const string Functions = """

        float brutalityGrimeHash(vec3 p)
        {
            p = fract(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return fract((p.x + p.y) * p.z);
        }

        float brutalityGrimeNoise(vec3 p)
        {
            vec3 i = floor(p);
            vec3 w = fract(p);
            w = w * w * (3.0 - 2.0 * w);
            float a = mix(mix(brutalityGrimeHash(i), brutalityGrimeHash(i + vec3(1, 0, 0)), w.x),
                          mix(brutalityGrimeHash(i + vec3(0, 1, 0)), brutalityGrimeHash(i + vec3(1, 1, 0)), w.x), w.y);
            float b = mix(mix(brutalityGrimeHash(i + vec3(0, 0, 1)), brutalityGrimeHash(i + vec3(1, 0, 1)), w.x),
                          mix(brutalityGrimeHash(i + vec3(0, 1, 1)), brutalityGrimeHash(i + vec3(1)), w.x), w.y);
            return mix(a, b, w.z);
        }

        // Each octave on a turned lattice, so the value noise's cube grid never lines up into squares.
        const mat3 brutalityGrimeTurn = mat3(0.00, 0.80, 0.60, -0.80, 0.36, -0.48, -0.60, -0.48, 0.64);

        float brutalityGrimeFbm(vec3 p)
        {
            p = brutalityGrimeTurn * p;
            float a = brutalityGrimeNoise(p);
            p = brutalityGrimeTurn * p * 2.03 + 7.1;
            float b = brutalityGrimeNoise(p);
            p = brutalityGrimeTurn * p * 2.11 + 3.3;
            float c = brutalityGrimeNoise(p);
            p = brutalityGrimeTurn * p * 1.97 + 9.4;
            return 0.47 * a + 0.28 * b + 0.16 * c + 0.09 * brutalityGrimeNoise(p);
        }

        void brutalityGrime(inout vec3 albedo, inout float gloss, vec3 p, float amount, float cut)
        {
            if (amount <= 0.0) return;
            // The tissue's own hue, deepened: red tissue bleeds dark red, a hiver's green tissue its own fluid.
            vec3 hue = albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 1e-3);
            vec3 blood = hue * hue * 0.19;

            // Wet dark patches: broad, soft, glossy.
            float patches = smoothstep(0.3, 0.7, brutalityGrimeFbm(p * 7.0 + 11.0)) * amount;
            albedo *= 1.0 - 0.28 * patches;
            gloss = mix(gloss, 0.62, 0.5 * patches);

            // Smeared fresh blood, heavier on the cut face where it pools.
            float smearField = brutalityGrimeFbm(p * vec3(16.0, 10.0, 16.0) + 3.7);
            float smear = max(smoothstep(mix(0.45, 0.36, cut), mix(0.62, 0.6, cut), smearField), 0.35 * cut) * amount;
            albedo = mix(albedo, blood * 1.7, 0.85 * smear);
            gloss = mix(gloss, 0.8, smear);

            // Clots: darker, matte lumps gathered inside the smears.
            float lumps = smoothstep(0.55, 0.78, brutalityGrimeFbm(p * 22.0 + 5.3));
            float clot = lumps * smoothstep(0.4, 0.6, smearField) * amount;
            albedo = mix(albedo, blood * 0.6, 0.75 * clot);
            gloss = mix(gloss, 0.14, clot);

            // Fine spatter.
            float spatter = smoothstep(0.8, 0.92, brutalityGrimeNoise(brutalityGrimeTurn * p * 55.0 + 17.0)) * amount * (0.75 + 0.25 * cut);
            albedo = mix(albedo, blood, 0.7 * spatter);
        }

        """;
}
