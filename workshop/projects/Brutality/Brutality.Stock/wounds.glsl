// Brutality's wound overlays (bruises, scars, blood runs) through Meitou's character surface hook (docs/modding.md "Character surface hooks").
// The overlay meshes lie over the skin's own triangles: their uv is a feathered disc of radius about 1 around the mark, their vertex colour the
// mark's pigment (rgb) and strength (a). Only the overlay parts Brutality marks (StockBruiseGeometry) run it.
float stainOf(vec2 uv)
{
    return 0.58 * sin(uv.x * 12.7 + uv.y * 8.8) + 0.42 * sin(uv.x * 8.0 - uv.y * 15.3 + sin(uv.y * 12.1));
}

void hookSurface(inout vec3 albedo, inout float gloss, inout float metal, inout float alpha, vec2 uv, vec4 meshColour, vec3 bind)
{
    float stain = stainOf(uv);
    float edge = length(uv) + 0.095 * stain;
    float feather = 1.0 - smoothstep(0.38, 1.05, edge);
    alpha = clamp(feather * meshColour.a * (0.86 + 0.14 * stain), 0.0, 1.0);
    albedo = 0.72 * meshColour.rgb * mix(0.74, 1.13, clamp(edge + stain * 0.14, 0.0, 1.0));
    gloss = 0.15;
    metal = 0.0;
}
