sampler uImage0 : register(s0);

float2 uCanvasSize;
float2 uOrigin;
float2 uCameraPos;
float uRadius;
float uTime;
float uRimStrength;
float uOpacity;

float3 uSpaceBase;
float3 uNebulaWarm;     // Vibrant arterial crimson/red ionization nebula
float3 uNebulaCool;     // Luminous sapphire-blue reflection nebula
float3 uNebulaAccent;   // Rich magenta-violet cosmic bridge
float3 uNebulaGold;     // Incandescent coral-rose / golden crest & nursery core
float3 uRimColorA;      // Liquid opening/suction rim primary
float3 uRimColorB;      // Liquid opening/suction rim secondary

float uNebulaIntensity;
float uDustContrast;
float uStarDensity;
float uParallaxScale;
float uRidgeTilt;
float uRidgeCurve;
float uScatterSpread;

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.5);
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

float Fbm2(float2 p)
{
    float v = 0.64 * Noise(p);
    p = p * 2.07 + float2(9.2, 13.7);
    v += 0.36 * Noise(p);
    return v;
}

float Fbm3(float2 p)
{
    float v = 0.56 * Noise(p);
    p = p * 2.04 + float2(11.3, 5.7);
    v += 0.29 * Noise(p);
    p = p * 2.03 + float2(3.9, 17.1);
    v += 0.15 * Noise(p);
    return v;
}

float3 StarColorFromHash(float h)
{
    float3 cBlue   = float3(0.38, 0.70, 1.00);
    float3 cCyan   = float3(0.62, 0.92, 1.00);
    float3 cWhite  = float3(1.00, 0.98, 0.96);
    float3 cGold   = float3(1.00, 0.82, 0.48);
    float3 cOrange = float3(1.00, 0.48, 0.22);
    float3 cRuby   = float3(1.00, 0.26, 0.46);

    float3 col = cWhite;
    col = lerp(col, cBlue,   step(0.18, h) * step(h, 0.38));
    col = lerp(col, cCyan,   step(0.38, h) * step(h, 0.50));
    col = lerp(col, cGold,   step(0.50, h) * step(h, 0.68));
    col = lerp(col, cOrange, step(0.68, h) * step(h, 0.82));
    col = lerp(col, cRuby,   step(0.82, h));
    return col;
}

float3 StarFieldCompact(float2 worldPx, float cellScale, float threshold, float time, float seed, float sizeBoost)
{
    float2 p = worldPx * cellScale;
    float2 id = floor(p);
    float2 f = frac(p) - 0.5;

    float h1 = Hash21(id + seed);
    float present = step(threshold, h1);
    float h2 = Hash21(id * 1.43 + seed + 17.9);
    float h3 = Hash21(id * 2.11 + seed + 41.3);

    float2 jitter = (float2(h2, h3) - 0.5) * 0.46;
    float d = length(f - jitter);

    float rMax = 0.49 - max(abs(jitter.x), abs(jitter.y));
    float radialWindow = smoothstep(rMax, rMax * 0.14, d);
    radialWindow *= radialWindow;

    float mag = frac(h1 * 37.13);
    float size = lerp(0.018, 0.066, mag * mag) * sizeBoost;
    float core = exp(-(d * d) / (size * size * 0.32));
    float halo = exp(-d / (size * 1.65)) * (0.30 + 0.24 * mag) * radialWindow;

    float twinkle = 0.82 + 0.18 * sin(time * (0.9 + h2 * 1.7) + h1 * 50.0);
    float3 col = StarColorFromHash(h2);

    float3 outCol = col * halo + lerp(col, float3(1.0, 0.99, 0.97), 0.78) * (core * radialWindow);
    return outCol * (twinkle * present);
}

