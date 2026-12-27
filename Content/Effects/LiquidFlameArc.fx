// Reusable Procedural Swirling Elemental Flow / Sandstorm / Magma / Flame Arc Shader.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uFlowSpeed;     // Turbulence scroll velocity (default ~4.5)
float uTurbulence;    // 0.3..1.8 swirl intensity
float uHeat;          // 0..1 extra incandescent surge
float uSeed;
float uAspect;        // Length / Width ratio of drawn quad (e.g. 2.5..8.0)

float3 uDarkColor;    // Deep shadow / soot / dark sand edge
float3 uMidColor;     // Main elemental hue (amber sand / molten lava / brimstone / jade)
float3 uCoreColor;    // Hot incandescent crest / razor core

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

float Fbm3(float2 p)
{
    float v = 0.0;
    v += 0.55 * Noise(p);
    p = p * 2.05 + float2(11.3, 6.7);
    v += 0.30 * Noise(p);
    p = p * 2.03 + float2(4.9, 15.1);
    v += 0.15 * Noise(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float u = coords.x;              // 0 (tail) -> 1 (leading tip)
    float v = coords.y * 2.0 - 1.0;  // -1..+1 across width
    float aspect = clamp(uAspect, 1.4, 14.0);
    float flowU = u * aspect * 0.55;
    float spd = max(0.5, uFlowSpeed);
    float turb = clamp(uTurbulence, 0.25, 2.0);

    // Tapered organic crescent silhouette: smooth lead at u->1, whipping tail at u->0
    float envLen = smoothstep(0.0, 0.16, u) * (1.0 - smoothstep(0.76, 1.0, u));
    float widthProfile = pow(saturate(sin(u * 3.14159265)), 0.62);

    // Domain-warped swirling convection (sand gust / roaring fire tongues)
    float2 warpUv = float2(flowU * 1.15 - t * (spd * 0.72) + uSeed, v * 1.75);
    float wA = (Fbm3(warpUv) - 0.5) * turb;
    float wB = (Noise(float2(flowU * 2.45 - t * (spd * 1.35) - uSeed, v * 3.4 + wA * 1.8)) - 0.5) * turb;

    float vWarped = v + wA * 0.36 + wB * 0.18;
    float rAcross = abs(vWarped);

    float2 flowA = float2(flowU * 1.85 - rAcross * 0.9 - t * spd + uSeed, vWarped * 2.6);
    float2 flowB = float2(flowU * 3.80 - rAcross * 1.6 - t * (spd * 1.65) - uSeed * 1.7, vWarped * 5.2 + wA * 1.4);
    float nA = Fbm3(flowA);
    float nB = Noise(flowB);
    float gust = nA * 0.64 + nB * 0.36;

    float outerReach = (0.42 + 0.52 * pow(saturate(gust), 0.92)) * max(0.08, widthProfile);
    float bodyMask = (1.0 - smoothstep(outerReach * 0.54, outerReach, rAcross)) * envLen;
    float softHalo = exp(-pow(rAcross / max(0.14, outerReach * 0.92), 2.0) * 2.4) * envLen;

    // Swirling internal filaments & glowing leading ridge
    float normR = saturate(rAcross / max(0.08, outerReach));
    float radialHeat = 1.0 - normR;
    float ridge = saturate(1.0 - abs(nB * 2.0 - 1.0));
    float ribbons = ridge * ridge * ridge * radialHeat;

    // High-contrast dark rim curls so the effect pops even against bright daytime sky!
    float darkBand = smoothstep(0.32, 0.72, normR) * (1.0 - smoothstep(0.78, 1.02, normR));
    float darkCurls = smoothstep(0.42, 0.74, 1.0 - nA) * darkBand * bodyMask;

    float temp = saturate(radialHeat * 0.58 + radialHeat * radialHeat * 0.38 + (gust - 0.35) * 0.55 * radialHeat + ribbons * 0.52 + uHeat * 0.25 * radialHeat);

    float3 rgb = lerp(uDarkColor, uMidColor, smoothstep(0.14, 0.64, temp));
    rgb = lerp(rgb, uCoreColor, smoothstep(0.58, 0.96, temp));
    rgb += uMidColor * (softHalo * 0.36 + ribbons * 0.55);
    rgb = lerp(rgb, uDarkColor * 0.65, darkCurls * 0.78);

    float alpha = saturate(max(bodyMask * 0.95, softHalo * 0.62)) * op;
    return float4(saturate(rgb) * alpha, alpha);
}

technique LiquidFlameArc
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
