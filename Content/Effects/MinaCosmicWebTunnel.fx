// Volumetric 3D Black Cosmic Web Wormhole Tunnel Shader (Mina Phase 3 Desperate).
// D3DCompiler effect target fx_2_0, pixel shader ps_3_0 (CompileMinaShaders.ps1 / d3dcompiler_47.dll).
sampler2D DummyTex : register(s0);

float uAspect;        // viewportWidth / viewportHeight
float uTime;          // Tunnel time in seconds
float uTravel;        // Forward Z travel distance along wormhole
float2 uParallax;     // Player star normalized position (-1..1) for real 3D parallax
float uBendScale;     // 0..1 organic tunnel bend amplitude
float uTubeSuction;   // 0..1 late-stage gravity pinch into black portal
float uHasFiniteEnd;  // > 0.5 when black portal approaches (physically terminates web!)
float uEndWorldZ;     // World Z coordinate where the wormhole physically ends
float uOpacity;       // 0..1 overall opacity

// 4-wide SIMD periodic value noise along X (cylinder circumference period = periodX -> ZERO atan2 seam, ~25 ps_3_0 slots!)
float PeriodicNoise(float2 p, float periodX, float invPeriodX)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);

    float2 ix = floor(frac(float2(i.x + 0.5, i.x + 1.5) * invPeriodX) * periodX);
    float4 px = frac(ix.xyxy * 0.1031 + 0.1731);
    float4 py = frac(float4(i.y, i.y, i.y + 1.0, i.y + 1.0) * 0.11369 + 0.3173);

    float4 d = px * (px + 33.33) + py * (py + 33.33);
    float4 h = frac((px + d) * (py + d) * 19.19);

    float2 row = lerp(h.xz, h.yw, f.x);
    return lerp(row.x, row.y, f.y);
}

// Evaluates one 3D volumetric cylindrical shell of the black cosmic web:
// returns filament + supercluster knot density (0..1)
float EvalCosmicWebShell(
    float2 p,
    float radius,
    float parMul,
    float zSpeedMul,
    float seedOff,
    float periodA,
    float invPeriodA,
    float periodB,
    float invPeriodB,
    float zScale)
{
    // True 3D multi-plane parallax + organic curved wormhole axis
    float2 bend = float2(
        sin(uTime * 1.55 + seedOff * 0.7) * 0.032,
        cos(uTime * 1.25 + seedOff * 0.9) * 0.024
    ) * uBendScale;
    float2 rel = p - uParallax * parMul - bend;

    float r = length(rel);
    float z = radius / max(r, 0.026);

    // Seamless cylindrical mapping: angle wraps by exact integer period -> ZERO seams!
    float ang = atan2(rel.y, rel.x);
    float ang01 = ang * 0.15915494 + 0.5;
    float uA = ang01 * periodA;
    float vA = (z * zScale) + (uTravel * zSpeedMul * zScale) + seedOff * 5.3;

    // Organic domain warp (1 vectorized noise + cylindrical harmonics -> living tangled filaments!)
    float wNoise = PeriodicNoise(float2(uA, vA * 0.85) + float2(1.7, seedOff), periodA, invPeriodA) - 0.5;
    float wTrigX = sin(ang * 2.0 + vA * 0.75 + seedOff) * 0.55;
    float wTrigY = cos(ang * 3.0 - vA * 0.62 + seedOff * 1.3) * 0.45;

    // Intersecting ridged multifractal filaments:
    // sharp ridges = web strands, ridge intersections = massive dark-matter supercluster knots!
    float n1 = PeriodicNoise(float2(uA + wNoise * 1.85 + wTrigX, vA + wNoise * 1.35 + wTrigY), periodA, invPeriodA);
    float n2 = PeriodicNoise(float2(ang01 * periodB - wNoise * 2.35 - wTrigY + 5.0, vA * 1.92 + wNoise * 1.20 + wTrigX + 11.7), periodB, invPeriodB);

    float ridge1 = saturate(1.0 - abs(n1 * 2.0 - 1.0));
    float ridge2 = saturate(1.0 - abs(n2 * 2.0 - 1.0));

    float r1_2 = ridge1 * ridge1;
    float r1_4 = r1_2 * r1_2;
    float r1_8 = r1_4 * r1_4;

    float r2_2 = ridge2 * ridge2;
    float r2_4 = r2_2 * r2_2;
    float r2_8 = r2_4 * r2_4;

    float mainStrands = r1_4 * ridge1 * 0.92 + r1_8 * 0.55;
    float fineCapillaries = r2_8 * (0.28 + 0.72 * r1_2) * 0.80;
    float knotBase = ridge1 * ridge2;
    float knots = (knotBase * knotBase * knotBase * knotBase) * 1.90;

    float density = saturate(mainStrands + fineCapillaries + knots);

    // 3D depth fog + clear crystal-white central flight corridor!
    float depthFog = exp(-max(0.0, z - 0.65) * 0.36);
    float corridorClear = smoothstep(0.085, 0.30, r);
    density *= depthFog * corridorClear;

    // Physical termination at the standing black portal (branchless, edge0 < edge1 for ps_3_0!)
    float endMask = 1.0 - smoothstep(uEndWorldZ - 2.20, uEndWorldZ + 0.40, uTravel + z);
    density *= lerp(1.0, endMask, step(0.5, uHasFiniteEnd));

    return density;
}

float4 CosmicWebPS(float2 uv : TEXCOORD0) : COLOR0
{
    float texMask = tex2D(DummyTex, uv).a;
    float op = saturate(uOpacity) * saturate(texMask);

    float2 p = (uv - 0.5) * float2(max(1.0, uAspect), 1.0);

    // Late-stage radial gravity pinch (active ONLY in the final ~32% of Black Portal entry!)
    float rOrig = length(p);
    float pinch = lerp(1.0, 0.66 + 0.34 * saturate(rOrig * 1.45), saturate(uTubeSuction));
    p *= pinch;

    // 3 VOLUMETRIC 3D DEPTH SHELLS (deep misty cavern -> mid web wall -> crisp foreground filaments!)
    float shFar  = EvalCosmicWebShell(p, 1.38, 0.055, 0.76, 3.1, 10.0, 0.1000000, 20.0, 0.0500000, 0.78);
    float shMid  = EvalCosmicWebShell(p, 0.86, 0.115, 0.96, 1.7, 12.0, 0.0833333, 24.0, 0.0416667, 0.92);
    float shNear = EvalCosmicWebShell(p, 0.50, 0.195, 1.18, 0.4, 14.0, 0.0714286, 28.0, 0.0357143, 1.08);

    // Atmospheric depth shading on crystal-white background:
    float3 col = float3(1.0, 1.0, 1.0);

    col = lerp(col, float3(0.50, 0.52, 0.57), saturate(shFar  * 0.52));
    col = lerp(col, float3(0.16, 0.17, 0.21), saturate(shMid  * 0.76));
    col = lerp(col, float3(0.02, 0.02, 0.035), saturate(shNear * 0.94));

    // Blinding crystal-white core light down the wormhole axis
    float coreGlow = exp(-dot(p, p) * 14.5) * (1.0 - 0.55 * saturate(uTubeSuction));
    col = lerp(col, float3(1.0, 1.0, 1.0), saturate(coreGlow * 0.82));

    return float4(col * op, op);
}

technique CosmicWebTunnel
{
    pass P0
    {
        PixelShader = compile ps_3_0 CosmicWebPS();
    }
}