float3 StarFieldSeamless2x2(float2 worldPx, float cellScale, float threshold, float time, float seed, float sizeBoost)
{
    float2 p = worldPx * cellScale;
    float2 baseId = floor(p - 0.5);
    float3 acc = float3(0.0, 0.0, 0.0);

    [unroll]
    for (int dy = 0; dy <= 1; dy++)
    {
        [unroll]
        for (int dx = 0; dx <= 1; dx++)
        {
            float2 cellId = baseId + float2(dx, dy);
            float h1 = Hash21(cellId + seed);
            float present = step(threshold, h1);
            float h2 = Hash21(cellId * 1.43 + seed + 17.9);
            float h3 = Hash21(cellId * 2.11 + seed + 41.3);

            float2 starPos = cellId + 0.22 + float2(h2, h3) * 0.56;
            float d = length(p - starPos);

            float window = smoothstep(0.62, 0.08, d);
            window *= window;

            float mag = frac(h1 * 37.13);
            float size = lerp(0.020, 0.080, mag * mag) * sizeBoost;
            float core = exp(-(d * d) / (size * size * 0.30));
            float halo = exp(-d / (size * 1.72)) * (0.34 + 0.26 * mag) * window;

            float twinkle = 0.82 + 0.18 * sin(time * (0.85 + h2 * 1.6) + h1 * 50.0);
            float3 col = StarColorFromHash(h2);

            acc += (col * halo + lerp(col, float3(1.0, 0.99, 0.97), 0.80) * (core * window)) * (twinkle * present);
        }
    }

    return acc;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float baseA = tex2D(uImage0, coords).a;
    float t = fmod(uTime, 240.0);

    float2 px = coords * uCanvasSize;
    float2 rel = px - uOrigin;
    float dist = length(rel);
    float ang = atan2(rel.y, rel.x + 0.0001);

    // =========================================================================
    // 1. FULL-SCREEN SWEEPING CURVED NEBULA + LUMINOUS SCATTERED LIGHT (IC 434 STYLE)
    // =========================================================================
    float2 cam = uCameraPos * uParallaxScale;
    float invW = 1.0 / max(uCanvasSize.x, 1.0);
    float invH = 1.0 / max(uCanvasSize.y, 1.0);

    // Gentle deep-space parallax across the full viewport
    float nx = (px.x + cam.x * 0.032) * invW;
    float ny = (px.y + cam.y * 0.032) * invH;
    float2 nebCoord = float2(nx, ny);

    // Multi-scale organic domain-warped turbulence for realistic cosmic clouds
    float wLarge = Fbm3(nebCoord * float2(2.4, 2.2) + float2(t * 0.003, -t * 0.002));
    float wMed   = Fbm3(nebCoord * float2(5.4, 4.8) + float2(wLarge * 1.18 - t * 0.004, -wLarge * 0.92));
    float wFine  = Fbm2(nebCoord * float2(11.5, 10.5) - float2(wMed * 0.85, -wLarge * 0.72));

    // Sweeping full-screen S-curve diagonally across the viewport (lower-left -> center -> upper-right)
    float cx = nx - 0.5;
    float ridgeY = 0.56
                 + cx * uRidgeTilt
                 + sin(nx * 4.4 - 0.75) * uRidgeCurve
                 + (wLarge - 0.5) * 0.16
                 + (wMed - 0.5) * 0.082
                 + (wFine - 0.5) * 0.028;

    // Signed vertical distance from the sweeping glowing ionization crest:
    // ridgeDist < 0: ABOVE crest (luminous backlit nebula & scattered light!)
    // ridgeDist > 0: BELOW crest (velvety dark molecular dust cloud!)
    float ridgeDist = ny - ridgeY;
    float above = max(0.0, -ridgeDist);
    float below = max(0.0, ridgeDist);

    // A) Intense glowing crimson-coral ionization front right along the sweeping ridge!
    float crestCore  = exp(-pow((ridgeDist + 0.010) / 0.028, 2.0)) * (0.65 + 0.55 * wMed);
    float crestFlare = exp(-pow((ridgeDist + 0.028) / 0.072, 2.0)) * (0.50 + 0.65 * wFine);

    // B) Gorgeous wide scattered light radiating far upward into starry black space!
    float spread = max(0.12, uScatterSpread);
    float aboveMask = smoothstep(0.030, -0.022, ridgeDist);
    float scatterVeil = exp(-above / spread) * (0.55 + 0.55 * wLarge) * aboveMask;
    float scatterFar  = exp(-above / (spread * 1.85)) * (0.45 + 0.55 * wMed) * aboveMask;

    // Diagonal airy gas curtains / crepuscular rays streaming up from the glowing ridge
    float curtainN = Fbm2(float2(nx * 4.6 + ny * 1.65, ny * 2.1 - wLarge * 0.85) + float2(0.0, -t * 0.004));
    float scatterCurtains = exp(-above / (spread * 1.35)) * smoothstep(0.26, 0.82, curtainN) * aboveMask;

    // C) Velvety dark molecular dust wall right below the crest (massive 3D depth!)
    float darkCloudMask = smoothstep(-0.010, 0.048, ridgeDist);
    // Faint warm backlit dust bleed only on the very top lip of the dark cloud
    float cloudRimBleed = exp(-below / 0.075) * (0.45 + 0.55 * wMed) * darkCloudMask;
    float deepDustBillow = exp(-below / 0.24) * smoothstep(0.35, 0.82, wLarge) * darkCloudMask;

    // D) Luminous emission nebula nursery tucked in the lower-left bend (like NGC 2023 / Flame Nebula!)
    float2 nurseryPos = float2(0.24, 0.72);
    float2 dNurs = (nebCoord - nurseryPos) * float2(1.18, 1.0);
    float rNurs = length(dNurs) + (wMed - 0.5) * 0.075 + (wFine - 0.5) * 0.032;
    float nursCore    = exp(-pow(rNurs / 0.068, 2.0)) * (0.65 + 0.50 * wFine);
    float nursBody    = exp(-pow(rNurs / 0.145, 2.0)) * (0.55 + 0.55 * wMed);
    float nursScatter = exp(-rNurs / 0.30) * (0.45 + 0.45 * wLarge);
    // Dark absorbing dust vein right across the nursery core for authentic astrophotography detail
    float nursDustCut = 1.0 - smoothstep(0.50, 0.78, wFine) * exp(-pow(rNurs / 0.052, 2.0)) * 0.72;

    // E) Cool sapphire-blue reflection nebula halo near the lower-left ridge bend + upper-right glow
    float2 bluePos = float2(0.25, 0.56);
    float rBlue = length((nebCoord - bluePos) * float2(1.25, 1.0)) + (wLarge - 0.5) * 0.035;
    float blueCore    = exp(-pow(rBlue / 0.075, 2.0)) * (0.75 + 0.35 * wMed);
    float blueScatter = exp(-rBlue / 0.22) * (0.50 + 0.40 * wLarge);

    float2 rightBloomPos = float2(0.76, 0.30);
    float rRight = length((nebCoord - rightBloomPos) * float2(0.95, 1.30)) + (wLarge - 0.5) * 0.06;
    float rightCoolGlow = exp(-pow(rRight / 0.26, 2.0)) * (0.48 + 0.52 * wMed) * aboveMask;

    // Compose luminous nebula + scattered light (rich crimson, rose-gold, violet & sapphire!)
    float3 neb = float3(0.0, 0.0, 0.0);

    // Wide dreamy scattered crimson/rose light illuminating upper space
    neb += uNebulaWarm   * (scatterVeil * 0.72 + scatterCurtains * 0.58 + crestFlare * 0.85);
    neb += uNebulaAccent * (scatterFar * 0.42 + scatterCurtains * 0.28 + rightCoolGlow * 0.35);

    // Bright incandescent ridge crest
    neb += lerp(uNebulaWarm, uNebulaGold, 0.62) * (crestCore * 1.15);
    neb += float3(1.00, 0.82, 0.84) * (crestCore * crestCore * 0.45);

    // Faint warm backlit rim & dark maroon dust texture on the silhouetted cloud below
    neb += uNebulaWarm * (cloudRimBleed * 0.28 + deepDustBillow * 0.08);

    // Apply dark molecular cloud occlusion to background scatter (keeps lower-right deep black!)
    float cloudOcclusion = lerp(1.0, 1.0 - darkCloudMask * (0.72 * saturate(uDustContrast)), 1.0);
    neb *= cloudOcclusion;

    // Add bright foreground emission nursery (lower-left) & blue reflection halo
    float3 nurseryRgb = uNebulaWarm * (nursBody * 0.95 + nursScatter * 0.42)
                      + uNebulaGold * (nursCore * 1.25)
                      + float3(1.00, 0.88, 0.86) * (nursCore * nursCore * 0.52);
    neb += nurseryRgb * nursDustCut;

    neb += uNebulaCool * (blueCore * 0.95 + blueScatter * 0.42 + rightCoolGlow * 0.46);
    neb += float3(0.82, 0.93, 1.00) * (blueCore * blueCore * 0.42);

    float3 universe = uSpaceBase + neb * uNebulaIntensity;

    // 3 seamless zero-artifact parallax star layers shining crisp through the nebula & dark cloud!
    float threshShift = (1.0 - saturate(uStarDensity)) * 0.08;
    universe += StarFieldCompact(px + cam * 0.022,     0.0245, 0.845 + threshShift, t,  1.7, 0.95) * 0.60;
    universe += StarFieldCompact(px + cam * 0.052,     0.0138, 0.860 + threshShift, t, 11.3, 1.05) * 0.90;
    universe += StarFieldSeamless2x2(px + cam * 0.092, 0.0074, 0.892 + threshShift, t, 29.7, 1.18) * 1.15;

    // =========================================================================
    // 2. ORGANIC LIQUID COSMIC RIM (OPENING EXPANSION & FINAL SUCTION)
    // =========================================================================
    float shrinkScale = saturate(uRadius / 540.0);
    float wobbleAmp = lerp(14.0, 84.0, shrinkScale) * uRimStrength;

    float2 uDir = float2(cos(ang), sin(ang));
    float edgeNoise = Noise(uDir * 3.2 + float2(t * 0.45, -t * 0.30));

    float wave1 = sin(ang * 3.0 + t * 1.9 + wMed * 2.6);
    float wave2 = cos(ang * 5.0 - t * 2.5 + wLarge * 2.2) * 0.48;
    float tendril = pow(0.5 + 0.5 * sin(ang * 6.0 - t * 1.6 + wLarge * 3.6), 3.0);

    float fluidOffset = (wave1 + wave2) * (wobbleAmp * 0.42)
                      + (edgeNoise - 0.48) * (wobbleAmp * 1.00)
                      + tendril * (wobbleAmp * 0.40);

    float effectiveRadius = max(2.0, uRadius + fluidOffset);
    float signedD = dist - effectiveRadius;

    float edgeSoft = lerp(10.0, 22.0, shrinkScale);
    float coreMask = 1.0 - smoothstep(-edgeSoft * 0.45, edgeSoft * 0.35, signedD);

    float haloWidth = lerp(22.0, 68.0, shrinkScale);
    float outerHalo = (1.0 - smoothstep(0.0, haloWidth, signedD)) * (1.0 - coreMask * 0.85) * uRimStrength;

    float rimWidth = lerp(11.0, 26.0, shrinkScale);
    float rimBand = exp(-pow((signedD + rimWidth * 0.10) / rimWidth, 2.0)) * uRimStrength;
    float specCrest = exp(-pow(signedD / max(3.6, rimWidth * 0.24), 2.0)) * smoothstep(0.32, 0.84, edgeNoise) * uRimStrength;

    float iridWave = 0.5 + 0.5 * sin(wMed * 4.5 + ang * 2.0 - t * 1.35);
    float3 iridColor = lerp(uRimColorA, uRimColorB, iridWave);
    iridColor = lerp(iridColor, uNebulaAccent * 1.5, smoothstep(0.46, 0.86, wLarge) * 0.40);
    float3 iceGlint = float3(0.84, 0.94, 1.00);

    float innerRimBleed = exp(-pow(max(0.0, -signedD) / (rimWidth * 1.9), 2.0)) * coreMask * uRimStrength;

    float3 rgb = universe * coreMask;
    rgb += uRimColorA * (outerHalo * 0.42 + innerRimBleed * 0.24);
    rgb += iridColor * (rimBand * (0.82 + 0.38 * edgeNoise) + outerHalo * 0.36 + innerRimBleed * 0.18);
    rgb += uRimColorB * (specCrest * 0.85);
    rgb += iceGlint * (specCrest * 0.38);

    float alpha = saturate(max(coreMask * 0.996, max(rimBand * 0.88, outerHalo * 0.55))) * uOpacity * baseA;
    return float4(rgb * alpha, alpha);
}

technique Technique1
{
    pass P0 { PixelShader = compile ps_3_0 MainPS(); }
}
