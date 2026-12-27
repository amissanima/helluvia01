// Ionoclast Plasma — Volumetric Superheated Plasma Bolt & Detonation Sphere Shader.
// Compile via CompileNewBowShaders_v48.ps1 (d3dcompiler_47.dll -> .fxb) or easyXNB (-> .xnb).
sampler uImage0 : register(s0);

float uTime;
float uOpacity;
float uSeed;
float uMode;      // 0 = Long Plasma Bolt, 1 = Plasma Detonation / Grenade Sphere
float uProgress;  // 0..1 blast expansion or charge pulse
float uAspect;    // Length / width for bolt mode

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
    p = p * 2.06 + float2(9.3, 5.7);
    v += 0.30 * Noise(p);
    p = p * 2.04 + float2(14.1, 11.3);
    v += 0.16 * Noise(p);
    return v;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);

    // Superheated plasma palette: deep cosmic indigo -> electric violet -> hyper cyan -> white-hot core
    float3 cVoidIndigo = float3(0.04, 0.01, 0.14);
    float3 cViolet     = float3(0.64, 0.16, 1.00);
    float3 cAzure      = float3(0.08, 0.62, 1.00);
    float3 cHyperCyan  = float3(0.38, 0.96, 1.00);
    float3 cWhiteHot   = float3(0.96, 0.99, 1.00);

    if (uMode < 0.5)
    {
        // =================================================================
        // MODE 0: LONG SUPERHEATED PLASMA BOLT
        // coords.x = 0 (tail) -> 1 (lance tip), coords.y = 0..1 across width
        // =================================================================
        float u = coords.x;
        float v = coords.y * 2.0 - 1.0;
        float av = abs(v);
        float asp = clamp(uAspect, 2.0, 10.0);

        // Tapered lance profile: needle tip at u=1, sleek plasma wake toward u=0
        float tipShape = smoothstep(1.0, 0.72, u);
        float tailShape = smoothstep(0.0, 0.42, u);
        float profileR = lerp(0.14, 0.72, tailShape) * lerp(1.0, 0.08, smoothstep(0.76, 1.0, u));

        float2 pFlow = float2(u * asp * 1.45 - t * 11.5 + uSeed, v * 2.6);
        float n1 = Fbm3(pFlow);
        float n2 = Noise(float2(u * asp * 3.1 - t * 17.0 - uSeed, v * 4.8 + n1 * 1.6));

        // Helical magnetic plasma filaments wrapping the bolt shaft!
        float helixA = sin(u * asp * 3.2 - t * 18.0 + uSeed) * 0.44 * profileR;
        float helixB = -sin(u * asp * 3.2 - t * 18.0 + uSeed + 1.57) * 0.44 * profileR;
        float arcA = exp(-abs(v - helixA) / max(0.03, 0.085 * profileR)) * smoothstep(0.06, 0.25, u) * tipShape;
        float arcB = exp(-abs(v - helixB) / max(0.03, 0.085 * profileR)) * smoothstep(0.06, 0.25, u) * tipShape;

        float rNorm = av / max(0.06, profileR * (0.82 + 0.34 * n1));
        float shellMask = (1.0 - smoothstep(0.65, 1.05, rNorm)) * smoothstep(0.0, 0.06, u) * smoothstep(1.0, 0.96, u);
        float outerGlow = exp(-rNorm * rNorm * 2.3) * smoothstep(0.0, 0.14, u) * smoothstep(1.0, 0.90, u);
        float hotCore = exp(-pow(av / max(0.025, profileR * 0.28), 2.0)) * smoothstep(0.10, 0.35, u) * smoothstep(1.0, 0.93, u);

        // Blazing plasma head flare near tip (u ~ 0.80)
        float headDist = length(float2((u - 0.80) * 3.8, v * 1.35));
        float headStar = exp(-headDist * headDist * 3.2);

        float3 rgb = lerp(cVoidIndigo, cViolet, saturate(n1 * 1.25));
        rgb = lerp(rgb, cAzure, saturate(shellMask * (0.55 + 0.65 * n2)));
        rgb += cViolet * (arcB * 0.85 + outerGlow * 0.38);
        rgb += cHyperCyan * (arcA * 1.10 + outerGlow * 0.55 + headStar * 0.75);
        rgb += cWhiteHot * (hotCore * 1.35 + headStar * 1.15);

        float alpha = saturate(max(max(shellMask * 0.96, outerGlow * 0.84), max(arcA * 0.85, headStar * 0.95))) * op;
        return float4(rgb * alpha, alpha);
    }
    else
    {
        // =================================================================
        // MODE 1: VOLUMETRIC 3D BOILING PLASMA SPHERE / DETONATION
        // =================================================================
        float2 p = coords * 2.0 - 1.0;
        float r = length(p);
        if (r > 1.0)
            return float4(0.0, 0.0, 0.0, 0.0);

        float ang = atan2(p.y, p.x);
        float prog = saturate(uProgress);

        // Swirling magnetic polar coordinates -> true 3D boiling plasma turbulence!
        float2 polarCoord = float2(ang * 1.91 + t * 2.6 + r * 3.2, r * 3.8 - t * 6.5 + uSeed);
        float turb = Fbm3(polarCoord);
        float turb2 = Noise(float2(ang * 3.82 - t * 4.4 - uSeed, r * 6.2 - t * 9.5 + turb * 1.8));
        float ridge = saturate(1.0 - abs(turb2 * 2.0 - 1.0));
        float filaments = ridge * ridge * ridge;

        // Expanding hollow plasma blast shell + boiling central singularity
        float shellCenter = lerp(0.18, 0.78, prog);
        float shellThick = lerp(0.26, 0.11, prog);
        float blastRing = exp(-pow((r - shellCenter + (turb - 0.5) * 0.16) / max(0.04, shellThick), 2.0));

        float sphereZ = sqrt(saturate(1.0 - r * r));
        float edgeMask = 1.0 - smoothstep(0.72, 1.0, r + (turb - 0.5) * 0.18);
        float coreHot = exp(-r * r * lerp(3.4, 9.5, prog));

        // Ionized plasma lightning rim around the shock front
        float rimSpark = pow(saturate(blastRing * (0.55 + 0.85 * filaments)), 1.4);

        float3 rgb = lerp(cVoidIndigo, cViolet, saturate(turb * 1.25));
        rgb = lerp(rgb, cAzure, saturate(sphereZ * 0.85 + blastRing * 0.65));
        rgb += cViolet * (blastRing * 0.65 + (1.0 - sphereZ) * edgeMask * 0.45);
        rgb += cHyperCyan * (blastRing * 0.95 + filaments * edgeMask * 1.15 + rimSpark * 0.95);
        rgb += cWhiteHot * (coreHot * 1.45 + rimSpark * 1.15);

        float alpha = saturate(max(edgeMask * (0.68 + 0.30 * turb) * (1.0 - prog * 0.45), max(blastRing * 0.98, coreHot * 0.98))) * op;
        return float4(rgb * alpha, alpha);
    }
}

technique IonoclastPlasma
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
