// Necromantic Spectral Soul-Fire Sweeping Arc Shader (Phylactery Greatscythe & Dual Soul-Sickles).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the swing
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (0.45..6.24)
float uEllipseRot;    // 2.5D plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.22..1.0)
float uOverdrive;     // 0..1 boosts spectral fire, lightning veins & glow (360° / Sickles / Harvest)
float uSeed;

float3 uVoidColor;    // Abyssal void indigo-black
float3 uSoulCyan;     // Luminous ectoplasm teal-cyan
float3 uSoulViolet;   // Haunted necromantic violet
float3 uCoreColor;    // Pale soul-white incandescent rim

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
    p = p * 2.06 + float2(11.3, 5.7);
    v += 0.30 * Noise(p);
    p = p * 2.04 + float2(7.1, 17.3);
    v += 0.15 * Noise(p);
    return v;
}

float2 Rotate2D(float2 v, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float od = saturate(uOverdrive);
    float2 p = coords * 2.0 - 1.0;

    // 1. Inverse 2.5D plane transform
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.22, 1.0);
    float2 circleP = float2(local.x, local.y / safeSy);

    float r = length(circleP);
    if (r >= 1.04 || r <= 0.05)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. Seamless frac() angular wrap (never breaks at any angle)
    float worldAng = atan2(circleP.y, circleP.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float rawDelta = (uCurrentAngle - worldAng) * dirSign;
    float delta = frac(rawDelta * 0.159154943) * 6.2831853;

    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.45, 6.24);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.02 || arcFrac < -0.045)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 3. Razor-tapered leading tip + ghostly smoky spectral tail dissolve
    float safeFrac = max(0.0, arcFrac);
    float headEnv = smoothstep(-0.04, 0.12, arcFrac);
    float headPinch = smoothstep(-0.02, 0.20, arcFrac);
    float tailDissolve = pow(saturate(1.0 - safeFrac), 1.85) * smoothstep(1.0, 0.72, arcFrac);
    float arcEnv = headEnv * tailDissolve;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 4. Roaring spectral flame turbulence & haunting soul-wisps (seam-free via unitDir)
    float2 unitDir = circleP / max(0.001, r);
    float2 flameUv = unitDir * (3.6 + r * 2.8) + float2(safeFrac * 5.4 - t * 5.2 + uSeed, r * 5.6 - t * 2.1);
    float nFlame = Fbm3(flameUv);
    float nFine = Noise(unitDir * 9.5 + float2(safeFrac * 9.2 - t * 8.4 - uSeed, r * 13.0));
    float nSpark = Noise(unitDir * 18.0 + float2(safeFrac * 14.0 - t * 6.0 + uSeed, r * 20.0));

    // Spectral jagged flame tongues licking both outward & inward along the blade wake!
    float widthPinch = lerp(0.24, 1.0, headPinch) * lerp(0.32, 1.0, smoothstep(1.0, 0.35, safeFrac));
    float flameLick = (nFlame - 0.48) * (0.20 + 0.08 * od);
    float innerEdge = lerp(0.90, 0.46, widthPinch) + flameLick * 0.85;
    float outerEdge = 0.985 + (nFine - 0.5) * 0.055;

    float mainBand = smoothstep(innerEdge - 0.08, innerEdge + 0.11, r)
                   * (1.0 - smoothstep(outerEdge - 0.08, outerEdge + 0.025, r));

    // Abyssal void core carved right behind the blazing ectoplasm rim (huge visual contrast!)
    float voidBand = smoothstep(innerEdge + 0.05, innerEdge + 0.19, r)
                   * (1.0 - smoothstep(0.84, 0.94, r))
                   * smoothstep(0.34, 0.74, nFlame);

    // Spectral lightning-like soul vein coursing through the middle of the crescent!
    float veinCenter = lerp(0.84, 0.76, widthPinch) + (nFlame - 0.5) * 0.12;
    float soulVein = exp(-pow((r - veinCenter) / (0.020 + 0.014 * od), 2.0))
                   * smoothstep(0.30, 0.75, nFine)
                   * smoothstep(-0.01, 0.14, arcFrac);

    // Blazing cyan-white razor cutting edge
    float edgeEnv = smoothstep(-0.01, 0.14, arcFrac) * pow(saturate(1.0 - safeFrac), 1.45);
    float razorRim = exp(-pow((r - 0.935) / lerp(0.018, 0.036, widthPinch), 2.0))
                   * (0.76 + 0.24 * nFine) * edgeEnv;

    // Ghostly inner soul-veil ribbons orbiting closer to the reaper
    float innerZone = smoothstep(0.14, 0.30, r) * (1.0 - smoothstep(0.54, 0.74, r));
    float wispWave = 0.5 + 0.5 * sin(r * 24.0 - safeFrac * 10.5 - t * 9.5 + nFlame * 4.2);
    float innerVeil = innerZone * (0.28 + 0.52 * nFlame) * (0.45 + 0.55 * wispWave) * headPinch * (0.55 + 0.45 * od);

    // Tiny glittering soul-sparks embedded inside the wake
    float soulSparks = nSpark * nSpark * nSpark * nSpark * saturate(mainBand + innerVeil);

    // 5. Color blending: Abyssal Void -> Haunted Violet -> Ectoplasm Cyan -> Incandescent Soul-White!
    float cyanVioletMix = saturate(nFlame * 0.72 + (r - 0.55) * 0.95 - safeFrac * 0.35 + 0.18 * od);
    float3 flameRgb = lerp(uSoulViolet, uSoulCyan, cyanVioletMix);

    float3 outerCol = lerp(uVoidColor, flameRgb, saturate(0.45 + 0.65 * nFlame + 0.20 * od));
    outerCol = lerp(outerCol, uVoidColor, voidBand * 0.68);
    outerCol += uSoulViolet * (soulVein * (0.85 + 0.40 * od));
    outerCol += uSoulCyan * (razorRim * (0.95 + 0.30 * od) + soulVein * 0.55);
    outerCol += uCoreColor * (razorRim * razorRim * (1.05 + 0.25 * od) + soulSparks * 1.65);

    float3 innerCol = lerp(uVoidColor, uSoulViolet * 0.72, saturate(wispWave * 0.65 + nFlame * 0.35));
    innerCol += uSoulCyan * (innerVeil * 0.55 + soulSparks * 1.15);

    float outerAlpha = saturate(mainBand * (0.84 + 0.16 * nFlame) + razorRim * 0.68 + soulVein * 0.45);
    float innerAlpha = saturate(innerVeil * 0.52);

    float totalAlpha = saturate(max(outerAlpha, innerAlpha)) * arcEnv * op;
    float wOuter = saturate(outerAlpha / max(0.001, outerAlpha + innerAlpha));
    float3 finalRgb = lerp(innerCol, outerCol, wOuter);

    return float4(saturate(finalRgb) * totalAlpha, totalAlpha);
}

technique PhylacterySoulReap
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
