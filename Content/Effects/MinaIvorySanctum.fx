// Ivory verdict. Separate background / local prism passes; no camera capture or tile-light manipulation.
// D3DCompiler effect target fx_2_0, pixel shaders ps_3_0. All output is premultiplied.
float2 uCanvasSize;
float2 uVisibleSize;
float2 uOrigin;
float uTime;
float uCharge;
float uOpacity;
float uPhase;

float Hash(float2 p)
{
    p = frac(p * float2(0.1031, 0.11369));
    p += dot(p, p.yx + 19.19);
    return frac((p.x + p.y) * p.x);
}
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f*f*(3.0-2.0*f);
    return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                lerp(Hash(i+float2(0,1)),Hash(i+1.0),f.x),f.y);
}
float Bell(float x) { return exp2(-1.4427*x*x); }
float Line(float d, float w)
{
    return 1.0-smoothstep(w, w+max(fwidth(d),0.001), abs(d));
}
float3 Stars(float2 p, float cell, float seed)
{
    float2 id=floor(p/cell), f=p-id*cell;
    float h=Hash(id+seed);
    float2 c=lerp(3.0,cell-3.0,float2(Hash(id+seed+8.3),Hash(id+seed+42.7)));
    float d=length(f-c);
    return lerp(float3(0.55,0.72,0.91),float3(0.95,0.89,0.72),h) *
        (Bell(d/0.8)*0.46+Bell(d/2.1)*0.07)*step(0.56,h);
}
float4 SkyPS(float4 tint:COLOR0,float2 uv:TEXCOORD0):COLOR0
{
    float2 px=uv*uCanvasSize;
    float2 centered=px-uCanvasSize*0.5;
    float2 camera=uCanvasSize*0.5-uOrigin;
    float2 p=(centered+camera*0.065)/max(1.0,uVisibleSize.y);
    float2 far=(centered+camera*0.025)/max(1.0,uVisibleSize.y);
    float warp=Noise(p*5.3+float2(7.2,uTime*0.024));
    float folds=Noise(p*float2(22,5)+warp*2.4);
    float curtain=p.y+0.20*sin(p.x*5.1+uTime*0.11)+0.12*sin(p.x*10.3+warp*3.2)+0.12;
    float veil=Bell((curtain+0.10)*6.5)*(0.4+0.6*folds);
    float edge=Bell(curtain*22.0)*smoothstep(0.25,0.81,folds);
    float echo=Bell((curtain-0.18-0.07*warp)*12.0)*folds;
    float3 col=float3(0.024,0.035,0.065);
    col+=float3(0.09,0.17,0.26)*veil;
    col+=float3(0.32,0.52,0.62)*edge*0.63;
    col+=float3(0.28,0.23,0.14)*echo*0.44;
    // Giant, faint astronomical rose geometry in a more distant parallax plane.
    float2 q=(far+float2(0.035,0.13))*float2(1.0,1.42);
    float r=length(q), a=atan2(q.y,q.x);
    float rose=0.35+0.12*cos(a*6.0+uTime*0.032);
    float etch=Line(r-rose,0.0012)+0.6*Line(r-0.49,0.001)+0.5*Line(r-0.56,0.001);
    float spokes=pow(abs(cos(a*6.0)),145.0)*smoothstep(0.29,0.42,r)*(1.0-smoothstep(0.55,0.58,r));
    col+=float3(0.42,0.49,0.56)*(etch*0.17+spokes*0.08)*(0.8+uCharge*0.22);
    col+=Stars(far*720.0,32.0,7.1)+Stars(p*720.0,83.0,47.3);
    float grain=(Hash(floor(px))-0.5)/255.0;
    float alpha=saturate(uOpacity*tint.a);
    return float4(saturate(col+grain)*alpha,alpha);
}
float4 PrismPS(float4 tint:COLOR0,float2 uv:TEXCOORD0):COLOR0
{
    float2 p=uv*2.0-1.0;
    float r=length(p), a=atan2(p.y,p.x);
    float fac=cos(a*6.0+uTime*0.88+uPhase);
    float inner=0.41+0.024*fac;
    float body=1.0-smoothstep(inner-0.02,inner+0.02,r);
    float rim=Bell((r-inner)*45.0);
    float corona=Bell((r-inner)*11.0);
    float spokes=pow(abs(cos(a*3.0-uTime*0.8)),18.0)*Bell((r-0.32)*8.0);
    float3 glass=lerp(float3(0.26,0.48,0.67),float3(0.91,0.94,0.98),saturate(0.54+0.32*fac-0.4*r));
    float caustic=pow(saturate(0.5+0.5*sin(a*9.0+r*36.0-uTime*4.1)),9.0)*body;
    float3 col=glass*body*0.56+float3(0.91,0.98,1.0)*(rim*0.90+caustic*0.26)
        +float3(0.62,0.84,1.0)*corona*0.34+float3(1.0,0.89,0.65)*spokes*(0.25+uCharge*0.42);
    float alpha=saturate(max(body*0.84,rim*0.88)+corona*0.28+spokes*0.16)*uOpacity*tint.a;
    return float4(saturate(col)*alpha,alpha);
}
technique Sky { pass P0 { PixelShader = compile ps_3_0 SkyPS(); } }
technique Prism { pass P0 { PixelShader = compile ps_3_0 PrismPS(); } }

sampler Scene : register(s0);
float4 uFacet;
float4 GlassPS(float4 tint:COLOR0,float2 uv:TEXCOORD0):COLOR0
{
    float y=uv.y;
    float l=lerp(-0.28,-0.91,saturate(y/0.345))+0.38*saturate((y-0.345)/0.655);
    float r=lerp(-0.28,0.98,saturate(y/0.64))-1.51*saturate((y-0.64)/0.36);
    float x=uv.x*2-1;
    float e=min(x-l,r-x);
    clip(e);
    float2 q=float2(x,y*2-1)*uFacet.xy;
    float2 n=float2(uFacet.z,uFacet.w);
    float2 axis=float2(-n.y,n.x);
    float2 ray=n*(-q.x*1.21+sin(uPhase+q.y*0.013)*28)+axis*q.y*1.09;
    float2 sampleUV=(uOrigin+ray)/uCanvasSize;
    float rim=exp2(-18*e);
    float2 spread=n*(1.8+rim*8)/uCanvasSize;
    float3 col=float3(tex2D(Scene,sampleUV+spread).r,tex2D(Scene,sampleUV).g,tex2D(Scene,sampleUV-spread).b);
    col=col*float3(0.80,0.9,1)+float3(0.07,0.095,0.13);
    col+=rim*(0.55+0.45*cos(float3(0,2.09,4.18)+y*12+uPhase));
    float alpha=uOpacity*0.91;
    return float4(col*alpha,alpha);
}
technique Glass { pass P0 { PixelShader = compile ps_3_0 GlassPS(); } }
