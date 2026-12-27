// Semi-Opaque Crimson-Shadow Sweeping Arc & Inner Veil Shader (v2: Silky Crescent Tips & Seamless Fade).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uCurrentAngle;  // Radians: leading edge of the swing
float uSwingDir;      // +1 or -1
float uArcLength;     // Radians of trail arc (up to ~6.2)
float uEllipseRot;    // Plane rotation in radians
float uScaleY;        // 2.5D perspective squash (0.18..1.0)
float uInnerStrength; // 0..1 visibility of dimmer shadow-crimson trails between player and outer edge
float uSeed;

float3 uVoidColor;    // Pitch-black shadow ink
float3 uCrimsonColor; // Rich arterial crimson
float3 uCoreColor;    // Pale rose-white leading edge glint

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
    float2 p = coords * 2.0 - 1.0;

    // 1. Обратное преобразование из 2.5D-плоскости в локальный круг взмаха
    float2 local = Rotate2D(p, -uEllipseRot);
    float safeSy = clamp(uScaleY, 0.18, 1.0);
    float2 circleP = float2(local.x, local.y / safeSy);

    float r = length(circleP);
    if (r >= 1.03 || r <= 0.04)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 2. Безупречная обёртка угла через frac() — НИКОГДА не ломается на больших/отрицательных углах!
    float worldAng = atan2(circleP.y, circleP.x) + uEllipseRot;
    float dirSign = (uSwingDir >= 0.0) ? 1.0 : -1.0;
    float rawDelta = (uCurrentAngle - worldAng) * dirSign;
    float delta = frac(rawDelta * 0.159154943) * 6.2831853;

    // Мягкий крошечный вынос вперёд за ведущее остриё (-0.10 рад), чтобы убрать любую жёсткую радиальную границу!
    float aheadDist = 6.2831853 - delta;
    float isAhead = step(6.14, delta);
    float arcLen = clamp(uArcLength, 0.45, 6.24);
    float arcFrac = (isAhead > 0.5) ? (-aheadDist / arcLen) : (delta / arcLen);
    if (arcFrac > 1.02 || arcFrac < -0.05)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 3. Шёлковая огибающая: плавный клиновидный вход у острия + длинное бархатное растворение хвоста!
    float headEnvelope = smoothstep(-0.04, 0.14, arcFrac);
    float headPinch = smoothstep(-0.02, 0.22, arcFrac);
    float tailDissolve = pow(saturate(1.0 - max(0.0, arcFrac)), 2.05) * smoothstep(1.0, 0.72, arcFrac);
    float arcEnv = headEnvelope * tailDissolve;
    if (arcEnv <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 4. Живой дымно-теневой шум, бегущий по дуге (без швов через unitDir)
    float2 unitDir = circleP / max(0.001, r);
    float safeFrac = max(0.0, arcFrac);
    float2 flowUv = unitDir * (3.0 + r * 2.1) + float2(safeFrac * 4.2 - t * 3.8 + uSeed, r * 4.8 - t * 1.3);
    float n1 = Fbm3(flowUv);
    float n2 = Noise(unitDir * 7.2 + float2(safeFrac * 7.8 - t * 6.2 - uSeed, r * 10.5));
    float silkStripes = 0.5 + 0.5 * sin(r * 26.0 - safeFrac * 8.5 - t * 8.0 + n1 * 3.0);

    // 5. ВНЕШНИЙ ПОЛУПЛОТНЫЙ БАГРОВО-ТЕНЕВОЙ ПОЛУМЕСЯЦ (сужается к обоим концам в острый серп!)
    float widthPinch = lerp(0.28, 1.0, headPinch) * lerp(0.35, 1.0, smoothstep(1.0, 0.45, safeFrac));
    float innerEdgeR = lerp(0.91, 0.62, widthPinch);
    float outerR = 0.985 - 0.045 * (1.0 - n1);
    float outerBand = smoothstep(innerEdgeR - 0.06, innerEdgeR + 0.12, r) * (1.0 - smoothstep(outerR - 0.09, outerR + 0.02, r));
    float shadowCore = smoothstep(innerEdgeR + 0.04, innerEdgeR + 0.18, r) * (1.0 - smoothstep(0.91, 0.99, r)) * (0.65 + 0.35 * n1);

    // Острая светящаяся кромка плавно нарастает от острия и мягко тает в хвост (никакого резкого обруба!)
    float edgeLongEnv = smoothstep(-0.01, 0.16, arcFrac) * pow(saturate(1.0 - safeFrac), 1.65);
    float razorEdge = exp(-pow((r - 0.935) / lerp(0.018, 0.032, widthPinch), 2.0)) * (0.72 + 0.28 * n2) * edgeLongEnv;

    // 6. ВНУТРЕННИЕ ПРИГЛУШЁННЫЕ ТРЕЙЛЫ МЕЖДУ ИГРОКОМ И ОСНОВНЫМ ТРЕЙЛОМ
    float innerZone = smoothstep(0.12, 0.26, r) * (1.0 - smoothstep(0.58, 0.78, r));
    float innerRibbonA = exp(-pow((r - 0.48 - (n1 - 0.5) * 0.07) / 0.070, 2.0));
    float innerRibbonB = exp(-pow((r - 0.28 - (n2 - 0.5) * 0.05) / 0.060, 2.0));
    float innerMist = innerZone * (0.30 + 0.45 * n1) * (0.55 + 0.45 * silkStripes);
    float innerMask = saturate(innerMist * 0.55 + (innerRibbonA * 0.72 + innerRibbonB * 0.50) * (0.55 + 0.45 * n2))
        * saturate(uInnerStrength) * headPinch;

    // 7. Итоговый цвет и полуплотная прозрачность
    float3 outerCol = lerp(uVoidColor, uCrimsonColor, saturate(n1 * 0.60 + silkStripes * 0.34));
    outerCol = lerp(outerCol, uVoidColor, shadowCore * 0.45 * (1.0 - n2 * 0.5));
    outerCol += uCrimsonColor * (razorEdge * 0.92);
    outerCol += uCoreColor * (razorEdge * razorEdge * 0.98 * smoothstep(0.55, 0.05, safeFrac));

    float3 innerCol = lerp(uVoidColor, uCrimsonColor * 0.46, saturate(innerRibbonA * 0.62 + innerRibbonB * 0.40 + n1 * 0.22));
    innerCol += uCrimsonColor * (innerRibbonA * 0.24 * silkStripes);

    float outerAlpha = saturate(outerBand * (0.74 + 0.16 * n1) + razorEdge * 0.52);
    float innerAlpha = saturate(innerMask * 0.42);

    float totalAlpha = saturate(max(outerAlpha, innerAlpha)) * arcEnv * op;
    float weightOuter = saturate(outerAlpha / max(0.001, outerAlpha + innerAlpha));
    float3 finalRgb = lerp(innerCol, outerCol, weightOuter);

    return float4(saturate(finalRgb) * totalAlpha, totalAlpha);
}

technique CrimsonShadowRibbon
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
