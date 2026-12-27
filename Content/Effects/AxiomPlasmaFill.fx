// The Zero Axiom — Living Crimson Plasma Fill & Sculpted Crystalline Needle Batch Shader (v7).
// D3DCompiler target: fx_2_0, pixel shader: ps_3_0 (CompileZeroAxiomShader.ps1 / d3dcompiler_47.dll).
sampler2D DummyTex : register(s0);

float uTime;
float2 uSizePx;      // Drawn quad dimensions in pixels (for crisp scale-independent edges & plasma flow)
float uSeed;         // Per-object visual seed
float uPulse;        // 0..1 energy surge (impact plane, bass hit, etc.)
float uInnerRatio;   // For PlasmaRing: innerSafeRadius / outerRadius
float uAlpha;        // 0..1 overall opacity
float uParryMode;    // > 0.5 enables diagonal golden chevron sheen inside parry barriers
float uNeedleSort;   // 0..1 local glitch / pixel-sort streak intensity on needles during bass hits!
float uPhase2Mode;   // 0 = Phase 1 (Crimson/White/Gold), 1 = Phase 2 (Sapphire/Emerald/Gold)

float3 uColorDark;
float3 uColorMid;
float3 uColorHot;
float3 uColorEdge;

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

void EvalPlasmaField(float2 worldPx, float t, float seed, out float body, out float vein, out float spark)
{
    float2 p = worldPx * 0.022 + float2(seed * 3.7, seed * 2.1);
    float n1 = Noise(p + float2(t * 0.65, -t * 0.95));
    float2 warp = float2(n1 - 0.5, Noise(p * 1.45 + float2(-t * 0.55, t * 0.85)) - 0.5);
    float n2 = Noise(p * 2.15 + warp * 2.35 + float2(0.0, -t * 1.45));

    float ridge = saturate(1.0 - abs(n2 * 2.0 - 1.0));
    float r2 = ridge * ridge;
    vein = r2 * r2;

    float n3 = Noise(p * 4.4 + warp * 1.4 + float2(t * 1.2, -t * 2.1));
    body = saturate(n1 * 0.52 + n2 * 0.48);
    spark = smoothstep(0.84, 0.97, n3) * (0.45 + 0.55 * n1);
}

// ============================================================================
// TECHNIQUE 1: PlasmaPanel (Corridor walls, staircases, Z-boxes, Golden Parry Barriers)
// ============================================================================
float4 PlasmaPanelPS(float4 sampleColor : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float texA = tex2D(DummyTex, uv).a;
    float op = saturate(uAlpha) * saturate(sampleColor.a) * saturate(texA);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float2 px = uv * max(uSizePx, float2(4.0, 4.0));
    float2 edgeDist = min(px, max(uSizePx, float2(4.0, 4.0)) - px);
    float dEdge = min(edgeDist.x, edgeDist.y);

    float body, vein, spark;
    EvalPlasmaField(px, t, uSeed, body, vein, spark);

    float sweep = 0.5 + 0.5 * sin(px.y * 0.045 - t * 4.2 + uSeed * 5.0);

    float3 col = lerp(uColorDark, uColorMid, smoothstep(0.16, 0.84, body + sweep * 0.14));
    col = lerp(col, uColorHot, saturate(vein * (0.85 + 0.35 * uPulse) + spark * 0.72));

    float innerGlow = exp(-dEdge * 0.18) * (0.58 + 0.35 * uPulse);
    float sharpRim = 1.0 - smoothstep(1.2, 2.6, dEdge);
    col += uColorMid * (innerGlow * 0.65);
    col = lerp(col, uColorEdge, saturate(sharpRim * 0.96));
    col += uColorHot * (sharpRim * 0.32 + uPulse * 0.25);

    if (uParryMode > 0.5)
    {
        float cx = abs(px.x - uSizePx.x * 0.5);
        float chev = abs(frac((px.y - cx * 1.15 - t * 46.0) / 44.0) - 0.5);
        float chevLine = 1.0 - smoothstep(0.04, 0.14, chev);
        col += uColorHot * (chevLine * 0.55);
    }

    float finalAlpha = saturate(0.84 + sharpRim * 0.16 + vein * 0.10) * op;
    return float4(col * finalAlpha, finalAlpha);
}

