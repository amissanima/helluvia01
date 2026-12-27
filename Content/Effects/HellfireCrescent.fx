// Animated Black-Burgundy-Orange Hellfire Crescent Shader (samples HellfireCrescent.png on s0).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uSeed;
float uHeat;          // 0..1 extra furnace flare (higher for RMB cataclysm crescent)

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
    v += 0.54 * Noise(p);
    p = p * 2.07 + float2(11.3, 5.7);
    v += 0.30 * Noise(p);
    p = p * 2.03 + float2(7.1, 17.3);
    v += 0.16 * Noise(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float4 tex = tex2D(uImage0, coords);
    float op = saturate(uOpacity);
    if (tex.a <= 0.004 || op <= 0.004)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    // Subtle organic flame turbulence scrolling backward along -X inside the exact PNG silhouette!
    float2 flowUv = coords * float2(6.5, 5.5) + float2(t * 4.4 + uSeed, -t * 1.1);
    float n1 = Fbm3(flowUv);
    float n2 = Noise(coords * float2(14.0, 12.0) + float2(t * 8.2 - uSeed, n1 * 2.2));

    // Gently lick the inner wake alpha while preserving the razor-sharp outer crescent rim!
    float luma = dot(tex.rgb, float3(0.299, 0.587, 0.114));
    float rimMask = smoothstep(0.58, 0.92, luma);
    float wakeMask = (1.0 - rimMask) * smoothstep(0.04, 0.72, tex.a);

    float3 cBlack    = float3(0.02, 0.005, 0.01);
    float3 cBurgundy = float3(0.72, 0.06, 0.10);
    float3 cOrange   = float3(1.00, 0.44, 0.05);
    float3 cGold     = float3(1.00, 0.94, 0.72);

    // Living black primordial fire tongues surging through the inner flame body
    float blackPulse = smoothstep(0.52, 0.80, n1 * 0.65 + n2 * 0.35) * wakeMask * (1.0 - rimMask);
    float emberSurge = smoothstep(0.58, 0.88, n2) * wakeMask;

    float3 col = tex.rgb;
    col = lerp(col, cBurgundy, wakeMask * 0.25 * n1);
    col = lerp(col, cBlack, blackPulse * 0.72);
    col += cOrange * (emberSurge * (0.42 + 0.35 * uHeat) + rimMask * (0.28 + 0.22 * uHeat));
    col += cGold * (rimMask * rimMask * (0.22 + 0.25 * uHeat));

    float alphaMod = lerp(0.78 + 0.34 * n1, 1.0, rimMask);
    float finalA = saturate(tex.a * alphaMod) * op * sampleColor.a;
    return float4(saturate(col) * finalA, finalA);
}

technique HellfireCrescent
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
