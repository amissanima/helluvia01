sampler uImage0 : register(s0);

float uTime;
float uSpeed;
float uOpacity;
float uSeed;
float uSide;

float Hash(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.5);
    return frac(p.x * p.y);
}

float Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Hash(i);
    float b = Hash(i + float2(1.0, 0.0));
    float c = Hash(i + float2(0.0, 1.0));
    float d = Hash(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float Fbm3(float2 p)
{
    float v = 0.0;
    v += 0.55 * Noise(p);
    p = p * 2.05 + float2(7.3, 11.9);
    v += 0.30 * Noise(p);
    p = p * 2.03 + float2(19.1, 4.7);
    v += 0.15 * Noise(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texAlpha = tex2D(uImage0, coords).a;
    // v = 0 right at the laser outer flank -> v = 1 strictly OUTWARD into the black abyss
    float v = (uSide >= 0.0) ? coords.y : (1.0 - coords.y);
    float u = coords.x;

    // Domain-warped roaring flame coordinates racing rapidly along the beam and whipping outward
    float2 warpUv = float2(u * 18.0 - uTime * (uSpeed * 0.78) + uSeed, v * 3.0 - uTime * (uSpeed * 0.26));
    float warp = Fbm3(warpUv) - 0.5;

    // Diagonal shear bends the flame tongues smoothly backward along the beam velocity
    float2 uv1 = float2(u * 26.0 - v * 4.2 - uTime * uSpeed + uSeed + warp * 1.1, v * 3.8 - uTime * (uSpeed * 0.38));
    float2 uv2 = float2(u * 56.0 - v * 7.5 - uTime * (uSpeed * 1.65) - uSeed, v * 7.2 - uTime * (uSpeed * 0.62));
    float n1 = Fbm3(uv1);
    float n2 = Noise(uv2);
    float flame = n1 * 0.68 + n2 * 0.32;

    // 1) Blazing outer corona shell (visible crimson/violet/white backlight against the black abyss)
    float coronaReach = 0.24 + 0.72 * pow(flame, 1.05);
    float coronaMask = 1.0 - smoothstep(coronaReach * 0.60, coronaReach, v);
    float softAura = pow(saturate(1.0 - v), 2.15) * 0.72;

    // 2) AAA PITCH-BLACK FIRE TONGUES carving violently INSIDE the blazing corona!
    //    Slightly narrower than the corona so EVERY black tongue has a razor incandescent rim!
    float blackReach = coronaReach * 0.78;
    float blackTongue = (1.0 - smoothstep(blackReach * 0.62, blackReach, v)) * smoothstep(0.018, 0.075, v);
    // Secondary dark smoke/fire pockets licking further out
    float blackWisp = smoothstep(0.58, 0.78, n1) * (1.0 - smoothstep(0.18, 0.82, v)) * smoothstep(0.06, 0.14, v);
    float blackCore = saturate(max(blackTongue, blackWisp * 0.88));

    // Incandescent razor outline right on the border of every black tongue (Destined Death / Black Flame look!)
    float tongueRim = saturate(coronaMask - blackCore);
    float baseSear = smoothstep(0.10, 0.0, v);
    float hotRim = smoothstep(0.045, 0.0, abs(v - blackReach)) * coronaMask;
    float emberSparks = smoothstep(0.80, 0.95, n2) * smoothstep(0.92, 0.18, v) * (1.0 - blackCore);

    // Smooth fade at origin (no hard rectangle corner behind orb) & beam far tip
    float envelope = smoothstep(0.0, 0.018, u) * smoothstep(1.0, 0.88, u);

    // Colors: blazing crimson + electric violet + white-hot edge vs pitch-black fire core
    float3 crimson = float3(1.00, 0.06, 0.24);
    float3 violet  = float3(0.68, 0.14, 1.00);
    float3 whiteHot = float3(1.00, 0.94, 0.98);

    float3 fireGlow = lerp(violet, crimson, saturate(n1 * 1.25));
    float3 litColor = fireGlow * (softAura * 0.85 + tongueRim * 1.45 + baseSear * 1.15);
    litColor += whiteHot * (hotRim * 1.10 + smoothstep(0.032, 0.0, v) * 0.95 + emberSparks * 0.95);

    // Carve pure pitch-black fire straight through the glowing fire shell!
    float3 finalRgb = lerp(litColor, float3(0.01, 0.0, 0.02), blackCore * 0.96);

    float alpha = saturate(max(max(coronaMask * 0.96, blackCore * 0.99), softAura)) * envelope * uOpacity * texAlpha;
    return float4(finalRgb * alpha, alpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
