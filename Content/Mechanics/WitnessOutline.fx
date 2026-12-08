sampler Sprite : register(s0);
float2 Texel;
float4 FrameBounds;
float Phase;
float Opacity;
float Alpha(float2 uv) { return tex2D(Sprite,clamp(uv,FrameBounds.xy,FrameBounds.zw)).a; }
float4 Outline(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = uv/Texel;
    float grain = frac(sin(dot(floor(pixel/3),float2(.713,1.613))+Phase*.16)*17.31);
    float2 stepSize = Texel*(1.4+grain);
    float a = Alpha(uv);
    float nearA = min(min(Alpha(uv+float2(stepSize.x,0)),Alpha(uv-float2(stepSize.x,0))),
                      min(Alpha(uv+float2(0,stepSize.y)),Alpha(uv-float2(0,stepSize.y))));
    float ink = saturate((a-nearA)*2.3)*Opacity*(.62+.38*grain);
    return ink.xxxx;
}
technique Pencil { pass Edge { PixelShader = compile ps_3_0 Outline(); } }
