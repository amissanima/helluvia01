// The Zero Axiom — Dual-Phase Plasma Monolith Aura Shader (v19).
// Phase 1: Arterial Crimson Plasma | Phase 2 (uPhase2Mode > 0.5): Sapphire + Emerald Plasma.
// D3DCompiler target: fx_2_0, pixel shader: ps_3_0 (CompileZeroAxiomShader.ps1 / d3dcompiler_47.dll).
sampler2D DummyTex : register(s0);

float uTime;
float uOpacity;
float uBreakOpen;   // 0 = sealed monolith, 1 = fractured radiant gold core
float uRecoil;      // 0..1 parry recoil shock pulse
float uCastPulse;   // 0..1 attack cast surge
float uParryRatio;  // 0..1 filled parry progress
float uPhase2Mode;  // 0 = Phase 1 Crimson, 1 = Phase 2 Sapphire + Emerald
float2 uLookDir;    // Normalized direction toward player star

float2 Rotate2D(float2 v, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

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

float RingBand(float r, float targetR, float halfW)
{
    float d = abs(r - targetR) / max(0.0008, halfW);
    return exp(-d * d * 2.4);
}

float4 ZeroAxiomPS(float4 sampleColor : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float baseA = tex2D(DummyTex, uv).a;
    float op = saturate(uOpacity) * saturate(baseA);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 p = uv * 2.0 - 1.0;
    float r = length(p);
    float outerFade = 1.0 - smoothstep(0.75, 0.995, r);
    if (outerFade <= 0.001)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float ang = atan2(p.y, p.x + 0.00005);
    float brk = saturate(uBreakOpen);
    float rec = saturate(uRecoil);
    float castP = saturate(uCastPulse);
    float prog = saturate(uParryRatio);
    float p2 = saturate(uPhase2Mode);

    float2 dir = p / max(0.0005, r);
    float gazeDot = saturate(dot(dir, normalize(uLookDir + float2(0.0001, 0.0))));
    float gazeBeam = pow(gazeDot, 7.0) * smoothstep(0.14, 0.42, r) * (1.0 - smoothstep(0.55, 0.96, r));

    float2 rotA = Rotate2D(p, t * 0.26);
    float2 rotB = Rotate2D(p, -t * 0.34);
    float nA = Noise(rotA * 5.4 - dir * (t * 0.45));
    float nB = Noise(rotB * 10.2 + float2(nA * 1.6, -t * 0.38));
    float ridge = saturate(1.0 - abs(nB * 2.0 - 1.0));
    float caustic = ridge * ridge * ridge;

    float rays6 = pow(abs(cos(ang * 3.0 + t * 0.35)), 14.0);
    float rays12 = pow(abs(cos(ang * 6.0 - t * 0.55)), 24.0);
    float rayEnvelope = exp(-r * 2.50) * smoothstep(0.10, 0.26, r);
    float prismRays = (rays6 * 0.75 + rays12 * 0.55) * rayEnvelope * (0.80 + 0.48 * nA + 0.55 * castP);

    float rRing1 = 0.38 + brk * 0.06 + rec * 0.03;
    float rRing2 = 0.56 + brk * 0.09 + castP * 0.025;
    float rRing3 = 0.72 + brk * 0.06;

    float ring1 = RingBand(r, rRing1, 0.011) * (0.65 + 0.35 * sin(ang * 6.0 - t * 1.6));
    float ring2 = RingBand(r, rRing2, 0.0085) * (0.55 + 0.45 * sin(ang * 12.0 + t * 1.2));
    float tickPattern = pow(saturate(0.5 + 0.5 * cos(ang * 36.0 + t * 0.4)), 10.0);
    float ringTicks = RingBand(r, 0.64 + brk * 0.06, 0.024) * tickPattern * 0.75;
    float outerHair = RingBand(r, rRing3, 0.0065) * 0.48;

    float shockR = lerp(0.18, 0.86, 1.0 - rec);
    float shockRing = RingBand(r, shockR, 0.024) * rec * 1.35;

    float coreHalo = exp(-r * r * 6.5) * (0.98 + 0.35 * brk + 0.35 * castP);
    float wideMist = exp(-r * r * 2.30) * (0.34 + 0.30 * nA + 0.32 * caustic) * (1.0 + 0.35 * brk);

    float emMix = 0.5 + 0.5 * sin(ang * 3.0 + r * 6.0 - t * 1.4);
    float3 baseDeep   = lerp(float3(0.36, 0.02, 0.09), lerp(float3(0.03, 0.14, 0.42), float3(0.02, 0.30, 0.18), emMix * 0.65), p2);
    float3 baseMid    = lerp(float3(0.98, 0.11, 0.27), lerp(float3(0.12, 0.56, 1.00), float3(0.10, 0.94, 0.56), emMix * 0.48), p2);
    float3 baseBright = lerp(float3(1.00, 0.84, 0.88), lerp(float3(0.82, 0.96, 1.00), float3(0.84, 1.00, 0.92), emMix), p2);

    float3 goldDeep    = float3(0.82, 0.44, 0.06);
    float3 goldBright  = float3(1.00, 0.84, 0.36);
    float3 hotWhite    = float3(1.00, 0.98, 0.92);

    float goldMix = saturate(max(brk, rec * 0.88));
    float3 primaryCol   = lerp(baseMid, goldBright, goldMix);
    float3 secondaryCol = lerp(baseDeep, goldDeep, goldMix);
    float3 highlightCol = lerp(baseBright, hotWhite, goldMix);

    primaryCol = lerp(primaryCol, goldBright, prog * 0.24 * (0.5 + 0.5 * sin(t * 5.0 + r * 8.0)));

    float3 rgb = secondaryCol * (wideMist * 1.25 + caustic * exp(-r * 2.1) * 0.75);
    rgb += primaryCol * (coreHalo * 0.88 + prismRays * 1.18 + ring1 * 0.88 + ring2 * 0.72 + outerHair * 0.55 + gazeBeam * 0.78);
    rgb += highlightCol * (ringTicks * 0.75 + ring1 * 0.38 + shockRing * 1.15 + exp(-r * r * 24.0) * (0.58 + 0.55 * brk));

    float breakFracture = pow(abs(cos(ang * 3.0 - t * 0.9)), 28.0) * exp(-r * 1.8) * brk;
    rgb += goldBright * (breakFracture * 1.25);

    rgb *= outerFade * op;
    float lum = max(rgb.r, max(rgb.g, rgb.b));
    float alpha = saturate(lum * 0.85) * outerFade * op;

    return float4(rgb, alpha * 0.35);
}

technique ZeroAxiomCore
{
    pass P0
    {
        PixelShader = compile ps_3_0 ZeroAxiomPS();
    }
}
