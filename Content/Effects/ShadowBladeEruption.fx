// Translucent Obsidian-Black Shadow Blade Eruption Shader (Carnifex & Reusable Occult Shadows).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uErupt;         // 0..1 vertical emergence progress from ground
float uTremor;        // 0..1 trembling instability intensity
float uSeed;
float uAspect;        // Length / Width ratio

float3 uVoidColor;    // Pure pitch-black shadow body
float3 uEdgeColor;    // Deep smoky obsidian-crimson edge gradient
float3 uCoreColor;    // Trembling arterial crimson central rift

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
    p = p * 2.04 + float2(13.1, 7.9);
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
    // coords.x: 0 = ground base -> 1 = razor sword tip
    // coords.y: 0..1 across blade width
    float u = coords.x;
    float v = coords.y * 2.0 - 1.0;
    float aspect = clamp(uAspect, 1.6, 12.0);

    // 1. Высокочастотная теневая дрожь вдоль лезвия
    float snap = floor(t * 34.0);
    float jitter = (Hash21(float2(snap + floor(u * 14.0), uSeed)) - 0.5) * 0.055 * saturate(uTremor);
    float vShaken = v + jitter;

    // 2. Движущееся вверх теневое марево (дым и тёмная энергия срываются от основания к острию)
    float2 flowUv = float2(u * aspect * 1.15 - t * 6.8 + uSeed, vShaken * 2.25);
    float n1 = Fbm3(flowUv);
    float n2 = Noise(float2(u * aspect * 2.85 - t * 12.5 - uSeed, vShaken * 4.5 + n1 * 1.5));
    float shadowTurb = n1 * 0.65 + n2 * 0.35;

    // 3. Монументальный силуэт двуручного теневого клинка:
    //    - у основания чуть расширенная гарда-корень (u ~ 0.05..0.14)
    //    - мощное прямое полотно (u ~ 0.14..0.72)
    //    - бритвенно-острое схождение к острию (u ~ 0.72..1.0)
    float baseFlare = 0.14 * exp(-pow((u - 0.08) / 0.065, 2.0));
    float bladeBody = lerp(0.50, 0.42, saturate(u / 0.72));
    float tipTaper = 1.0 - smoothstep(0.68, 0.99, u);
    float halfW = (bladeBody + baseFlare) * pow(saturate(tipTaper), 0.78);

    // Плавный выход из земли по uErupt
    float eruptCut = 1.0 - smoothstep(max(0.02, uErupt - 0.08), max(0.05, uErupt + 0.02), u);
    float baseSoft = smoothstep(0.0, 0.045, u);
    if (halfW <= 0.008 || eruptCut <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Деликатная рваная дымка по краям клинка
    float av = abs(vShaken + (n1 - 0.5) * 0.10);
    float rNorm = av / max(0.02, halfW);
    float smokeReach = 1.0 + 0.42 * shadowTurb;
    if (rNorm >= smokeReach + 0.25)
        return float4(0.0, 0.0, 0.0, 0.0);

    // 4. Слои полупрозрачной тени:
    //    - Чёткий, но слегка полупрозрачный чёрный клинок (max alpha ~0.82, мир красиво просвечивает!)
    //    - Дымный теневой градиент снаружи
    //    - Дрожащий багровый разлом строго по центральной оси меча
    float bladeCoreMask = (1.0 - smoothstep(0.68, 1.02, rNorm)) * eruptCut * baseSoft;
    float outerSmoke = (1.0 - smoothstep(0.62, smokeReach, rNorm)) * smoothstep(0.32, 0.92, shadowTurb) * eruptCut * baseSoft;
    float rimContour = exp(-pow((rNorm - 0.88) / 0.14, 2.0)) * eruptCut * baseSoft * (0.55 + 0.45 * n2);

    // Центральный багровый шов по всей длине клинка + усиление в основании
    float seamW = 0.085 + 0.065 * exp(-u * 5.0);
    float centerSeam = exp(-pow(av / max(0.015, halfW * seamW), 2.0)) * eruptCut * baseSoft * (0.65 + 0.35 * n2);
    float baseGlow = exp(-u * 6.5) * bladeCoreMask;

    // 5. Благородный тёмный градиент: угольно-чёрная сердцевина -> дымно-бордовая кромка -> алый разлом
    float verticalGrad = smoothstep(0.0, 0.85, u);
    float3 shadowBody = lerp(uVoidColor, uEdgeColor * 0.55, saturate((1.0 - bladeCoreMask) * 0.65 + verticalGrad * 0.22));
    float3 rgb = shadowBody;
    rgb += uEdgeColor * (rimContour * 0.92 + outerSmoke * 0.38 + baseGlow * 0.65);
    rgb += uCoreColor * (centerSeam * (1.15 + 0.45 * uTremor) + baseGlow * 0.55);

    // Слегка полупрозрачное чёрное стекло/тень (0.78..0.86 в теле клинка, плавно тающее в дым)
    float bodyAlpha = bladeCoreMask * lerp(0.84, 0.66, verticalGrad * 0.45 + (1.0 - shadowTurb) * 0.25);
    float alpha = saturate(max(bodyAlpha, outerSmoke * 0.58) + centerSeam * 0.42 + rimContour * 0.28) * op;
    return float4(saturate(rgb) * alpha, alpha);
}

technique ShadowBladeEruption
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
