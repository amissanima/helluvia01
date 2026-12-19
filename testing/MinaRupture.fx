// Compile with D3DCompiler target fx_2_0, entry point NULL.
// fxc /T fx_2_0 /Fo MinaRupture.fxb MinaRupture.fx
sampler2D Scene : register(s0);
float2 uSize;
float2 uStart;
float2 uEnd;
float uFront;
float uAmount;

float4 RupturePS(float2 uv : TEXCOORD0) : COLOR0
{
    float2 delta = uEnd - uStart;
    float len = max(length(delta), 1.0);
    float2 axis = delta / len;
    float2 normal = float2(-axis.y, axis.x);
    float2 p = uv * uSize - uStart;
    float along = dot(p, axis);
    float side = dot(p, normal);
    float outside = along - clamp(along, 0.0, len);
    float error = abs(side) - uFront;
    float w = saturate(1.0 - (outside * outside + error * error) / 1600.0);
    float shift = w * w * uAmount * clamp(side / 16.0, -1.0, 1.0);
    return tex2D(Scene, saturate(uv + normal * shift / uSize));
}

technique MinaRupture
{
    pass P0
    {
        PixelShader = compile ps_3_0 RupturePS();
    }
}
