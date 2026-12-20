sampler uImage0 : register(s0);

float2 uCanvasSize;
float2 uOrigin;
float uConeAngle;
float uHalfSpread;
float uTime;
float uOpacity;
float uFlameSpeed;
float uFlash;
float uHasAbyssTex;

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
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
    v += 0.56 * Noise(p);
    p = p * 2.07 + float2(13.1, 7.7);
    v += 0.29 * Noise(p);
    p = p * 2.03 + float2(5.3, 19.4);
    v += 0.15 * Noise(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float4 sampled = tex2D(uImage0, coords);
    float2 px = coords * uCanvasSize;
    float2 rel = px - uOrigin;
    float dist = length(rel);

    float c = cos(uConeAngle);
    float s = sin(uConeAngle);
    float2 local = float2(rel.x * c + rel.y * s, -rel.x * s + rel.y * c);

    float ang = atan2(local.y, local.x + 0.0001);
    float absAng = abs(ang);

    // 100% transparent INSIDE the safe cone: world, player, and safe pocket stay completely untouched!
    float coreMask = smoothstep(26.0, 14.0, dist);
    if (absAng < uHalfSpread && coreMask <= 0.001)
        return float4(0.0, 0.0, 0.0, 0.0);

    float sinH = sin(uHalfSpread);
    float cosH = cos(uHalfSpread);
    float sideY = abs(local.y);

    float outDist = max(0.0, -local.x * sinH + sideY * cosH);
    float along = max(0.0, local.x * cosH + sideY * sinH);

    // Subtle turbulent abyss boundary veil
    float2 flameUv = float2(along * 0.014 - uTime * uFlameSpeed, outDist * 0.016 - uTime * (uFlameSpeed * 0.42));
    float flameNoise = Fbm3(flameUv);

    float outsideCone = step(uHalfSpread, absAng);
    float abyssEdge = smoothstep(0.0, 8.0, outDist) * outsideCone;
    float voidAlpha = saturate(max(abyssEdge * 0.98, coreMask));

    // Pixel-sorted abyss elements (glyphs, stars, constellations) strictly outside the safe cone
    float3 abyssContent = (uHasAbyssTex > 0.5) ? (sampled.rgb * outsideCone) : float3(0.0, 0.0, 0.0);

    float rimLine = smoothstep(22.0, 0.0, outDist) * outsideCone;
    float3 crimsonGlow = float3(0.95, 0.06, 0.24);
    float3 hotWhite = float3(1.00, 0.93, 0.96);

    float3 rgb = abyssContent;
    rgb += crimsonGlow * (rimLine * (0.35 + 0.35 * flameNoise));
    rgb += lerp(crimsonGlow, hotWhite, 0.55) * (uFlash * rimLine * 0.65);

    float baseAlpha = (uHasAbyssTex > 0.5) ? 1.0 : sampled.a;
    float finalAlpha = saturate(voidAlpha * uOpacity) * baseAlpha;
    return float4(rgb * finalAlpha, finalAlpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
