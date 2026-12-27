// Reusable Crystalline / Quartz / Glacial / Prismatic Faceted Slash Shader.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uFacetDensity;  // Crystal Voronoi/angular cell scale (default ~7.0)
float uShimmerSpeed;  // Specular glint sweep speed (default ~4.5)
float uShatter;       // 0..1 crack/shatter energy intensity
float uSeed;
float uAspect;        // Length / Width ratio

float3 uDarkColor;    // Deep obsidian / crystal shadow
float3 uFacetColor;   // Primary crystal hue (amethyst / glacial cyan / rainbow)
float3 uSpecColor;    // Razor specular white-tinted highlight

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

// Fast 2D crystal Voronoi returning (minDist, edgeDist, cellIdHash)
float3 CrystalCells(float2 p)
{
    float2 n = floor(p);
    float2 f = frac(p);
    float d1 = 8.0;
    float d2 = 8.0;
    float id = 0.0;

    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 g = float2((float)x, (float)y);
            float h = Hash21(n + g);
            float2 o = float2(h, Hash21(n + g + float2(17.3, 31.7)));
            float2 r = g + o - f;
            float d = dot(r, r);
            if (d < d1)
            {
                d2 = d1;
                d1 = d;
                id = h;
            }
            else if (d < d2)
            {
                d2 = d;
            }
        }
    }

    float edge = sqrt(d2) - sqrt(d1);
    return float3(sqrt(d1), edge, id);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float u = coords.x;
    float v = coords.y * 2.0 - 1.0;
    float av = abs(v);
    float aspect = clamp(uAspect, 1.2, 12.0);

    // Sharp crystalline diamond/blade silhouette
    float alongEnv = sin(u * 3.14159265);
    float bladeWidth = pow(saturate(alongEnv), 0.58) * 0.86;
    if (av > bladeWidth + 0.14)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 cellUv = float2(u * aspect * 0.55 + uSeed * 0.7, v * 0.85) * clamp(uFacetDensity, 2.5, 16.0);
    float3 vor = CrystalCells(cellUv);
    float edgeDist = vor.y;
    float cellHash = vor.z;

    // Jagged crystalline outer rim driven by facet hash
    float jaggedEdge = bladeWidth * (0.82 + 0.24 * cellHash);
    float bodyMask = 1.0 - smoothstep(jaggedEdge * 0.86, jaggedEdge + 0.03, av);
    float outerRim = exp(-abs(av - jaggedEdge) / 0.055) * saturate(alongEnv);

    // Internal glowing crystal fracture lines along Voronoi borders
    float crackLine = (1.0 - smoothstep(0.02, 0.11 + 0.08 * uShatter, edgeDist)) * bodyMask;

    // Animated prismatic facet glint sweeping across cells
    float glintWave = 0.5 + 0.5 * sin(cellHash * 18.0 + u * 6.5 - t * uShimmerSpeed);
    float facetShade = 0.35 + 0.65 * pow(glintWave, 2.2);
    float sharpSpec = pow(glintWave, 8.0) * bodyMask;

    // Dark obsidian outline for strong daytime visibility
    float darkOutline = smoothstep(jaggedEdge * 0.68, jaggedEdge * 0.94, av) * bodyMask;

    float3 facetRgb = lerp(uDarkColor, uFacetColor, facetShade);
    facetRgb = lerp(facetRgb, uDarkColor * 0.55, darkOutline * 0.75);
    facetRgb += uFacetColor * (outerRim * 0.95 + crackLine * (0.65 + 0.75 * uShatter));
    facetRgb += uSpecColor * (sharpSpec * 1.10 + crackLine * (0.45 + 0.65 * uShatter) + pow(outerRim, 2.4) * 0.85);

    float endFade = smoothstep(0.0, 0.05, u) * (1.0 - smoothstep(0.95, 1.0, u));
    float alpha = saturate(max(bodyMask * 0.94, outerRim * 0.88)) * endFade * op;
    return float4(saturate(facetRgb) * alpha, alpha);
}

technique ArcanePrismSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
