// Razor-Tapered Prismatic Space-Rift Shader (Prism Odachi RMB dash trail).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uSeed;
float uAwakened;      // 0..1 Awakening overdrive
float uHueShift;      // Continuous spectral phase shift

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

float3 PrismSpectrum(float phase)
{
    float3 a = float3(0.56, 0.58, 0.68);
    float3 b = float3(0.44, 0.42, 0.34);
    float3 c = float3(1.00, 1.00, 1.00);
    float3 d = float3(0.05, 0.36, 0.68);
    return saturate(a + b * cos(6.2831853 * (c * phase + d)));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float aw = saturate(uAwakened);

    float u = coords.x;
    float v = coords.y * 2.0 - 1.0;
    float av = abs(v);

    float uPinch = max(0.0001, sin(saturate(u) * 3.14159265));
    float envU = uPinch * sqrt(uPinch);
    if (envU <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float n1 = Noise(float2(u * 10.0 - t * 4.8 + uSeed, v * 3.5));
    float n2 = Noise(float2(u * 26.0 + t * 6.5 - uSeed, v * 8.0));

    float maxHalfW = (0.28 + 0.12 * aw) * envU;
    float rNorm = av / max(0.012, maxHalfW * (0.85 + 0.30 * n1));
    if (rNorm >= 1.8)
        return float4(0.0, 0.0, 0.0, 0.0);

    float softMask = exp(-rNorm * rNorm * 2.4) * envU;
    float centerNeedle = exp(-pow(av / max(0.008, 0.045 * envU), 2.0)) * envU;
    float glitter = n2 * n2 * n2 * n2 * softMask;

    float3 rainbow = PrismSpectrum(u * 1.45 - t * 1.5 + uHueShift + n1 * 0.25);
    float3 darkIndigo = float3(0.06, 0.03, 0.16);
    float3 pureWhite = float3(1.0, 0.99, 1.0);

    float3 col = lerp(darkIndigo, rainbow, saturate(softMask * 1.35 + 0.30 * aw));
    col += rainbow * (glitter * 1.35 + softMask * 0.38 * aw);
    col += pureWhite * (centerNeedle * (1.05 + 0.25 * aw) + glitter * 0.85);

    float edgeFadeV = 1.0 - smoothstep(0.68, 0.96, av);
    float finalA = saturate(max(softMask * 0.88, centerNeedle * 0.96)) * edgeFadeV * op;
    return float4(saturate(col) * finalA, finalA);
}

technique PrismaticCrescent
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
