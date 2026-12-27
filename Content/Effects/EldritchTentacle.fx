// Volumetric 3D Eldritch Flesh & Chitin Tentacle Mesh Shader (Reusable EffectDrawing.EldritchTentacles).
// Compile with Windows d3dcompiler_47.dll target fx_2_0, vs_3_0 + ps_3_0 (CompileBowShaders.ps1).

float4x4 uWVP;
float uTime;
float uSeed;
float uOpacity;
float uLashFlash;      // 0..1 incandescent arterial surge during whip-lash impact
float uFrenzy;         // 0..1 marked-target frenzy (faster pulsing veins & brighter glow)
float uRibFreq;        // Chitin rib segmentation density (default ~15.5)
float uSuckerFreq;     // Ventral suction-cup density (default ~11.5)

float3 uOutlineColor;  // Pure obsidian ink outline
float3 uChitinColor;   // Dark wet obsidian-violet dorsal carapace
float3 uFleshColor;    // Deep wet arterial muscle belly
float3 uVeinColor;     // Glowing blood-crimson arterial veins
float3 uSpecColor;     // Wet glistening rose-ivory specular highlight
float3 uSuckerColor;   // Dark meaty crimson suction cups

struct VSInput
{
    float3 Position : POSITION0;
    float4 Color    : COLOR0;    // a = vertex opacity/fade
    float2 TexCoord : TEXCOORD0; // x = u (0 root -> 1 tip), y = v (0 dorsal -> 1 ventral)
};