// ============================================================================
// TECHNIQUE 2: PlasmaRing (Z-Axis Rings)
// ============================================================================
float4 PlasmaRingPS(float4 sampleColor : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float texA = tex2D(DummyTex, uv).a;
    float op = saturate(uAlpha) * saturate(sampleColor.a) * saturate(texA);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float2 centered = (uv - 0.5) * 2.0;
    float rNorm = length(centered);
    float outerR = 0.92;
    float innerR = clamp(uInnerRatio, 0.08, 0.86) * outerR;

    float aa = 0.016;
    float insideOuter = 1.0 - smoothstep(outerR - aa, outerR + aa, rNorm);
    float outsideInner = smoothstep(innerR - aa, innerR + aa, rNorm);
    float bandMask = insideOuter * outsideInner;

    float dOuter = abs(rNorm - outerR);
    float dInner = abs(rNorm - innerR);
    float dMin = min(dOuter, dInner);
    float edgeGlow = exp(-dMin * 26.0) * (0.75 + 0.35 * uPulse);
    float razorEdge = 1.0 - smoothstep(0.006, 0.020, dMin);

    if (bandMask <= 0.002 && edgeGlow <= 0.015)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 worldPx = centered * (uSizePx * 0.5);
    float body, vein, spark;
    EvalPlasmaField(worldPx, t, uSeed, body, vein, spark);

    float3 interior = lerp(uColorDark, uColorMid, smoothstep(0.18, 0.85, body));
    interior = lerp(interior, uColorHot, saturate(vein * (0.90 + 0.30 * uPulse) + spark * 0.70));

    float3 col = interior * bandMask;
    col += uColorMid * (edgeGlow * 0.70);
    col = lerp(col, uColorEdge, saturate(razorEdge * 0.95));
    col += uColorHot * (razorEdge * 0.30 + uPulse * 0.25 * bandMask);

    float finalAlpha = saturate(bandMask * 0.82 + razorEdge * 0.95 + edgeGlow * 0.32) * op;
    return float4(col * finalAlpha, finalAlpha);
}

