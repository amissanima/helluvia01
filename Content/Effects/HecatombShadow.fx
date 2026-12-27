// HecatombShadow.fx (v53) - Seamless Flowing Liquid Shadow Shaders with Dimensional Rift-Tear Emergence
// Compile via CompileHecatombShader_v53.ps1 (d3dcompiler_47.dll -> .fxb) or easyXNB (-> .xnb).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uIntensity;
float uSeed;
float uAspect;
float uProgress; // 0..1 dimensional rift-tear opening/closing progress (used by Wall)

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

float Fbm2(float2 p)
{
    float v = 0.62 * Noise(p);
    v += 0.38 * Noise(p * 2.07 + float2(7.3, 13.1));
    return v;
}

float Fbm3(float2 p)
{
    float v = 0.54 * Noise(p);
    p = p * 2.05 + float2(7.3, 13.1);
    v += 0.30 * Noise(p);
    p = p * 2.03 + float2(15.7, 4.9);
    v += 0.16 * Noise(p);
    return v;
}

// Fast domain-warped flowing liquid shadow (~255 ALU, strictly safe for ps_3_0 512-slot budget)
float FlowingShadow(float2 uv, float t, float seed, out float detailOut)
{
    float2 q = float2(
        Fbm2(uv + float2(t * 0.70 + seed, -t * 0.46)),
        Fbm2(uv + float2(-t * 0.56 + 5.2, t * 0.80 + seed))
    );
    detailOut = q.x * 0.5 + q.y * 0.5;
    return Fbm3(uv + 1.85 * q + float2(-t * 0.90, t * 0.52));
}

// =========================================================================
// TECHNIQUE 1: Wall - Silky Dimensional Rift-Tear & Flowing Liquid Shadow Wall
// =========================================================================
float4 WallPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float op = saturate(uOpacity) * tex2D(uImage0, coords).a;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float inten = saturate(uIntensity);
    float prog = saturate(uProgress);
    if (prog <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Keep noise well-proportioned so shadow plumes curl like real liquid ink smoke
    float yScale = clamp(1.0 / max(0.18, uAspect), 1.4, 3.2);
    float2 flowUv = float2(coords.x * 3.8 - t * 1.85, coords.y * yScale * 2.35 + t * 0.55);
    float fDetail;
    float f1 = FlowingShadow(flowUv, t * 1.15, uSeed, fDetail);

    // STRICT quad-safe fade well inside borders -> ZERO clipped/jagged rectangle edges EVER!
    float quadSafeX = smoothstep(0.0, 0.24, coords.x) * smoothstep(1.0, 0.72, coords.x);
    float quadSafeY = smoothstep(0.0, 0.11, coords.y) * smoothstep(1.0, 0.89, coords.y);

    // 1. Vertical rift-tear ripping open from center (y=0.5) outward to top & bottom!
    float tearSpan = 0.025 + 0.455 * smoothstep(0.0, 0.68, prog);
    float dy = abs(coords.y - 0.5);
    float vTear = smoothstep(tearSpan + 0.10, max(0.0, tearSpan - 0.07), dy + (f1 - 0.5) * 0.08) * quadSafeY;

    // Blazing crimson-white tearing sparks racing at the upper & lower tear tips during opening
    float openingMask = smoothstep(0.0, 0.08, prog) * (1.0 - smoothstep(0.62, 0.94, prog));
    float2 tipVec = float2((coords.x - 0.42) * 3.6, (dy - tearSpan) * 5.2);
    float tipFlare = exp(-dot(tipVec, tipVec) * 5.5) * openingMask * quadSafeY * quadSafeX;

    // 2. Horizontal split: razor-thin glowing crack -> wide billowing abyssal shadow curtain!
    float wOpen = smoothstep(0.20, 1.0, prog);
    float spineX = 0.42 + (f1 - 0.5) * (0.04 + 0.13 * wOpen);
    float dx = coords.x - spineX;

    // Both back and front edges billow softly; front (+dx) spills extra plumes forward toward player
    float halfWBack  = 0.026 + 0.23 * wOpen;
    float halfWFront = 0.036 + 0.42 * wOpen;
    float halfW = (dx >= 0.0) ? halfWFront : halfWBack;

    float normDist = abs(dx) / max(0.02, halfW);
    float plumeWarp = (f1 - 0.44) * (0.82 * wOpen) + (fDetail - 0.5) * (0.36 * wOpen);

    // Layer A: Velvety, smoothly-feathered outer smoke mist (NO binary jagged cutoff!)
    float smokeField = saturate(1.0 - normDist * 0.86 + plumeWarp);
    float outerSmoke = pow(smoothstep(0.0, 0.92, smokeField), 1.45) * vTear * quadSafeX;

    // Layer B: Pure pitch-black abyssal ink core inside the mist
    float coreField = saturate(1.0 - normDist * 1.40 + (f1 - 0.48) * (0.52 * wOpen));
    float voidCore = smoothstep(0.10, 0.68, coreField) * vTear * quadSafeX;

    // Layer C: Burning spatial crack during charge + glowing crimson-violet rim & veins when open
    float slitGlow = exp(-pow(dx / (0.018 + 0.012 * wOpen), 2.0)) * (1.0 - 0.74 * wOpen) * vTear * quadSafeX;
    float rimBand = smoothstep(0.07, 0.45, outerSmoke) * (1.0 - smoothstep(0.32, 0.82, voidCore));
    float vein = pow(saturate(1.0 - abs(f1 * 2.0 - 1.0)), 5.0) * outerSmoke * (0.48 + 0.52 * inten);

    float3 cVoidInk    = float3(0.010, 0.002, 0.018);
    float3 cDeepViolet = float3(0.34, 0.05, 0.62);
    float3 cCrimson    = float3(0.96, 0.07, 0.24);
    float3 cHotCore    = float3(1.00, 0.88, 0.92);

    float violetAmt = saturate(rimBand * (0.95 + 0.45 * fDetail) + vein * 0.55);
    float3 col = lerp(cVoidInk, cDeepViolet, violetAmt);

    float crimsonAmt = saturate(rimBand * smoothstep(0.42, 0.82, fDetail) * 0.95 + vein * 0.85 + slitGlow * 0.95 + tipFlare * 0.95);
    col = lerp(col, cCrimson, crimsonAmt);

    float hotAmt = saturate(slitGlow * 0.90 + tipFlare * 0.95 + pow(vein, 1.8) * 0.65);
    col = lerp(col, cHotCore, hotAmt);

    // Keep the inner abyss truly pitch-black except where blazing veins or the initial slit cut through
    float darkSuppress = voidCore * (1.0 - saturate(slitGlow * 0.95 + vein * 0.55));
    col = lerp(col, cVoidInk, darkSuppress * 0.86);

    float alpha = saturate(max(outerSmoke * 0.92, voidCore * 0.98) + slitGlow * 0.72 + tipFlare * 0.90) * op;
    return float4(col * alpha, alpha);
}

