// Deicide Death Cataclysm Beam — Volumetric 3D Crimson-Obsidian Energy & Black Lightning Shader.
// Compile via CompileDeicideShader.ps1 (d3dcompiler_47.dll -> DeicideDeathBeam.fxb) or easyXNB (-> .xnb).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uAspect;    // Beam length / visual width (e.g. ~3.7)
float uSeed;
float uSurge;     // 0..1 opening surge & impact overdrive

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

// Jagged animated lightning channel along flowU at lateral position v (-1..1).
// Returns float2(blackBoltCore, incandescentEdgeRim).
float2 EvalBlackLightningBolt(float flowU, float v, float centerOffset, float amp, float freq, float snapT, float seed)
{
    float seg = flowU * freq;
    float i0 = floor(seg);
    float fracSeg = frac(seg);

    // Piecewise-linear jagged vertices (true sharp angular lightning bends!)
    float j0 = (Hash21(float2(i0 + seed, snapT)) - 0.5) * 2.0;
    float j1 = (Hash21(float2(i0 + 1.0 + seed, snapT)) - 0.5) * 2.0;
    float jagged = lerp(j0, j1, fracSeg);

    // High-frequency micro-kink for authentic crackling plasma discharge
    float kSeg = flowU * (freq * 2.75);
    float ki = floor(kSeg);
    float k0 = (Hash21(float2(ki * 1.37 + seed + 19.1, snapT * 1.3)) - 0.5) * 2.0;
    float k1 = (Hash21(float2((ki + 1.0) * 1.37 + seed + 19.1, snapT * 1.3)) - 0.5) * 2.0;
    float micro = lerp(k0, k1, frac(kSeg)) * 0.28;

    float pathV = centerOffset + (jagged + micro) * amp;
    float d = abs(v - pathV);

    // Razor pitch-black core + blazing crimson-scarlet ionized edge outline
    float thickness = 0.022 + 0.016 * Hash21(float2(i0 * 2.1 + seed, snapT + 7.0));
    float blackCore = 1.0 - smoothstep(thickness * 0.45, thickness * 1.25, d);
    float rimGlow = exp(-d / max(0.012, thickness * 1.95)) * (1.0 - blackCore * 0.72);
    return float2(blackCore, rimGlow);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float u = coords.x;              // 0 at muzzle -> 1 at far tip
    float v = coords.y * 2.0 - 1.0;  // -1..+1 across beam width
    float av = abs(v);

    float aspect = clamp(uAspect, 1.5, 16.0);
    float flowU = u * aspect;

    // 1. Longitudinal silhouette: slight conical expansion near muzzle + ragged roaring tail at far tip
    float muzzleExpand = lerp(0.54, 1.0, smoothstep(0.0, 0.14, u));
    float farTaper = 1.0 - 0.34 * smoothstep(0.76, 1.0, u);
    float envStart = smoothstep(0.0, 0.022, u);
    float envEnd = 1.0 - smoothstep(0.86, 1.0, u);

    // 2. Deep 3D volumetric plasma layers (3 parallax scroll speeds -> real inner depth!)
    float2 warpCoord = float2(flowU * 1.35 - t * 6.8 + uSeed, v * 1.85);
    float warpA = Fbm3(warpCoord) - 0.5;
    float warpB = Noise(float2(flowU * 2.95 - t * 11.4 - uSeed, v * 3.8 + warpA * 1.5)) - 0.5;

    // Cylindrical 3D depth mapping (edges wrap smoothly around a dark abyssal cylinder)
    float radLimit = (0.76 + 0.18 * (warpA + 0.5)) * muzzleExpand * farTaper;
    float rNorm = av / max(0.12, radLimit);
    float cylZ = sqrt(saturate(1.0 - rNorm * rNorm));
    float outerMask = (1.0 - smoothstep(0.72, 1.02, rNorm)) * envStart * envEnd;
    float outerHalo = exp(-rNorm * rNorm * 2.65) * envStart * envEnd;

    // Deep recessed chamber layer (slowest scroll, darkest obsidian-burgundy cavities)
    float deepFlow = Fbm3(float2(flowU * 1.15 - t * 5.2 + uSeed * 1.7, v * 2.4 + warpA * 0.9));
    // Mid arterial plasma streams (spiral-sheared along cylinder)
    float midFlow = Fbm3(float2(flowU * 2.55 - t * 10.6 - uSeed, v * 4.2 + sin(flowU * 1.8 - t * 7.5) * 0.35 + warpA * 1.4));
    // Fast razor foreground filaments
    float fastRidge = saturate(1.0 - abs(Noise(float2(flowU * 5.2 - t * 17.5 + uSeed * 2.3, v * 7.5 + warpB * 2.2)) * 2.0 - 1.0));
    float fastFilaments = fastRidge * fastRidge * fastRidge;

    // Sculpted 3D inner ribs & pressurized energy rings rushing forward inside the beam
    float pressureWave = 0.5 + 0.5 * sin(flowU * 7.5 - t * 24.0 + warpA * 2.6);
    float pressureRibs = pow(pressureWave, 5.0) * cylZ * outerMask;

    // 3. PITCH-BLACK VOID LIGHTNING (3 jagged bolts + crackling capillary arcs tearing through the beam!)
    float snapFast = floor(t * 28.0);
    float snapMid = floor(t * 19.0);
    float waveCenterA = sin(flowU * 1.4 - t * 8.2 + uSeed) * 0.22 * muzzleExpand;
    float waveCenterB = -sin(flowU * 1.9 - t * 9.8 + uSeed * 2.1) * 0.26 * muzzleExpand;

    float2 boltA = EvalBlackLightningBolt(flowU - t * 2.2, v, waveCenterA, 0.24 * muzzleExpand, 3.2, snapFast, uSeed + 3.1);
    float2 boltB = EvalBlackLightningBolt(flowU - t * 2.8, v, waveCenterB, 0.28 * muzzleExpand, 4.1, snapMid, uSeed + 17.7);
    float2 boltCenter = EvalBlackLightningBolt(flowU - t * 3.4, v, 0.0, 0.14 * muzzleExpand, 5.2, snapFast + 11.0, uSeed + 41.3);

    float boltEnvelope = smoothstep(0.015, 0.09, u) * (1.0 - smoothstep(0.84, 0.99, u)) * (1.0 - smoothstep(0.85, 1.06, rNorm));
    float blackLightningCore = saturate(max(boltA.x, max(boltB.x, boltCenter.x * 0.92))) * boltEnvelope;
    float blackLightningRim = saturate(boltA.y * 1.05 + boltB.y * 0.95 + boltCenter.y * 0.85) * boltEnvelope;

    // Dark obsidian depth cavities carved into the outer shell for heavy menacing depth
    float darkCavity = smoothstep(0.42, 0.78, 1.0 - deepFlow) * smoothstep(0.18, 0.72, rNorm) * outerMask;

    // 4. Incandescent razor central seam (preserves the iconic Death Beam core structure!)
    float coreJitter = (warpB * 0.032) * muzzleExpand;
    float dCore = abs(v + coreJitter);
    float tightCore = exp(-pow(dCore / (0.042 * muzzleExpand + 0.008), 2.0)) * envStart * envEnd;
    float hotSpine = exp(-pow(dCore / (0.145 * muzzleExpand + 0.015), 2.0)) * envStart * envEnd;

    // 5. Pure Deep Crimson & Pitch-Black Palette (ZERO pastel pink!)
    float3 cObsidian    = float3(0.012, 0.000, 0.016);
    float3 cDeepBlood   = float3(0.360, 0.008, 0.032);
    float3 cArterial    = float3(0.890, 0.032, 0.072);
    float3 cFieryScarlet= float3(1.000, 0.270, 0.110);
    float3 cRazorCore   = float3(1.000, 0.780, 0.560);

    // Build volumetric depth color
    float3 volCol = lerp(cDeepBlood, cArterial, saturate(midFlow * 1.15 * cylZ + 0.12));
    volCol = lerp(volCol, cObsidian, darkCavity * 0.84);
    volCol += cArterial * (outerHalo * 0.42 + pressureRibs * 0.55);
    volCol += cFieryScarlet * (fastFilaments * cylZ * 0.82 + hotSpine * (0.72 + 0.35 * uSurge) + blackLightningRim * 1.25);
    volCol += cRazorCore * (tightCore * (1.20 + 0.35 * uSurge) + blackLightningRim * blackLightningRim * 0.42);

    // Carve pure pitch-black void lightning directly over the blazing plasma!
    float3 finalRgb = lerp(volCol, cObsidian, blackLightningCore * 0.985);

    // Solid opaque core + glowing translucent outer plasma + solid black lightning visibility
    float alpha = saturate(max(max(outerMask * 0.94, outerHalo * 0.78), max(blackLightningCore * 0.99, tightCore * 0.98))) * op;
    return float4(finalRgb * alpha, alpha);
}

technique DeicideDeathBeam
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