// ============================================================================
// TECHNIQUE 3: PlasmaNeedleBatch — Sculpted Crystalline Spear-Needles (NOT triangles!)
// Draws 600+ ornate plasma needles in 1 single GPU batch with optional local PixelSort glitch!
// sampleColor channels:
//   r = pulse/heat (0..1)
//   g = colorMode: 0.0 = Crimson Plasma, 0.5 = Pristine White, 1.0 = Imperial Gold (Parryable)
//   b = per-needle random seed (0..1)
//   a = alpha (0..1)
// Quad space: x in [-1..+1] (tail at -0.92, faceted shoulder at -0.18, razor point at +0.92).
// ============================================================================
float4 PlasmaNeedleBatchPS(float4 sampleColor : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float texA = tex2D(DummyTex, uv).a;
    float op = saturate(sampleColor.a) * saturate(texA);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float heat = saturate(sampleColor.r);
    // 4-level mode encoding in sampleColor.g:
    //   0/255 (0.00) = Primary (P1 Crimson / P2 Sapphire)
    //  85/255 (0.33) = Secondary (P1 White / P2 Emerald)
    // 170/255 (0.67) = Imperial Gold (Parryable)
    // 255/255 (1.00) = Radiant Healing Green (Parryable +8% HP)
    float mode = sampleColor.g;
    float isSecondary = smoothstep(0.16, 0.28, mode) * (1.0 - smoothstep(0.42, 0.54, mode));
    float isGold      = smoothstep(0.50, 0.62, mode) * (1.0 - smoothstep(0.76, 0.88, mode));
    float isHeal      = smoothstep(0.84, 0.95, mode);
    float seed = sampleColor.b * 23.7;
    float t = fmod(uTime, 240.0);

    // Optional local PixelSort axial smear on bass hits (uNeedleSort > 0)
    float sortAmt = saturate(uNeedleSort);
    float2 q = uv * 2.0 - 1.0;
    if (sortAmt > 0.005)
    {
        float band = floor((uv.y + seed) * 14.0);
        float jitter = (Hash21(float2(band, floor(t * 28.0) + seed)) - 0.5) * 0.44 * sortAmt;
        q.x += jitter;
    }

    float x = q.x;
    float ay = abs(q.y);

    // Sculpted asymmetric crystalline needle profile (NOT a triangle):
    // Widest faceted shoulder sits at x = -0.18; front tapers smoothly to a keen needle point (+0.92),
    // rear tapers to a sleek quill tail (-0.92), with a subtle diamond notch flare at the shoulder!
    float shoulderX = -0.18;
    float frontT = saturate((x - shoulderX) / (0.92 - shoulderX));
    float rearT  = saturate((shoulderX - x) / (shoulderX + 0.92));

    // Slightly convex blade edge in front + sleek concave quill in back
    float frontW = pow(1.0 - frontT, 1.18) * 0.56;
    float rearW  = pow(1.0 - rearT,  1.45) * 0.56;
    float collarFlare = exp(-pow((x - shoulderX) / 0.13, 2.0)) * 0.16;
    float profileW = ((x >= shoulderX) ? frontW : rearW) + collarFlare;

    float inBoundsX = smoothstep(-0.95, -0.88, x) * (1.0 - smoothstep(0.89, 0.95, x));
    float dSide = ay - profileW;
    float bodyMask = (1.0 - smoothstep(-0.04, 0.045, dSide)) * inBoundsX;

    // Gentle glowing plasma aura hugging the sculpted needle
    float dEnd = max(max(0.0, -0.92 - x), max(0.0, x - 0.92));
    float dOut = max(max(0.0, dSide), dEnd * 1.45);
    float halo = exp(-dOut * 6.8) * (0.50 + 0.24 * isGold + 0.34 * isHeal + 0.18 * heat + 0.25 * sortAmt);

    if (bodyMask <= 0.002 && halo <= 0.015)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Living flowing plasma inside the needle shaft
    float2 pUv = float2(x * 3.8 - t * 4.4 + seed, q.y * 4.0 + seed * 0.5);
    float n1 = Noise(pUv);
    float n2 = Noise(pUv * 2.15 + float2(n1 * 1.45, -t * 2.0));
    float ridge = saturate(1.0 - abs(n2 * 2.0 - 1.0));
    float vein = ridge * ridge * ridge;

    // Razor luminous spine + faceted bevel shading (top/bottom half slight contrast -> 3D crystal feel!)
    float spine = exp(-ay * ay * 54.0) * smoothstep(-0.82, 0.85, x) * bodyMask;
    float collarGem = exp(-((x - shoulderX) * (x - shoulderX) * 42.0 + ay * ay * 28.0)) * bodyMask;
    float rim = (1.0 - smoothstep(0.0, 0.13, abs(dSide))) * inBoundsX;
    float bevel = lerp(0.84, 1.12, step(0.0, q.y));

    // Phase 1: Crimson / White / Gold | Phase 2 (uPhase2Mode > 0.5): Sapphire / Emerald / Gold
    float p2 = saturate(uPhase2Mode);

    float3 m0Dark = lerp(float3(0.20, 0.015, 0.055), float3(0.02, 0.09, 0.26), p2);
    float3 m0Mid  = lerp(lerp(float3(0.95, 0.09, 0.25), float3(1.00, 0.24, 0.22), heat),
                         lerp(float3(0.10, 0.52, 1.00), float3(0.24, 0.78, 1.00), heat), p2);
    float3 m0Hot  = lerp(float3(1.00, 0.84, 0.89), float3(0.82, 0.97, 1.00), p2);

    float3 m1Dark = lerp(float3(0.28, 0.34, 0.44), float3(0.02, 0.20, 0.10), p2);
    float3 m1Mid  = lerp(float3(0.92, 0.96, 1.00), lerp(float3(0.08, 0.90, 0.50), float3(0.30, 1.00, 0.68), heat), p2);
    float3 m1Hot  = lerp(float3(1.00, 1.00, 1.00), float3(0.86, 1.00, 0.92), p2);

    float3 darkCol = lerp(m0Dark, m1Dark, isSecondary);
    float3 midCol  = lerp(m0Mid,  m1Mid,  isSecondary);
    float3 hotCol  = lerp(m0Hot,  m1Hot,  isSecondary);

    darkCol = lerp(darkCol, float3(0.36, 0.20, 0.02), isGold);
    midCol  = lerp(midCol,  float3(1.00, 0.80, 0.24), isGold);
    hotCol  = lerp(hotCol,  float3(1.00, 0.99, 0.86), isGold);

    // Radiant Life-Green Healing Needle (vivid lime-spring glow, unmistakably distinct even in Phase 2!)
    darkCol = lerp(darkCol, float3(0.04, 0.34, 0.06), isHeal);
    midCol  = lerp(midCol,  float3(0.26, 1.00, 0.32), isHeal);
    hotCol  = lerp(hotCol,  float3(0.94, 1.00, 0.90), isHeal);

    float3 fill = lerp(darkCol, midCol, smoothstep(0.16, 0.84, n1 * 0.55 + n2 * 0.45)) * bevel;
    fill = lerp(fill, hotCol, saturate(vein * 0.82 + spine * 0.92 + collarGem * 0.85));

    float3 col = fill * bodyMask;
    col += midCol * (halo * 0.82);
    col = lerp(col, hotCol, saturate(rim * 0.86));

    float finalAlpha = saturate(bodyMask * 0.96 + rim * 0.92 + halo * 0.44) * op;
    return float4(col * finalAlpha, finalAlpha);
}

technique PlasmaPanel
{
    pass P0
    {
        PixelShader = compile ps_3_0 PlasmaPanelPS();
    }
}

technique PlasmaRing
{
    pass P0
    {
        PixelShader = compile ps_3_0 PlasmaRingPS();
    }
}

technique PlasmaNeedleBatch
{
    pass P0
    {
        PixelShader = compile ps_3_0 PlasmaNeedleBatchPS();
    }
}
