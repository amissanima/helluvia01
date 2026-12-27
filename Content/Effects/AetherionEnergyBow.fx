// Aetherion - Procedural Unstable Trembling Energy Bow (True Recurve Arch) & Trembling Blue Plasma Cross.
// Compile via CompileAetherionShader_v49.ps1 (d3dcompiler_47.dll -> .fxb) or easyXNB (-> .xnb).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uDraw;      // 0..1 bowstring draw amount (Mode 0)
float uSummon;    // 0..1 materialization progress (Mode 0) or aura pulse (Mode 1)
float uSeed;
float uMode;      // 0 = Procedural Trembling Energy Bow, 1 = Trembling Blue Plasma Cross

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
    p = p * 2.07 + float2(7.3, 13.1);
    v += 0.30 * Noise(p);
    p = p * 2.03 + float2(15.7, 4.9);
    v += 0.16 * Noise(p);
    return v;
}

float SdSegment(float2 p, float2 a, float2 b)
{
    float2 pa = p - a;
    float2 ba = b - a;
    float h = saturate(dot(pa, ba) / max(0.0001, dot(ba, ba)));
    return length(pa - ba * h);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float2 p = coords * 2.0 - 1.0;

    float3 cDeepAbyss  = float3(0.02, 0.08, 0.36);
    float3 cElectric   = float3(0.06, 0.50, 1.00);
    float3 cBrightCyan = float3(0.34, 0.94, 1.00);
    float3 cPureWhite  = float3(0.96, 0.99, 1.00);

    if (uMode < 0.5)
    {
        // =================================================================
        // MODE 0: TRUE DEEP-CURVED TREMBLING ENERGY GREATBOW
        // +X = forward aim direction, Y = bow limb height (-1..+1)
        // =================================================================
        float summon = saturate(uSummon);
        float draw = saturate(uDraw);

        // Crisp high-frequency trembling micro-shake (keeps unmistakable bow silhouette!)
        float snap = floor(t * 36.0);
        float2 shake = (float2(Hash21(float2(snap, uSeed)), Hash21(float2(snap + 17.3, uSeed))) - 0.5) * (0.014 + 0.016 * draw);
        float2 q = p + shake;

        // Boiling plasma edge turbulence
        float nA = Fbm3(float2(q.x * 4.5 - t * 5.2 + uSeed, q.y * 5.5 + t * 4.0));
        float nB = Noise(float2(q.x * 11.0 + t * 12.0, q.y * 12.5 - t * 10.0 + uSeed));
        float jAmp = 0.032 + 0.022 * draw + 0.085 * (1.0 - summon);
        float2 w = q + float2(nA - 0.5, nB - 0.5) * jAmp;

        // Deep sweeping classic bow arch: forward belly (+0.44) -> sweeps deeply back to tips (-0.30..-0.44)!
        float limbHalfH = lerp(0.40, 0.86, summon);
        float ay = abs(w.y);
        float yn = saturate(ay / max(0.08, limbHalfH));
        float ynSafe = max(yn, 0.001);
        float flexBack = draw * 0.14 * (yn * yn);

        float bowX = 0.44 * cos(yn * 1.570796) - 0.34 * pow(ynSafe, 1.75) + 0.04 * pow(ynSafe, 5.0) - flexBack;
        float dx_dy = (-0.69115 * sin(yn * 1.570796) - 0.595 * pow(ynSafe, 0.75) + 0.20 * pow(ynSafe, 4.0) - draw * 0.28 * yn) / max(0.08, limbHalfH);
        float slopeScale = rsqrt(1.0 + dx_dy * dx_dy);

        float dLimb = length(float2((w.x - bowX) * slopeScale, max(0.0, ay - limbHalfH)));
        float limbThick = (0.035 - 0.016 * yn + 0.009 * exp(-pow((yn - 0.45) / 0.18, 2.0))) * (0.75 + 0.25 * summon);

        // Shimmering secondary unstable plasma contour ribbon hugging behind the limbs
        float bowX2 = bowX - 0.062 * (1.0 - 0.52 * yn) - 0.015 * sin(yn * 12.0 - t * 18.0);
        float dOuterArc = length(float2((w.x - bowX2) * slopeScale, max(0.0, ay - limbHalfH * 0.90)));

        // Stylized energy cross-notches near upper & lower tips (matching the classic energy bow prongs!)
        float ynNotch = 0.85;
        float notchY = limbHalfH * ynNotch;
        float notchX = 0.44 * cos(ynNotch * 1.570796) - 0.34 * pow(ynNotch, 1.75) + 0.04 * pow(ynNotch, 5.0) - draw * 0.14 * (ynNotch * ynNotch);
        float dNotchTop = SdSegment(w, float2(notchX - 0.085, -notchY + 0.028), float2(notchX + 0.085, -notchY - 0.028));
        float dNotchBot = SdSegment(w, float2(notchX - 0.085,  notchY - 0.028), float2(notchX + 0.085,  notchY + 0.028));
        float dNotch = min(dNotchTop, dNotchBot);

        // Taut energy bowstring: tipTop -> nockPt -> tipBot
        float tipX = -0.30 - draw * 0.14;
        float tipY = limbHalfH * 0.96;
        float2 tipTop = float2(tipX, -tipY);
        float2 tipBot = float2(tipX,  tipY);
        float2 nockPt = float2(lerp(tipX - 0.02, -0.78, draw), 0.0);

        float2 sw = q + float2(nB - 0.5, nA - 0.5) * (0.014 + 0.014 * draw);
        float dString = min(SdSegment(sw, tipTop, nockPt), SdSegment(sw, tipBot, nockPt));

        // Glowing energy arrow along the aim axis with sharp chevron arrowhead!
        float arrowTipX = lerp(0.50, 0.82, draw);
        float dShaft = SdSegment(sw, nockPt, float2(arrowTipX, 0.0));
        float dHeadA = SdSegment(sw, float2(arrowTipX, 0.0), float2(arrowTipX - 0.14, -0.072));
        float dHeadB = SdSegment(sw, float2(arrowTipX, 0.0), float2(arrowTipX - 0.14,  0.072));
        float dArrow = min(dShaft, min(dHeadA, dHeadB));
        float arrowMask = smoothstep(0.08, 0.25, draw);

        // Subtle grip diamond & tip stars (crisp, never a blinding blob!)
        float dGrip = length(float2((q.x - 0.44) * 1.4, q.y * 1.9));
        float gripGlow = exp(-dGrip * dGrip * 56.0) * summon * 0.72;
        float dTipFlare = min(length(q - tipTop), length(q - tipBot));
        float tipStar = exp(-dTipFlare * dTipFlare * 82.0) * summon * 0.85;

        // Intensity layers
        float limbCore = 1.0 - smoothstep(limbThick * 0.28, limbThick * 0.96, dLimb);
        float limbHalo = exp(-dLimb / max(0.015, limbThick * 2.55));
        float ghostRibbon = exp(-dOuterArc / 0.028) * 0.52 * summon;

        float notchCore = (1.0 - smoothstep(0.007, 0.020, dNotch)) * summon;
        float notchHalo = exp(-dNotch / 0.040) * 0.62 * summon;

        float strMask = smoothstep(0.18, 0.55, summon);
        float stringCore = (1.0 - smoothstep(0.005, 0.015, dString)) * strMask;
        float stringHalo = exp(-dString / 0.032) * 0.52 * strMask;

        float arrowCore = (1.0 - smoothstep(0.008, 0.022 + 0.008 * draw, dArrow)) * arrowMask;
        float arrowHalo = exp(-dArrow / (0.046 + 0.020 * draw)) * 0.72 * arrowMask;

        float crackle = pow(saturate(1.0 - abs(nB * 2.0 - 1.0)), 3.0);

        float3 rgb = cDeepAbyss * (limbHalo * 0.62 + ghostRibbon * 0.48);
        rgb += cElectric * (limbHalo * 1.05 + ghostRibbon * 0.90 + notchHalo * 0.95 + stringHalo * 0.85 + arrowHalo * 0.88 + gripGlow * 0.75);
        rgb += cBrightCyan * (limbCore * 1.18 + crackle * limbHalo * 1.15 + notchCore * 1.15 + stringCore * 1.08 + arrowCore * 1.22 + tipStar * 1.05);
        rgb += cPureWhite * (limbCore * limbCore * 1.05 + notchCore * 0.88 + stringCore * 0.92 + arrowCore * 1.15 + gripGlow * 0.85 + tipStar * 0.95);

        float quadFade = (1.0 - smoothstep(0.88, 1.0, abs(p.x))) * (1.0 - smoothstep(0.90, 1.0, abs(p.y)));
        float eA = max(max(limbCore, limbHalo * 0.84), max(ghostRibbon * 0.68, max(notchCore, notchHalo * 0.72)));
        float eB = max(max(stringCore, stringHalo * 0.66), max(arrowCore, arrowHalo * 0.78 + gripGlow + tipStar));
        float alpha = saturate(max(eA, eB) * quadFade) * op;
        return float4(rgb * alpha, alpha);
    }
    else
    {
        // =================================================================
        // MODE 1: TREMBLING BLUE PLASMA CROSS (RMB AURA TOTEM)
        // =================================================================
        float snap = floor(t * 32.0);
        float2 shake = (float2(Hash21(float2(snap, uSeed)), Hash21(float2(snap + 23.1, uSeed))) - 0.5) * 0.036;
        float2 q = p + shake;

        float n1 = Fbm3(float2(q.x * 4.5 + t * 3.2 + uSeed, q.y * 4.5 - t * 6.2));
        float n2 = Noise(float2(q.x * 11.0 - t * 9.5, q.y * 11.0 + t * 8.4 + uSeed));
        float2 w = q + float2(n1 - 0.5, n2 - 0.5) * 0.095;

        float dVert = SdSegment(w, float2(0.0, -0.78), float2(0.0, 0.78));
        float dHorz = SdSegment(w, float2(-0.56, -0.18), float2(0.56, -0.18));
        float dCross = min(dVert, dHorz);

        float dHeart = length(w - float2(0.0, -0.18));
        float heartGlow = exp(-dHeart * dHeart * 16.0);

        float thick = 0.072 + 0.014 * sin(t * 14.0 + uSeed);
        float crossCore = 1.0 - smoothstep(thick * 0.25, thick * 0.98, dCross);
        float crossHalo = exp(-dCross / (thick * 2.85));
        float crackle = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0)), 3.0);

        float3 rgb = cDeepAbyss * (crossHalo * 0.65);
        rgb += cElectric * (crossHalo * 1.15 + heartGlow * 0.85);
        rgb += cBrightCyan * (crossCore * 1.15 + crackle * crossHalo * 1.35 + heartGlow * 0.95);
        rgb += cPureWhite * (pow(crossCore, 2.0) * 1.10 + heartGlow * 1.15);

        float quadFade = (1.0 - smoothstep(0.84, 1.0, abs(p.x))) * (1.0 - smoothstep(0.84, 1.0, abs(p.y)));
        float alpha = saturate(max(crossCore * 0.98, max(crossHalo * 0.88, heartGlow * 0.92)) * quadFade) * op;
        return float4(rgb * alpha, alpha);
    }
}

technique AetherionEnergyBow
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
