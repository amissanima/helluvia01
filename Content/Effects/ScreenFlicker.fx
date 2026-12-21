// Reusable optical ScreenFlicker post-process shader.
// D3DCompiler effect target fx_2_0, pixel shader ps_3_0.
sampler2D Scene : register(s0);

float uTime;
float uIntensity;     // 0..1 overall flicker presence
float uFrequency;     // Pulse speed in Hz (e.g. 5.5 .. 16.0)
float uExposureBoost; // Luminous brightness lift at pulse peaks (e.g. 0.14 .. 0.42)
float uVignetteBias;  // 0 = uniform full-screen flicker, 0.5..1.0 = stronger luminous pulse toward screen edges
float3 uTint;         // Subtle luminous tint (e.g. pearl-white / ice-azure)

float Hash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float4 ScreenFlickerPS(float2 uv : TEXCOORD0) : COLOR0
{
    float4 baseCol = tex2D(Scene, uv);
    float intensity = saturate(uIntensity);
    if (intensity <= 0.001)
        return baseCol;

    float t = fmod(uTime, 240.0);
    float freq = max(0.5, uFrequency);

    // Multi-harmonic cinema flicker envelope (smooth rhythmic pulse + subtle filmic micro-shimmer)
    float primaryWave = 0.5 + 0.5 * sin(t * freq * 6.2831853);
    float harmonicWave = 0.5 + 0.5 * sin(t * freq * 13.71 + 1.85);
    float jitterStep = Hash11(floor(t * (18.0 + freq * 1.4)));
    float rawPulse = primaryWave * 0.64 + harmonicWave * 0.24 + jitterStep * 0.12;
    float pulse = pow(saturate(rawPulse), 1.32);

    // Center-to-edge radial weighting so center stays readable while frame breathes with light
    float2 centered = uv - 0.5;
    float radial = saturate(length(centered) * 1.4142135);
    float spatialWeight = lerp(1.0, lerp(0.58, 1.32, radial * radial), saturate(uVignetteBias));

    // Tiny subtle chromatic bloom shimmer on strong flicker peaks
    float chromaShift = (0.0006 + 0.0018 * intensity) * pulse * intensity * radial;
    float3 src = baseCol.rgb;
    if (chromaShift > 0.00015)
    {
        float2 dir = centered / max(0.001, length(centered));
        float rS = tex2D(Scene, saturate(uv + dir * chromaShift)).r;
        float bS = tex2D(Scene, saturate(uv - dir * chromaShift)).b;
        src = lerp(src, float3(rS, src.g, bS), 0.45 * intensity);
    }

    float luma = dot(src, float3(0.299, 0.587, 0.114));
    float lift = uExposureBoost * intensity * pulse * spatialWeight;

    // 1. Multiplicative exposure lift (amplifies stars, lasers & sprites without washing out pure black)
    float3 lit = src * (1.0 + lift * (0.85 + 0.65 * luma));

    // 2. Soft additive luminous sheen (slightly stronger on highlights, gentle velvet haze on mids)
    float highlightWeight = smoothstep(0.06, 0.68, luma);
    lit += uTint * (lift * (0.14 + 0.34 * highlightWeight));

    // 3. Subtle optical contrast breath on peak pulse
    float contrastGain = 1.0 + 0.08 * intensity * pulse;
    lit = (lit - 0.5) * contrastGain + 0.5;

    return float4(saturate(lit), baseCol.a);
}

technique ScreenFlicker
{
    pass P0
    {
        PixelShader = compile ps_3_0 ScreenFlickerPS();
    }
}
