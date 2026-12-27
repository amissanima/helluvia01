// Refined Crystalline / Quartz / Glacial / Prismatic Slash Shader (v2 - Soft Luminous Facets).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uFacetDensity;  // Crystal facet scale (default ~5.0)
float uShimmerSpeed;  // Specular glint sweep speed (default ~4.8)
float uShatter;       // 0..1 internal fracture brilliance
float uSeed;
float uAspect;        // Length / Width ratio

float3 uDarkColor;    // Deep obsidian crystal shadow
float3 uFacetColor;   // Primary crystal hue (amethyst / glacial cyan / prism)
float3 uSpecColor;    // Razor specular white-tinted highlight

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);

    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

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
    float aspect = clamp(uAspect, 1.2, 14.0);

    // 1. Элегантный, плавно сужающийся силуэт лезвия (без жёсткого овала!)
    float alongEnv = sin(u * 3.14159265);
    float lenFade = smoothstep(0.0, 0.14, u) * (1.0 - smoothstep(0.84, 1.0, u));
    float bladeWidth = pow(saturate(alongEnv), 0.85) * 0.78;
    if (bladeWidth <= 0.01)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Лёгкое органическое искажение границы кристальным шумом
    float nFlow = Noise(float2(u * aspect * 1.4 - t * 2.4 + uSeed, v * 2.2 + t * 0.9));
    float normR = av / max(0.04, bladeWidth * (0.85 + 0.30 * nFlow));
    if (normR >= 1.35)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Мягкая экспоненциальная оболочка (плавно тает в воздух без резкой кромки!)
    float softShell = exp(-normR * normR * 2.8) * lenFade;
    float coreBody = (1.0 - smoothstep(0.28, 0.96, normR)) * lenFade;
    float spineCore = exp(-pow(normR / 0.24, 2.0)) * lenFade;

    // 2. Вытянутые вдоль клинка кристаллические грани (не мелкая резкая сетка!)
    float dens = clamp(uFacetDensity * 0.65, 2.0, 9.0);
    float2 cellUv = float2(u * aspect * 0.38 - t * 0.55 + uSeed * 0.7, v * 1.15) * dens;
    float3 vor = CrystalCells(cellUv);
    float edgeDist = vor.y;
    float cellHash = vor.z;

    // Деликатные тонкие грани кристаллов внутри ядра (без белой паутины)
    float innerMask = smoothstep(0.95, 0.15, normR) * coreBody;
    float thinCrack = (1.0 - smoothstep(0.015, 0.065, edgeDist)) * innerMask * (0.28 + 0.42 * saturate(uShatter));

    // Перламутровый блик по отдельным граням
    float shimmer = 0.5 + 0.5 * sin(cellHash * 14.0 + u * 5.2 - t * uShimmerSpeed);
    float facetDepth = lerp(0.32, 0.92, pow(shimmer, 1.8));
    float microGlint = pow(shimmer, 7.0) * innerMask * 0.65;

    // 3. Благородная градация: глубокий обсидиан -> аметист -> раскалённая ось
    float3 bodyCol = lerp(uDarkColor, uFacetColor, saturate(facetDepth * coreBody + softShell * 0.45));
    float3 rgb = bodyCol * (softShell * 0.85 + coreBody * 0.75);
    rgb += uFacetColor * (thinCrack * 0.70 + spineCore * 0.55);
    rgb += uSpecColor * (spineCore * spineCore * (0.95 + 0.35 * saturate(uShatter)) + thinCrack * 0.32 + microGlint);

    float alpha = saturate(max(coreBody * 0.88, softShell * 0.72) + spineCore * 0.35) * op;
    return float4(saturate(rgb) * alpha, alpha);
}

technique ArcanePrismSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
