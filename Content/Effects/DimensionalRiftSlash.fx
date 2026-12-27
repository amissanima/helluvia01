// Reusable Procedural Dimensional Rift / Spatial Tear Shader.
// Compile with Windows d3dcompiler_47.dll target fx_2_0, ps_3_0 (CompileMeleeShaders.ps1).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uOpenProgress;  // 0..1 rift opening phase (0 = razor thread, 1 = wide tear)
float uCollapse;      // 0..1 overload before detonation (white-hot core + jitter)
float uSeed;
float uAspect;        // Length / Width ratio of drawn quad (e.g. 4.5)

float3 uVoidColor;    // Deep abyss color inside the rift
float3 uEdgeColor;    // Primary neon edge color (cyan / indigo / crimson / gold)
float3 uCoreColor;    // White-hot rim core color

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
    p = p * 2.06 + float2(9.7, 5.3);
    v += 0.30 * Noise(p);
    p = p * 2.04 + float2(13.1, 17.7);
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
    float u = coords.x;              // 0..1 along rift length
    float v = coords.y * 2.0 - 1.0;  // -1..+1 across rift width
    float aspect = clamp(uAspect, 1.5, 14.0);

    // 1. Rift silhouette: needle tips at u=0 and u=1, wide opening at center
    float alongEnv = sin(u * 3.14159265);
    float tipPinch = pow(saturate(alongEnv), 0.72);

    // Jagged fracture along the rift spine (intensifies during collapse)
    float jitterTime = floor(t * (12.0 + 18.0 * uCollapse));
    float jagLow = (Noise(float2(u * aspect * 1.45 + uSeed, uSeed * 2.1)) - 0.5) * 0.24;
    float jagHigh = (Noise(float2(u * aspect * 4.20 - t * 2.2 + uSeed, jitterTime * 0.17)) - 0.5) * (0.08 + 0.14 * uCollapse);
    float vShifted = v + (jagLow + jagHigh) * tipPinch;
    float av = abs(vShifted);

    // 2. Inner abyss portal width
    float openW = lerp(0.03, 0.34, saturate(uOpenProgress)) * tipPinch;
    float edgeNoise = Fbm3(float2(u * aspect * 2.4 - t * 3.6 + uSeed, vShifted * 3.2 + t * 1.8));
    float raggedWidth = openW * (0.76 + 0.48 * edgeNoise);

    float innerMask = 1.0 - smoothstep(raggedWidth * 0.72, raggedWidth + 0.025, av);

    // 3. Swirling abyss nebula & stars inside the tear
    float2 voidUv = float2(u * aspect * 2.1 - t * 1.9 + uSeed, vShifted * 4.5 + t * 0.8);
    float nebula = Fbm3(voidUv);
    float starSample = Noise(float2(u * aspect * 14.0 + uSeed * 5.0, vShifted * 22.0 - t * 0.6));
    float stars = pow(smoothstep(0.78, 0.96, starSample), 2.5) * innerMask;

    float3 insideRgb = uVoidColor * (0.45 + 0.75 * nebula);
    insideRgb += uEdgeColor * (nebula * nebula * 0.38);
    insideRgb += uCoreColor * (stars * 1.45);

    // 4. Incandescent razor rim + outer plasma halo
    float distToRim = abs(av - raggedWidth);
    float razorRim = exp(-distToRim / max(0.014, 0.042 * tipPinch)) * tipPinch;
    float outerHalo = exp(-max(0.0, av - raggedWidth) / max(0.05, 0.24 * tipPinch)) * tipPinch;

    // Electric plasma veins racing along the tear border
    float ridge = saturate(1.0 - abs(Noise(float2(u * aspect * 5.8 - t * 9.5 + uSeed, av * 6.5)) * 2.0 - 1.0));
    float filaments = ridge * ridge * ridge * outerHalo;

    // Chromatic fringe shift on outer halo
    float3 chromaShiftCol = float3(uEdgeColor.b * 0.85, uEdgeColor.r * 0.45, uEdgeColor.g * 1.15);
    float3 rimRgb = uEdgeColor * (outerHalo * 0.72 + razorRim * 1.25 + filaments * 1.35);
    rimRgb += chromaShiftCol * (outerHalo * (1.0 - innerMask) * 0.36);
    rimRgb += uCoreColor * (pow(razorRim, 2.2) * (1.15 + 0.85 * uCollapse) + filaments * 0.65);

    // Overload flash during collapse
    float3 finalRgb = lerp(rimRgb, insideRgb + rimRgb * 0.85, innerMask);
    finalRgb = lerp(finalRgb, uCoreColor * 1.35, saturate(uCollapse * 0.75) * (innerMask + razorRim * 0.5));

    float endFade = smoothstep(0.0, 0.06, u) * (1.0 - smoothstep(0.94, 1.0, u));
    float alpha = saturate(max(innerMask * 0.96, max(razorRim * 0.95, outerHalo * 0.62))) * endFade * op;
    return float4(finalRgb * alpha, alpha);
}

technique DimensionalRiftSlash
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
