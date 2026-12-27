// Animated Iridescent Prismatic Crescent Shader (samples PrismaticCrescentBlade.png on s0).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uSeed;
float uAwakened;      // 0..1 Awakening overdrive brightness & sparkle density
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
    float3 a = float3(0.54, 0.56, 0.68);
    float3 b = float3(0.46, 0.44, 0.34);
    float3 c = float3(1.00, 1.00, 1.00);
    float3 d = float3(0.05, 0.36, 0.68);
    return saturate(a + b * cos(6.2831853 * (c * phase + d)));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float4 tex = tex2D(uImage0, coords);
    float op = saturate(uOpacity);
    if (tex.a <= 0.004 || op <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float aw = saturate(uAwakened);

    float luma = dot(tex.rgb, float3(0.299, 0.587, 0.114));
    float rimWhite = smoothstep(0.76, 0.96, luma);

    float nFacet = Noise(coords * 11.0 + float2(t * 4.0 + uSeed, -t * 1.4));
    float nSpark = Noise(coords * 26.0 + float2(-t * 4.8 + uSeed, t * 4.2));
    float sparkle = nSpark * nSpark * nSpark * nSpark;

    float specPhase = coords.y * 0.90 + coords.x * 1.05 - t * 1.45 + uHueShift + nFacet * 0.22;
    float3 rainbow = PrismSpectrum(specPhase);
    float3 pureWhite = float3(1.0, 0.99, 1.0);

    float3 col = lerp(tex.rgb, rainbow, 0.72 + 0.18 * aw);
    col += rainbow * (nFacet * (0.34 + 0.28 * aw) + sparkle * 1.10);
    col = lerp(col, pureWhite, saturate(rimWhite * 0.86 + sparkle * 0.75));

    float finalA = saturate(tex.a * (1.02 + 0.18 * aw)) * op * sampleColor.a;
    return float4(saturate(col) * finalA, finalA);
}

technique PrismaticCrescentBlade
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
