// Reusable Graphic-Novel ScreenDuotone post-process shader.
// D3DCompiler effect target fx_2_0, pixel shader ps_3_0.
sampler2D Scene : register(s0);

float2 uTexelSize;      // 1 / canvasWidth, 1 / canvasHeight
float uIntensity;       // 0..1 blend over original scene
float uShadowFloor;     // Luminance below this stays pure uBgColor (suppresses faint bloom blobs!)
float uHighlightCeil;   // Luminance above this reaches pure uFgColor (smooth S-curve in between!)
float uEdgeAccent;      // Subtle luminance-edge crispness (0..1) for crisp sprite/tree/glyph outlines
float3 uBgColor;        // Background / shadow color (e.g. Black or Crimson)
float3 uFgColor;        // Foreground / highlight color (e.g. White or Crimson)

float Luma(float3 c)
{
    return dot(c, float3(0.299, 0.587, 0.114));
}

float Signal(float3 c)
{
    // Combine perceptual luminance with peak channel so vivid colored beams/glyphs pop cleanly
    float l = Luma(c);
    float p = max(c.r, max(c.g, c.b));
    return lerp(l, p, 0.42);
}

float4 ScreenDuotonePS(float2 uv : TEXCOORD0) : COLOR0
{
    float4 src = tex2D(Scene, uv);
    float intensity = saturate(uIntensity);
    if (intensity <= 0.001)
        return src;

    float sig = Signal(src.rgb);

    // Smooth S-curve tone-map: faint soft blooms (< uShadowFloor) dissolve smoothly into uBgColor
    // instead of snapping into giant solid circles or flat sky boxes!
    float ceilSafe = max(uShadowFloor + 0.04, uHighlightCeil);
    float tone = smoothstep(uShadowFloor, ceilSafe, sig);
    tone = pow(tone, 1.12);

    // Subtle crisp edge accent on real high-contrast contours (sprites, spikes, glyphs) — ignores smooth blooms!
    if (uEdgeAccent > 0.001)
    {
        float2 px = max(uTexelSize, float2(0.0005, 0.0005));
        float sL = Signal(tex2D(Scene, saturate(uv - float2(px.x, 0.0))).rgb);
        float sR = Signal(tex2D(Scene, saturate(uv + float2(px.x, 0.0))).rgb);
        float sU = Signal(tex2D(Scene, saturate(uv - float2(0.0, px.y))).rgb);
        float sD = Signal(tex2D(Scene, saturate(uv + float2(0.0, px.y))).rgb);
        float grad = abs(sR - sL) + abs(sD - sU);
        // Only accent edges that have real brightness (never faint 3% glow boundaries!)
        float edgeMask = smoothstep(0.14, 0.42, grad) * smoothstep(uShadowFloor * 0.65, uShadowFloor * 1.45, sig);
        tone = saturate(tone + edgeMask * uEdgeAccent * 0.45);
    }

    float3 duo = lerp(uBgColor, uFgColor, tone);
    float3 outRgb = lerp(src.rgb, duo, intensity);
    return float4(saturate(outRgb), src.a);
}

technique ScreenDuotone
{
    pass P0
    {
        PixelShader = compile ps_3_0 ScreenDuotonePS();
    }
}
