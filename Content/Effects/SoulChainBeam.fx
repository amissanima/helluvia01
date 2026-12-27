// Procedural Interlocking Spectral Soul-Chain Shader (Phylactery Dual Soul-Sickles).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uLengthPx;      // World length of chain segment in pixels (keeps links constant physical size!)
float uSeed;

float3 uVoidColor;    // Pitch-black iron & void outline
float3 uSoulCyan;     // Luminous ectoplasm cyan
float3 uSoulViolet;   // Haunted violet soul flame
float3 uCoreColor;    // Bright white-cyan soul core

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

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float u = coords.x;              // 0..1 along chain
    float v = coords.y * 2.0 - 1.0;  // -1..+1 across ribbon width
    float av = abs(v);

    // Smooth fade at extreme ends & edges so zero hard quad border ever shows
    float endEnv = smoothstep(0.0, 0.06, u) * smoothstep(1.0, 0.94, u);
    float edgeV = 1.0 - smoothstep(0.76, 0.98, av);
    if (endEnv * edgeV <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float lenPx = max(24.0, uLengthPx);
    float linkCoord = (u * lenPx) / 22.0; // One full chain link every 22px!

    // Organic ghostly flame flow streaming along the chain from hand -> sickle
    float n1 = Noise(float2(linkCoord * 1.4 - t * 6.5 + uSeed, v * 3.2));
    float n2 = Noise(float2(linkCoord * 3.2 - t * 10.0 - uSeed, v * 5.8));

    // 1. Procedural interlocking chain links:
    //    Link A (flat oval rings): centered at frac(linkCoord) = 0.5
    float fA = frac(linkCoord) - 0.5;
    float dRingA = abs(length(float2(fA * 2.25, v * 2.85)) - 0.68);
    float linkA = 1.0 - smoothstep(0.14, 0.28, dRingA);
    float linkAOutline = 1.0 - smoothstep(0.26, 0.42, dRingA);

    //    Link B (edge-on connector bars shifted by 0.5): bright spectral bar locking two rings together!
    float fB = frac(linkCoord + 0.5) - 0.5;
    float dBarB = max(abs(fB) * 2.6 - 0.52, av * 5.2 - 0.28);
    float linkB = 1.0 - smoothstep(0.0, 0.24, dBarB);
    float linkBOutline = 1.0 - smoothstep(0.14, 0.40, dBarB);

    float chainMetal = saturate(max(linkA, linkB));
    float chainDarkRim = saturate(max(linkAOutline, linkBOutline));

    // 2. Flowing ectoplasm soul-fire shroud wrapping around the chain!
    float flameWave = sin(linkCoord * 2.4 - t * 9.0 + uSeed) * 0.14;
    float auraDist = abs(v + flameWave * (0.4 + 0.6 * n1));
    float soulAura = exp(-pow(auraDist / (0.28 + 0.22 * n1), 2.0)) * (0.58 + 0.42 * n2);
    float centerSoulCore = exp(-pow(av / 0.13, 2.0)) * (0.55 + 0.45 * n1);

    // 3. Final color: dark iron link edges + glowing cyan-violet soul metal + roaring ectoplasm aura!
    float3 auraCol = lerp(uSoulViolet, uSoulCyan, saturate(n1 * 0.72 + (1.0 - av) * 0.35));
    float3 metalCol = lerp(uVoidColor, lerp(uSoulCyan, uCoreColor, 0.55), saturate(chainMetal * 0.92 + centerSoulCore * 0.35));

    float3 col = auraCol * (soulAura * 0.95);
    col = lerp(col, uVoidColor, chainDarkRim * 0.78);
    col = lerp(col, metalCol, chainMetal * 0.96);
    col += uSoulCyan * (centerSoulCore * 0.52 + chainMetal * 0.32);
    col += uCoreColor * (linkB * 0.55 + centerSoulCore * chainMetal * 0.48);

    float alpha = saturate(max(chainDarkRim * 0.94, soulAura * 0.76)) * endEnv * edgeV * op;
    return float4(saturate(col) * alpha, alpha);
}

technique SoulChainBeam
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
