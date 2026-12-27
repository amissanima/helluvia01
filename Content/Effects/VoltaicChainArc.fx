// Reusable High-Voltage Lightning / Plasma Arc & Storm Lance Shader.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uJaggedness;    // 0.1..0.85 angular bolt amplitude
float uBoltFreq;      // Segment density along length (default ~7.5)
float uSnapRate;      // Discrete crackling snap fps (default ~18.0)
float uSeed;
float uAspect;        // Length / Width ratio

float3 uDarkColor;    // Deep dark shadow border for daytime contrast
float3 uArcColor;     // Main voltage hue (amber / cyan / magenta / gold)
float3 uCoreColor;    // Blinding white-tinted plasma core

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float2 EvalBolt(float flowU, float v, float freq, float amp, float snapT, float seed, float baseThick)
{
    float seg = flowU * freq;
    float i0 = floor(seg);
    float f = frac(seg);

    float j0 = (Hash21(float2(i0 + seed, snapT)) - 0.5) * 2.0;
    float j1 = (Hash21(float2(i0 + 1.0 + seed, snapT)) - 0.5) * 2.0;
    float mainPath = lerp(j0, j1, f);

    float mSeg = flowU * (freq * 2.65);
    float mi = floor(mSeg);
    float m0 = (Hash21(float2(mi * 1.41 + seed + 13.7, snapT * 1.3)) - 0.5) * 2.0;
    float m1 = (Hash21(float2((mi + 1.0) * 1.41 + seed + 13.7, snapT * 1.3)) - 0.5) * 2.0;
    float micro = lerp(m0, m1, frac(mSeg)) * 0.30;

    float d = abs(v - (mainPath + micro) * amp);
    float thick = baseThick * (0.75 + 0.50 * Hash21(float2(i0 * 2.3 + seed, snapT + 5.1)));

    float core = 1.0 - smoothstep(thick * 0.25, thick * 0.95, d);
    float glow = exp(-d / max(0.015, thick * 2.35));
    return float2(core, glow);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float u = coords.x;
    float v = coords.y * 2.0 - 1.0;
    float aspect = clamp(uAspect, 1.5, 18.0);
    float flowU = u * aspect * 0.35;

    float snapT = floor(t * max(4.0, uSnapRate));
    float env = smoothstep(0.0, 0.06, u) * (1.0 - smoothstep(0.94, 1.0, u));
    float endPinch = sin(u * 3.14159265);
    float amp = clamp(uJaggedness, 0.08, 0.85) * (0.35 + 0.65 * endPinch);
    float freq = clamp(uBoltFreq, 2.5, 18.0);

    // 3 overlapping jagged lightning channels (1 thick main bolt + 2 crackling side arcs)
    float2 bMain = EvalBolt(flowU, v, freq, amp, snapT, uSeed, 0.065);
    float2 bSubA = EvalBolt(flowU, v, freq * 1.35, amp * 1.25, snapT + 3.1, uSeed + 19.4, 0.036);
    float2 bSubB = EvalBolt(flowU, v, freq * 1.75, amp * 1.45, snapT + 7.7, uSeed + 41.2, 0.026);

    float totalCore = saturate(bMain.x + bSubA.x * 0.72 + bSubB.x * 0.50);
    float totalGlow = saturate(bMain.y * 0.95 + bSubA.y * 0.58 + bSubB.y * 0.40);

    // Ionized plasma channel background + dark contrast ink outline right around the bolts
    float darkShell = smoothstep(0.14, 0.52, totalGlow) * (1.0 - smoothstep(0.65, 0.95, totalGlow));
    float plasmaMist = exp(-v * v * 3.8) * 0.28 * endPinch;

    float3 rgb = uDarkColor * (darkShell * 0.95);
    rgb += uArcColor * (totalGlow * 1.25 + plasmaMist);
    rgb += uCoreColor * (totalCore * 1.45 + pow(totalGlow, 3.0) * 0.65);

    float alpha = saturate(max(max(totalCore * 0.98, totalGlow * 0.90), max(darkShell * 0.85, plasmaMist))) * env * op;
    return float4(saturate(rgb) * alpha, alpha);
}

technique VoltaicChainArc
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