struct VSOutput
{
    float4 Position : POSITION0;
    float4 Color    : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

VSOutput TentacleVS(VSInput input)
{
    VSOutput output;
    output.Position = mul(float4(input.Position, 1.0), uWVP);
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    return output;
}

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float ValueNoise(float2 p)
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

float4 TentaclePS(float4 vColor : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float op = saturate(uOpacity * vColor.a);
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float u = saturate(uv.x); // 0 = thick muscular root, 1 = sharp chitinous tip
    float v = uv.y * 2.0 - 1.0; // -1 = dorsal (top) edge, +1 = ventral (bottom) edge
    float t = fmod(uTime, 240.0);
    float pulseSpeed = lerp(5.2, 9.4, saturate(uFrenzy));

    // 1. Organic silhouette profile:
    //    Peristaltic flesh bulge travelling root -> tip + barbed spearhead flare near tip (u ~ 0.87)
    float peristalsis = 0.07 * sin(u * 13.0 - t * pulseSpeed + uSeed);
    float spearFlare = 0.18 * exp(-pow((u - 0.87) / 0.055, 2.0));
    float tipPinch = smoothstep(1.0, 0.91, u);
    float rootSwell = 1.0 + 0.14 * exp(-u * 8.5);
    float halfW = saturate((0.86 + peristalsis + spearFlare) * rootSwell) * lerp(0.18, 1.0, tipPinch);

    float absV = abs(v);
    if (absV >= halfW)
        return float4(0.0, 0.0, 0.0, 0.0);

    float vn = v / max(0.001, halfW);
    float absVn = abs(vn);

    // 2. Cylindrical 3D surface normal for real wet organic volume!
    float nz = sqrt(saturate(1.0 - vn * vn));
    float ribPhase = u * uRibFreq - t * (pulseSpeed * 0.16) + uSeed;
    float ribSlope = cos(ribPhase * 6.2831853) * 0.24 * (1.0 - u * 0.45);
    float3 N = normalize(float3(ribSlope, vn * 0.92, nz));

    // Organic flesh grain (2 octaves, ultra-lightweight for ps_3_0)
    float2 grainUv = float2(u * 14.0 - t * 0.35 + uSeed, vn * 2.6);
    float n1 = ValueNoise(grainUv);
    float n2 = ValueNoise(grainUv * 2.4 + float2(n1 * 1.4, -t * 0.55));
    float skinNoise = n1 * 0.65 + n2 * 0.35;

    // 3. Dorsal obsidian-chitin carapace (vn < 0) vs wet arterial fleshy belly (vn > 0)
    float bellyMask = smoothstep(-0.22, 0.34, vn + (n1 - 0.5) * 0.24);
    float ribCrest = pow(0.5 + 0.5 * sin(ribPhase * 6.2831853), 2.2);
    float3 chitinTone = lerp(uChitinColor * 0.65, uChitinColor * 1.45, ribCrest * 0.65 + skinNoise * 0.35);
    float3 fleshTone = lerp(uFleshColor * 0.62, uFleshColor * 1.38, skinNoise);
    float3 albedo = lerp(chitinTone, fleshTone, bellyMask);

    // 4. Sculpted ventral suction-cup domes along the inner curve (vn in 0.25..0.82)
    float suckerCellU = frac(u * uSuckerFreq + uSeed * 0.37) - 0.5;
    float suckerDist = length(float2(suckerCellU * 1.35, (vn - 0.54) * 2.45));
    float suckerEnv = smoothstep(0.08, 0.20, u) * smoothstep(0.86, 0.72, u);
    float suckerRim = exp(-pow((suckerDist - 0.30) / 0.11, 2.0)) * suckerEnv;
    float suckerPit = (1.0 - smoothstep(0.08, 0.24, suckerDist)) * suckerEnv;
    albedo = lerp(albedo, uSuckerColor * 1.35, suckerRim * 0.78);
    albedo = lerp(albedo, uOutlineColor * 1.4, suckerPit * 0.72);

    // 5. Wet 3D lighting + glistening slime specular ridge!
    float3 lightDir = normalize(float3(-0.35, -0.58, 0.73));
    float3 halfVec = normalize(lightDir + float3(0.0, 0.0, 1.0));
    float ndl = saturate(dot(N, lightDir));
    float wetSpec = pow(saturate(dot(N, halfVec)), 14.0) * (0.48 + 0.42 * skinNoise + 0.30 * suckerRim);
    float rimFresnel = pow(saturate(1.0 - nz), 2.4);

    float3 lit = albedo * (0.34 + 0.92 * ndl);
    lit += uSpecColor * (wetSpec * (0.68 + 0.45 * uLashFlash));
    lit += uVeinColor * (rimFresnel * (0.32 + 0.35 * uFrenzy + 0.45 * uLashFlash));

    // 6. Throbbing arterial crimson veins racing from root to tip!
    float veinWaveA = sin(vn * 3.8 + sin(u * 9.0 + uSeed) * 1.55 + (n1 - 0.5) * 2.2);
    float veinLineA = exp(-pow(veinWaveA / 0.26, 2.0));
    float veinWaveB = cos(vn * 6.2 - sin(u * 15.0 - uSeed) * 1.35 + (n2 - 0.5) * 1.9);
    float veinLineB = exp(-pow(veinWaveB / 0.22, 2.0)) * 0.65;
    float surgeWave = 0.48 + 0.52 * sin(u * 11.0 - t * pulseSpeed + uSeed);
    float veinGlow = saturate(veinLineA + veinLineB) * (0.52 + 0.65 * surgeWave + 0.95 * uLashFlash + 0.35 * uFrenzy);

    // Razor spear-tip incandescence
    float tipBlade = smoothstep(0.80, 0.96, u) * (0.55 + 0.75 * uLashFlash);
    lit += uVeinColor * (veinGlow * 0.95 + tipBlade * 0.85);
    lit += uSpecColor * (veinGlow * (0.24 + 0.52 * uLashFlash) + tipBlade * 0.42);

    // 7. Crisp ink-black 2px silhouette outline + soft anti-aliased edge
    float outlineMask = smoothstep(0.76, 0.91, absVn);
    float3 finalRgb = lerp(lit, uOutlineColor, outlineMask * 0.95);

    float edgeAA = 1.0 - smoothstep(0.92, 1.0, absVn);
    float rootFade = smoothstep(0.0, 0.035, u);
    float alpha = saturate(edgeAA * rootFade * op);

    return float4(finalRgb * alpha, alpha);
}

technique EldritchTentacle
{
    pass P0
    {
        VertexShader = compile vs_3_0 TentacleVS();
        PixelShader  = compile ps_3_0 TentaclePS();
    }
}
