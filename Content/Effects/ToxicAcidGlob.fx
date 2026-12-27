// Boiling Sulfurous Acid Glob & Serrated Acid Crescent Shader (Sulphur Maw Sawblade).
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uSeed;
float uMode;          // 0 = Boiling Liquid Acid Glob/Droplet, 1 = Curved Serrated Acid Crescent Wave
float uIntensity;     // 0..1 boil & glow intensity

float3 uDarkColor;    // Oily dark corroded moss-black outline
float3 uAcidColor;    // Radioactive neon-lime acid
float3 uCoreColor;    // Incandescent sulfur yellow-white core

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
    p = p * 2.07 + float2(13.1, 5.7);
    v += 0.30 * Noise(p);
    p = p * 2.03 + float2(7.3, 17.9);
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
    float2 p = coords * 2.0 - 1.0;

    if (uMode < 0.5)
    {
        // =====================================================================
        // MODE 0: ORGANIC BOILING ACID GLOB / TEARDROP (+X = forward head, -X = trailing tail)
        // =====================================================================
        float2 q = float2(p.x * 0.92, p.y * 1.15);
        // Teardrop pinch toward tail (q.x < 0) and fuller rounded bulb at head (q.x > 0.15)
        float tailPinch = lerp(1.0, 1.85, saturate((-q.x + 0.15) * 0.85));
        float2 shaped = float2(q.x - 0.14, q.y * tailPinch);
        float r = length(shaped);
        if (r >= 1.02)
            return float4(0.0, 0.0, 0.0, 0.0);

        float2 flowUv = shaped * 3.4 + float2(-t * 4.8 + uSeed, t * 1.2);
        float n1 = Fbm3(flowUv);
        float n2 = Noise(shaped * 8.2 + float2(-t * 8.5 - uSeed, n1 * 2.4));

        // Organic wobbling liquid surface + tiny boiling bubbles inside
        float edgeR = 0.68 + 0.22 * (n1 - 0.5) + 0.08 * sin(t * 9.0 + shaped.x * 7.0 + uSeed);
        float bodyMask = 1.0 - smoothstep(edgeR - 0.14, edgeR + 0.04, r);
        float darkRim = smoothstep(edgeR - 0.24, edgeR - 0.05, r) * bodyMask;
        float coreMask = exp(-pow(r / max(0.12, edgeR * 0.46), 2.0));
        float bubbles = smoothstep(0.68, 0.88, n2) * bodyMask;
        float wetSpec = exp(-pow(length(shaped - float2(0.18, -0.18)) / 0.22, 2.0)) * bodyMask;

        float3 col = lerp(uAcidColor, uDarkColor, darkRim * 0.72);
        col = lerp(col, uCoreColor, saturate(coreMask * 0.78 + bubbles * 0.55 + wetSpec * 0.65));
        col += uAcidColor * (0.25 * uIntensity * bodyMask);

        float alpha = saturate(bodyMask * 0.96 + exp(-r * r * 3.2) * 0.22) * op;
        return float4(saturate(col) * alpha, alpha);
    }
    else
    {
        // =====================================================================
        // MODE 1: CURVED SERRATED BOILING ACID CRESCENT WAVE (+X = forward convex edge)
        // =====================================================================
        // Crescent defined by outer circle centered slightly behind (-0.36, 0) and inner cutout (-0.72, 0)
        float2 cOut = p - float2(-0.36, 0.0);
        float2 cIn  = p - float2(-0.74, 0.0);
        float rOut = length(cOut);
        float rIn  = length(cIn);

        float ang = atan2(cOut.y, cOut.x);
        float absAng = abs(ang);
        if (absAng > 1.24 || rOut > 1.28)
            return float4(0.0, 0.0, 0.0, 0.0);

        float hornTaper = 1.0 - smoothstep(0.68, 1.22, absAng);
        float2 noiseUv = float2(ang * 4.5 + uSeed, rOut * 6.0 - t * 6.5);
        float n1 = Fbm3(noiseUv);
        float n2 = Noise(float2(ang * 13.0 - t * 5.0 + uSeed, rOut * 11.0 - t * 9.5));

        // Sawblade-like toxic serrations along the leading convex edge!
        float serration = (0.5 + 0.5 * sin(ang * 24.0 - t * 14.0 + uSeed)) * 0.055 * hornTaper;
        float outerLim = 1.18 + serration + (n1 - 0.5) * 0.07;
        float innerLim = lerp(1.06, 0.92, hornTaper) + (n1 - 0.5) * 0.12;

        float outsideInner = smoothstep(innerLim - 0.08, innerLim + 0.08, rIn);
        float insideOuter = 1.0 - smoothstep(outerLim - 0.07, outerLim + 0.03, rOut);
        float crescentMask = outsideInner * insideOuter * hornTaper;
        if (crescentMask <= 0.002)
            return float4(0.0, 0.0, 0.0, 0.0);

        float edgeGlow = exp(-pow((rOut - (outerLim - 0.04)) / 0.055, 2.0)) * crescentMask;
        float darkShell = smoothstep(0.15, 0.55, 1.0 - edgeGlow) * smoothstep(0.32, 0.78, n1) * crescentMask;
        float bubbles = smoothstep(0.64, 0.88, n2) * crescentMask;

        float3 col = lerp(uAcidColor, uDarkColor, darkShell * 0.62);
        col += uAcidColor * (edgeGlow * 0.85 + 0.22 * uIntensity);
        col = lerp(col, uCoreColor, saturate(edgeGlow * 0.82 + bubbles * 0.52));

        float alpha = saturate(crescentMask * (0.86 + 0.14 * n1) + edgeGlow * 0.45) * op;
        return float4(saturate(col) * alpha, alpha);
    }
}

technique ToxicAcidGlob
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