// =========================================================================
// TECHNIQUE 2: Spear - Accelerating Dark Cross-Spear Flowing Shadow Volume
// =========================================================================
float4 SpearPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float op = saturate(uOpacity) * tex2D(uImage0, coords).a;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float inten = saturate(uIntensity);
    float2 p = coords * 2.0 - 1.0;

    float2 uv = float2(p.x * 2.4 - t * (3.2 + 4.8 * inten), p.y * 3.0 + uSeed);
    float fDetail;
    float f = FlowingShadow(uv, t * (1.35 + 1.35 * inten), uSeed, fDetail);

    float tipMask = smoothstep(1.0, 0.14, p.x) * smoothstep(-1.0, -0.24, p.x);
    float halfW = lerp(0.10, 0.46, saturate((0.88 - p.x) * 0.62));
    float crossFlare = exp(-pow((p.x + 0.14) / 0.16, 2.0)) * 0.58;
    float widthEnv = halfW + crossFlare;

    float warpY = abs(p.y + (f - 0.5) * (0.30 + 0.16 * inten));
    float lanceMask = smoothstep(widthEnv, widthEnv * 0.18, warpY) * tipMask;

    float shaft = exp(-pow(p.y / (0.075 + 0.03 * inten), 2.0)) * smoothstep(-0.88, -0.40, p.x) * smoothstep(0.98, 0.55, p.x);
    float guard = exp(-pow((p.x + 0.14) / 0.065, 2.0)) * exp(-pow(p.y / 0.58, 2.0));
    float crossCore = saturate(shaft + guard * 0.92);

    float shadowShell = smoothstep(0.12, 0.66, lanceMask + (f - 0.44) * 0.34);
    float rim = smoothstep(0.10, 0.44, shadowShell) * (1.0 - smoothstep(0.50, 0.86, shadowShell));

    float3 cVoidInk    = float3(0.014, 0.003, 0.024);
    float3 cDeepViolet = float3(0.28, 0.04, 0.50);
    float3 cCrimson    = float3(0.95, 0.08, 0.24);
    float3 cHotCore    = float3(1.00, 0.86, 0.90);

    float3 col = lerp(cVoidInk, cDeepViolet, saturate(rim * 1.45 + f * 0.35));
    col = lerp(col, cCrimson, saturate(rim * (0.78 + 0.45 * inten) + crossCore * 0.72 + fDetail * 0.28 * inten));
    col = lerp(col, cHotCore, pow(crossCore, 2.3) * (0.55 + 0.45 * inten));

    float alpha = saturate(shadowShell * 0.95 + crossCore * 0.65) * op;
    return float4(col * alpha, alpha);
}

