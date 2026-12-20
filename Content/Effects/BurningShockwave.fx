sampler uImage0 : register(s0);

float2 uQuadSize;
float uRadius;
float uEdgeThickness;
float uTrailLength;
float uEdgeJaggedness;
float uNoiseFreq;
float uTrailTurbulence;
float uAspectRatio;
float uRotation;
float uLobeCount;
float uLobeAmp;
float uTime;
float uFlowSpeed;
float uSeed;
float uOpacity;

float3 uCoreColor;
float3 uMidColor;
float3 uTrailColor;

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

float Fbm3(float2 p)
{
    float v = 0.0;
    v += 0.55 * Noise(p);
    p = p * 2.08 + float2(13.7, 7.3);
    v += 0.30 * Noise(p);
    p = p * 2.05 + float2(5.1, 19.9);
    v += 0.15 * Noise(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float baseA = tex2D(uImage0, coords).a;
    float t = fmod(uTime, 180.0);

    // Local coordinates in world-scaled pixels centered at shockwave origin
    float2 local = (coords - 0.5) * uQuadSize;

    // Shape transform: rotate + optional ellipse aspect ratio
    float c = cos(uRotation);
    float s = sin(uRotation);
    float2 rotP = float2(local.x * c + local.y * s, -local.x * s + local.y * c);
    float safeAspect = max(0.15, uAspectRatio);
    float2 shaped = float2(rotP.x, rotP.y / safeAspect);

    float dist = length(shaped);
    float ang = atan2(shaped.y, shaped.x + 0.0001);
    float2 unitDir = float2(cos(ang), sin(ang));

    // Optional harmonic lobe deformation (e.g., star/organic shapes)
    float lobeOffset = (uLobeCount > 0.5)
        ? sin(ang * uLobeCount + uSeed * 2.1) * (uLobeAmp * uRadius)
        : 0.0;

    // Seamless 360-degree combustion noise sampled on unit circle (ZERO seam at +-PI!)
    float2 coarseUv = unitDir * uNoiseFreq + float2(uSeed * 3.7, t * uFlowSpeed * 0.42);
    float2 fineUv   = unitDir * (uNoiseFreq * 2.85) - unitDir * (t * uFlowSpeed * 0.90) + float2(19.3 + uSeed, -11.7);
    float2 sizzleUv = unitDir * (uNoiseFreq * 6.40) + float2(t * uFlowSpeed * 1.35, uSeed * 5.3);

    float nCoarse = Fbm3(coarseUv);
    float nFine   = Fbm3(fineUv);
    float nSizzle = Noise(sizzleUv);

    // Irregular, jagged burning leading edge!
    float ragged = ((nCoarse - 0.48) * 0.52 + (nFine - 0.48) * 0.34 + (nSizzle - 0.50) * 0.24) * uEdgeJaggedness;
    float effectiveR = max(1.0, uRadius + lobeOffset + ragged);

    // Signed distance to the burning front:
    // d > 0: outside (ahead of the wave)
    // d < 0: inside (trailing wake behind the wave)
    float d = dist - effectiveR;

    // -------------------------------------------------------------------------
    // 1. SIZZLING OUTER COMBUSTION EDGE (just ahead of the blinding crest)
    // -------------------------------------------------------------------------
    float outerReach = max(6.0, uEdgeThickness * (0.85 + 0.95 * nFine) + uEdgeJaggedness * 0.55);
    float outerFlame = (1.0 - smoothstep(0.0, outerReach, max(0.0, d))) * step(0.0, d);
    // Fine fiery serrations licking outward into black space
    float outerSerration = smoothstep(0.28, 0.82, nFine * 0.65 + nSizzle * 0.35);
    float outerCorona = outerFlame * (0.45 + 0.55 * outerSerration);

    // -------------------------------------------------------------------------
    // 2. INCANDESCENT WHITE-HOT BURNING CREST (right at d ≈ 0)
    // -------------------------------------------------------------------------
    float crestW = max(3.0, uEdgeThickness * (0.42 + 0.22 * nCoarse));
    float corePeak = exp(-pow((d + crestW * 0.18) / crestW, 2.0));
    float midCrest = exp(-pow((d + uEdgeThickness * 0.48) / max(4.0, uEdgeThickness * 1.05), 2.0));

    // -------------------------------------------------------------------------
    // 3. LONG, ULTRA-SOFT DISSIPATING TRAILING WAKE BEHIND THE FRONT (d < 0)
    // -------------------------------------------------------------------------
    float behindDist = max(0.0, -d);
    float trailNorm = saturate(behindDist / max(12.0, uTrailLength));

    // Silky smooth power decay: bright near the wave, dissolving gently into thin air
    float smoothDecay = pow(1.0 - trailNorm, 2.15) * smoothstep(1.0, 0.08, trailNorm);

    // Soft radial smoke/glow wisps streaming backward from the burning front
    float2 wakeUv = unitDir * (uNoiseFreq * 1.45) + unitDir * (dist * 0.0042 - t * uFlowSpeed * 0.55) + float2(uSeed * 2.3, 4.7);
    float wakeNoise = Fbm3(wakeUv);
    float wakeWisps = lerp(1.0, 0.58 + 0.72 * wakeNoise, saturate(uTrailTurbulence) * smoothstep(0.0, 0.35, trailNorm));

    // Only inside the wave (d <= crestW)
    float insideMask = 1.0 - smoothstep(-crestW * 0.35, crestW * 0.45, d);
    float trailMask = smoothDecay * wakeWisps * insideMask;

    // Warm glowing shoulder right behind the crest before fading into soft smoky trail
    float shoulderMask = pow(1.0 - saturate(behindDist / max(8.0, uTrailLength * 0.34)), 2.4) * insideMask;

    // Soft fade near the very center (prevents harsh pinch when wave is tiny)
    float centerSoft = smoothstep(0.0, min(28.0, uRadius * 0.35 + 1.0), dist);

    // -------------------------------------------------------------------------
    // 4. COLOR COMPOSITION: WHITE-HOT CREST -> BURNING MID -> SOFT SMOKY WAKE
    // -------------------------------------------------------------------------
    float3 rgb = float3(0.0, 0.0, 0.0);

    // Deep soft dissipating wake behind the wave
    rgb += uTrailColor * (trailMask * (0.72 + 0.38 * wakeNoise));
    // Warm incandescent shoulder behind the bright edge
    rgb += lerp(uTrailColor, uMidColor, 0.68) * (shoulderMask * 0.76);
    // Fiery ragged outer fringe licking outward
    rgb += lerp(uTrailColor, uMidColor, outerSerration) * (outerCorona * 0.92);
    // Main burning flame ridge
    rgb += uMidColor * (midCrest * (1.05 + 0.35 * nFine));
    // Blinding white-hot leading edge
    rgb += uCoreColor * (corePeak * (1.28 + 0.25 * nSizzle));

    float energy = max(max(corePeak * 1.15, midCrest * 0.95), max(outerCorona * 0.82, max(shoulderMask * 0.68, trailMask * 0.62)));
    float finalAlpha = saturate(energy) * centerSoft * uOpacity * baseA;

    // Premultiplied additive-friendly output for BlendState.AlphaBlend
    // (rgb already carries full emission brightness; lower alpha lets dark space breathe behind the trail!)
    float outAlpha = saturate(max(corePeak * 0.95, max(outerCorona * 0.45, trailMask * 0.42))) * centerSoft * uOpacity * baseA;
    return float4(rgb * (centerSoft * uOpacity * baseA), outAlpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
