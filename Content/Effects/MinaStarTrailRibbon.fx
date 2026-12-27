// Volumetric 3D Seamless Star Trail Ribbon Shader (Mina Phase 3 Desperate).
// D3DCompiler effect target fx_2_0, vs_3_0 + ps_3_0 (CompileMinaShaders.ps1 / d3dcompiler_47.dll).

float4x4 uWVP;        // Orthographic screen-space projection matching vpSize
float uTime;          // Global animation time (scrolls flowing plasma energy)
float3 uOuterColor;   // Outer halo color (0..1)
float3 uMidColor;     // Mid volumetric plasma color (0..1)
float3 uCoreColor;    // Hot inner filament core color (0..1)
float uFlare;         // 0..1 attack overload glow boost
float uOpacity;       // 0..1 overall trail opacity
float uOnWhite;       // > 0.5 for crystal-white wormhole (Surface premul alpha), < 0.5 for dark space/void (Additive emission)

struct VSInput
{
    float3 Position : POSITION0;
    float4 Color    : COLOR0;    // r = tail frac (1 head -> 0 tip), g = 3D depth nearness (0..1), b = nose/bend softener, a = vertex alpha
    float2 TexCoord : TEXCOORD0; // x = signed arc-length in half-width units (-1 nose tip, 0 star center, >0 body), y = 0..1 across width
};

struct VSOutput
{
    float4 Position : POSITION0;
    float4 Color    : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

VSOutput TrailVS(VSInput input)
{
    VSOutput output;
    output.Position = mul(float4(input.Position, 1.0), uWVP);
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    return output;
}

float4 TrailPS(float4 vColor : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float fracTail = saturate(vColor.r);
    float depthNear = saturate(vColor.g);
    float op = saturate(uOpacity * vColor.a);
    if (op <= 0.002 || fracTail <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Exact C1-continuous capsule / rounded comet-head SDF:
    // uv.x < 0.0  => semicircular nose wrapping symmetrically around exact star center (0, 0)!
    // uv.x >= 0.0 => continuous cylindrical trail body!
    float vSigned = uv.y * 2.0 - 1.0;
    float dRadial = (uv.x < 0.0) ? length(float2(uv.x, vSigned)) : abs(vSigned);
    if (dRadial >= 1.0)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Smooth flowing 3D volumetric plasma filaments along continuous arc-length uv.x (ZERO dots, ZERO seams!)
    float flowCoord = max(0.0, uv.x);
    float waveA = sin(flowCoord * 1.15 - uTime * 15.5 + vSigned * 2.1);
    float waveB = cos(flowCoord * 2.35 - uTime * 23.0 - vSigned * 3.4);
    float plasmaTurbulence = (waveA * 0.55 + waveB * 0.45) * 0.5 + 0.5;
    // Fade plasma modulation smoothly near the star head so the comet nose stays pure & silk-smooth!
    float bodyMask = smoothstep(0.0, 1.4, flowCoord);
    float wispBoost = lerp(1.0, 0.86 + 0.28 * plasmaTurbulence, bodyMask);

    // Smooth radial boundary cutoff so outer edge hits exact 0.0 before dRadial = 1.0 (zero polygonal silhouette!)
    float edgeMask = 1.0 - smoothstep(0.55, 1.0, dRadial);
    float d2 = dRadial * dRadial;

    // 3 volumetric radial layers computed in continuous floating-point precision:
    float outerHalo = exp(-d2 * 4.2) * edgeMask;
    float midPlasma = exp(-d2 * 11.5) * edgeMask * wispBoost;
    float hotCore   = exp(-d2 * 34.0) * (0.85 + 0.30 * uFlare + 0.20 * depthNear);

    // Smooth longitudinal tail falloff (stays rich & luminous far along the tail, dissolves gracefully at the tip)
    float tailEnv = fracTail * sqrt(fracTail);
    float coreEnv = fracTail * fracTail;

    // 3D depth shading: nearer trail segments glow slightly brighter & hotter than deep receding segments
    float depthMul = 0.72 + 0.36 * depthNear;

    float wOuter = saturate(outerHalo * (0.78 + 0.24 * uFlare) * tailEnv * depthMul);
    float wMid   = saturate(midPlasma * (0.94 + 0.16 * uFlare) * tailEnv * depthMul);
    float wCore  = saturate(hotCore * (1.05 + 0.35 * uFlare) * coreEnv * depthMul);

    if (uOnWhite > 0.5)
    {
        // Crystal-white wormhole mode: saturated ink-sapphire outer halo -> electric azure mid -> bright ice core!
        float totalA = saturate(max(wOuter * 0.92, max(wMid * 0.96, wCore)) * op);
        float3 col = lerp(uOuterColor, uMidColor, saturate(wMid * 1.15));
        col = lerp(col, uCoreColor, saturate(wCore * 1.10));
        return float4(col * totalA, totalA);
    }
    else
    {
        // Deep space / Phase 3 black void mode: pure additive volumetric emission (alpha = 0 in AlphaBlend!)
        float3 rgb = uOuterColor * (wOuter * 0.95)
                   + uMidColor   * (wMid   * 1.05)
                   + uCoreColor  * (wCore  * 1.15);
        return float4(rgb * op, 0.0);
    }
}

technique StarTrailRibbon
{
    pass P0
    {
        VertexShader = compile vs_3_0 TrailVS();
        PixelShader  = compile ps_3_0 TrailPS();
    }
}