// =========================================================================
// TECHNIQUE 3: Vortex - Swirling Flowing Shadow Maelstrom (Charge & Blast)
// =========================================================================
float4 VortexPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float op = saturate(uOpacity) * tex2D(uImage0, coords).a;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float inten = saturate(uIntensity);
    float2 p = coords * 2.0 - 1.0;

    float r = length(p);
    float ang = atan2(p.y, p.x);
    float swirlAng = ang + (2.5 / (r + 0.32)) - t * (2.6 + 2.2 * inten);

    float2 polUv = float2(cos(swirlAng) * (r * 3.0), sin(swirlAng) * (r * 3.0)) + float2(t * 0.8, -t * 0.7);
    float fDetail;
    float f = FlowingShadow(polUv, t * 1.25, uSeed, fDetail);

    float outerFade = smoothstep(1.0, 0.26, r + (f - 0.5) * 0.36);
    float tentacleRing = smoothstep(0.22, 0.72, f * 0.76 + fDetail * 0.36) * outerFade;
    float eclipseRim = exp(-pow((r - lerp(0.32, 0.46, inten)) / 0.10, 2.0)) * (0.65 + 0.55 * fDetail);
    float darkHeart = smoothstep(0.46, 0.14, r) * (0.96 - 0.18 * inten);

    float3 cVoidInk    = float3(0.012, 0.003, 0.022);
    float3 cDeepViolet = float3(0.28, 0.04, 0.50);
    float3 cCrimson    = float3(0.95, 0.08, 0.24);
    float3 cHotCore    = float3(1.00, 0.86, 0.90);

    float3 col = lerp(cVoidInk, cDeepViolet, saturate(tentacleRing * 0.95));
    col = lerp(col, cCrimson, saturate(eclipseRim * (0.95 + 0.35 * inten) + tentacleRing * fDetail * 0.42));
    col = lerp(col, cHotCore, pow(saturate(eclipseRim * fDetail), 2.0) * 0.82);
    col = lerp(col, cVoidInk * 0.5, darkHeart * (1.0 - eclipseRim * 0.65));

    float alpha = saturate(max(tentacleRing * 0.92, darkHeart) + eclipseRim * 0.78) * outerFade * op;
    return float4(col * alpha, alpha);
}

// =========================================================================
// TECHNIQUE 4: Mantle - Rising Flowing Shadow Cloak Behind Each Legion Clone
// =========================================================================
float4 MantlePS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float op = saturate(uOpacity) * tex2D(uImage0, coords).a;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float inten = saturate(uIntensity);
    float2 p = coords * 2.0 - 1.0;

    float2 uv = float2(p.x * 2.8 + uSeed, p.y * 2.6 + t * 2.6);
    float fDetail;
    float f = FlowingShadow(uv, t * 1.35, uSeed, fDetail);

    float2 q = float2(p.x * 1.25, p.y * 0.95);
    float r = length(q + float2(0.0, 0.08));
    float mantle = smoothstep(0.92, 0.24, r + (f - 0.5) * 0.44);
    float rim = smoothstep(0.12, 0.46, mantle) * (1.0 - smoothstep(0.54, 0.88, mantle));

    float3 cVoidInk    = float3(0.014, 0.003, 0.024);
    float3 cDeepViolet = float3(0.28, 0.05, 0.52);
    float3 cCrimson    = float3(0.95, 0.08, 0.24);
    float3 cHotCore    = float3(1.00, 0.86, 0.90);

    float3 col = lerp(cVoidInk, cDeepViolet * 1.15, saturate(rim * 1.35 + f * 0.30));
    col = lerp(col, cCrimson, saturate(rim * (0.82 + 0.55 * inten) + smoothstep(0.60, 0.88, f) * 0.45 * inten));
    col = lerp(col, cHotCore, rim * inten * smoothstep(0.64, 0.90, f) * 0.65);

    float alpha = saturate(mantle * 0.92 + rim * 0.36) * op;
    return float4(col * alpha, alpha);
}

technique Wall
{
    pass P0
    {
        PixelShader = compile ps_3_0 WallPS();
    }
}

technique Spear
{
    pass P0
    {
        PixelShader = compile ps_3_0 SpearPS();
    }
}

technique Vortex
{
    pass P0
    {
        PixelShader = compile ps_3_0 VortexPS();
    }
}

technique Mantle
{
    pass P0
    {
        PixelShader = compile ps_3_0 MantlePS();
    }
}
