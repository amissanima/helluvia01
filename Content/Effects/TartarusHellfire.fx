// Volumetric Infernal Hellfire Pillar & Flame-Laser Shader (Tartarus Pyre).
// Compile with Windows d3dcompiler_47.dll target fx_2_0, ps_3_0 (CompileBowShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uSpeed;      // Upward combustion flow speed (pillar ~4.4, laser ~9.5)
float uOpacity;    // 0..1 overall opacity
float uSeed;       // Per-instance random phase
float uAspect;     // Length / Width ratio for crisp unstretched world-scale fire
float uTipTaper;   // 1.0 = organic roaring flame crown at uv.x->1; 0.2 = tight blazing laser jet
float uHeat;       // 0..1 extra incandescent surge (e.g. eruption flash)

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
    p = p * 2.07 + float2(11.3, 7.1);
    v += 0.30 * Noise(p);
    p = p * 2.03 + float2(5.7, 17.9);
    v += 0.16 * Noise(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    // coords.x = 0 at base -> 1 at top tip; coords.y = 0..1 across width
    float u = coords.x;
    float x = coords.y * 2.0 - 1.0; // -1..+1 across pillar width
    float ax = abs(x);

    float aspect = clamp(uAspect, 1.8, 22.0);
    float flowU = u * aspect * 0.44;
    float tipTaper = saturate(uTipTaper);

    // 1. Domain-warped roaring convection field racing violently upward (uv.x -> 1)
    float2 warpUv = float2(flowU * 0.95 - t * (uSpeed * 0.72) + uSeed, x * 1.45);
    float wA = Fbm3(warpUv) - 0.5;
    float wB = Noise(float2(flowU * 2.15 - t * (uSpeed * 1.25) - uSeed * 1.3, x * 2.85 + wA * 1.2)) - 0.5;

    // Slight sinusoidal serpentine sway + turbulent billowing edge distortion
    float sway = sin(flowU * 1.35 - t * (uSpeed * 0.95) + uSeed) * 0.095;
    float xWarped = x + sway + wA * 0.32 + wB * 0.16;
    float rAcross = abs(xWarped);

    // 2. Two overlapping upward-licking flame octaves (sheared outward from center -> roaring tongues!)
    float2 flameUvA = float2(flowU * 1.55 - rAcross * 0.85 - t * uSpeed + uSeed, xWarped * 2.35);
    float2 flameUvB = float2(flowU * 3.45 - rAcross * 1.55 - t * (uSpeed * 1.68) - uSeed * 2.1, xWarped * 4.80 + wA * 1.1);
    float nA = Fbm3(flameUvA);
    float nB = Noise(flameUvB);
    float turb = nA * 0.66 + nB * 0.34;

    // 3. Organic roaring flame crown at the top (u -> 1) + soft ignition at base (u -> 0)
    //    Top narrows smoothly and breaks into tall ragged licking flames (zero boxy seam!)
    float tipZone = smoothstep(0.66, 1.0, u);
    float crownNarrow = lerp(1.0, 1.0 - 0.86 * pow(tipZone, 1.25), tipTaper);
    float baseFade = smoothstep(0.0, 0.025, u);
    // Ragged licking flame tongues extend unevenly toward u = 1.0
    float tipReach = lerp(1.0, 0.72 + 0.32 * turb, tipTaper);
    float tipCut = 1.0 - smoothstep(tipReach - 0.16, tipReach, u);

    // Dynamic flame boundary radius across width
    float outerReach = (0.44 + 0.48 * pow(saturate(turb), 0.92)) * crownNarrow;
    float flameMask = (1.0 - smoothstep(outerReach * 0.56, outerReach, rAcross)) * tipCut * baseFade;

    // Soft heat haze halo slightly outside the raging flames
    float heatHalo = exp(-pow(rAcross / max(0.18, outerReach * 0.88), 2.0) * 2.3) * tipCut * baseFade;

    // 4. Sculpted temperature field inside the hellfire column (0 = cool edge -> 1 = furnace core)
    float coreDist = rAcross / max(0.08, outerReach);
    float radialHeat = saturate(1.0 - coreDist);
    float radialHeat2 = radialHeat * radialHeat;

    // Blazing twisting furnace filaments spiraling up the core
    float filamentWave = 0.5 + 0.5 * sin(flowU * 4.2 - t * (uSpeed * 1.85) + xWarped * 5.2 + wA * 3.5);
    float filament = pow(saturate(filamentWave), 2.6) * radialHeat * (0.45 + 0.55 * nB);

    float temp = saturate(
        radialHeat * 0.56
        + radialHeat2 * 0.42
        + (turb - 0.36) * 0.62 * radialHeat
        + filament * 0.42
        + uHeat * 0.24 * radialHeat
    );

    // 5. Infernal charred-soot / dark ember curls along the outer raging shell (high contrast on bright skies!)
    float sootBand = smoothstep(0.26, 0.68, coreDist) * (1.0 - smoothstep(0.76, 1.02, coreDist));
    float sootCurls = smoothstep(0.46, 0.74, 1.0 - nA) * sootBand * flameMask;

    // 6. PURE INFERNAL HELLFIRE PALETTE (charred soot -> arterial blood -> molten scarlet -> sulfur orange -> white-gold!)
    float3 cCharred  = float3(0.05, 0.005, 0.006);
    float3 cBlood    = float3(0.56, 0.02, 0.03);
    float3 cScarlet  = float3(0.96, 0.10, 0.04);
    float3 cOrange   = float3(1.00, 0.42, 0.05);
    float3 cGold     = float3(1.00, 0.82, 0.28);
    float3 cWhiteHot = float3(1.00, 0.97, 0.86);

    float3 fireCol = lerp(cCharred, cBlood, smoothstep(0.02, 0.22, temp));
    fireCol = lerp(fireCol, cScarlet, smoothstep(0.18, 0.46, temp));
    fireCol = lerp(fireCol, cOrange, smoothstep(0.42, 0.70, temp));
    fireCol = lerp(fireCol, cGold, smoothstep(0.66, 0.88, temp));
    fireCol = lerp(fireCol, cWhiteHot, smoothstep(0.84, 1.00, temp));

    // Carve charred hell-ash pockets inside the outer rim for visceral fiery contrast
    fireCol = lerp(fireCol, cCharred * 0.65, sootCurls * 0.76);

    // 7. Rising incandescent cinder sparks dancing along the outer fire tongues
    float2 sparkUv = float2(flowU * 5.2 - t * (uSpeed * 2.25) + uSeed * 3.1, x * 7.4 + wA * 1.8);
    float sparkN = Noise(sparkUv);
    float sparks = smoothstep(0.85, 0.96, sparkN) * smoothstep(0.18, 0.92, coreDist) * (1.0 - smoothstep(0.88, 1.15, coreDist)) * tipCut * baseFade;
    fireCol += cGold * (sparks * 1.45);

    // Soft crimson outer aura around the roaring fire silhouette
    float3 haloCol = lerp(cBlood, cScarlet, 0.55) * (heatHalo * 0.42);
    float3 finalRgb = fireCol * flameMask + haloCol * (1.0 - flameMask * 0.65);

    // Keep outer edge cleanly dissolved to zero before quad boundary ax == 1.0
    float quadSafety = 1.0 - smoothstep(0.86, 1.0, ax);
    float alpha = saturate(max(flameMask * 0.98, max(heatHalo * 0.44, sparks * 0.90))) * quadSafety * op;

    return float4(finalRgb * alpha, alpha);
}

technique TartarusHellfire
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
