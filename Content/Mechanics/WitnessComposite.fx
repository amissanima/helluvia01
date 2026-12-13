sampler World : register(s0);
texture Nightmare;
sampler Drawing = sampler_state { Texture = <Nightmare>; MinFilter = Linear; MagFilter = Linear; AddressU = Clamp; AddressV = Clamp; };
texture PencilMargin;
sampler Graphite = sampler_state { Texture = <PencilMargin>; MinFilter = Linear; MagFilter = Linear; AddressU = Wrap; AddressV = Clamp; };
float2 ScreenSize;
float2 Scar;
float Slope;
float Spread;
float LocalWidth;
float Strength;
float Deformation;
float DebugMask;
float LocalRadius;
float4 Segments[4];
float4 Openings;
float Clock;
float GazeShade;
float Fold(float t) { return 4 * abs(frac(t) - .5) - 1; }
texture PencilPath;
sampler EdgePath : register(s3) = sampler_state { Texture = <PencilPath>; MinFilter = Point; MagFilter = Point; AddressU = Clamp; AddressV = Clamp; };
float PencilWave(float phase)
{
    float ramp = 1-abs(2*frac(phase)-1);
    return 2*ramp*ramp*(3-2*ramp)-1;
}
float RiftDistance(float2 pixel,float radius)
{
    float4 packed = tex2D(EdgePath,float2(pixel.x/ScreenSize.x,.5));
    float2 bounds = 255*(packed.rb*256+packed.ga)-32768;
    return min(pixel.y-bounds.x,bounds.y-pixel.y);
}
float4 Composite(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = uv * ScreenSize;
    float dx = pixel.x - Scar.x;
    float u = dx / ScreenSize.x;
    float center = Scar.y + dx*Slope;
    float radius = Spread + LocalWidth*saturate(1-abs(u)*2);
    float top = center-radius*(1 + .31*Fold(u*5.3+.19) + .14*Fold(u*12.1));
    float bottom = center+radius*(1 + .33*Fold(u*4.1+.41) + .16*Fold(u*9.7+.17));
    float distance = min(pixel.y-top,bottom-pixel.y);
    float along = dx + (pixel.y > center ? 159 : 0);
    [unroll] for (int i=0; i<4; ++i)
    {
        float2 v = Segments[i].zw;
        float2 r = pixel-Segments[i].xy;
        float t = dot(r,v)/max(1,dot(v,v));
        float w = Openings[i]*(1-abs(2*t-1))*(1+.3*Fold(t*3.7));
        if (Openings[i] > 0 && t > 0 && t < 1)
        {
            float local = w-length(r-t*v);
            if (local > distance)
            {
                distance = local;
                along = t*length(v) + i*87;
            }
        }
    }
    float edgeScale = clamp(ScreenSize.y/820,.85,1.5);
    float2 paper = (pixel-Scar)/edgeScale;
    if (LocalRadius > 0) distance = RiftDistance(pixel,radius);
    float crossEdge = distance/edgeScale;
    float travel = dot(paper,normalize(float2(1,Slope)));
    float pressure = .5+.5*PencilWave(travel/83+Clock*.05);
    float grain = frac(dot(floor(paper),float2(.75487767,.56984029)));
    float lead = 1-smoothstep(1.05+pressure*.60,2.1+pressure*.6,abs(crossEdge));
    float retraceOffset = 2.4+1.4*PencilWave(travel/97-Clock*.065);
    float retrace = 1-smoothstep(.15,1.15,abs(crossEdge-retraceOffset));
    float frame = fmod(floor(Clock*5),8);
    float2 sheetUV = float2(travel/490,(frame+saturate(.5+crossEdge/14))/8);
    float graphite = tex2D(Graphite,sheetUV).a;
    // The lead never breaks. Only the pale graphite rubbing outside it is granular.
    float rim = saturate(lead*(.66+.22*pressure+.12*grain)
        + retrace*(.08+.19*pressure)*grain + graphite*.12*saturate(1-abs(crossEdge)/6));
    float mask = smoothstep(-.8,.8,distance);
    float shift = .65*Deformation*Strength*saturate(1-abs(crossEdge)/5);
    float2 offset = normalize(float2(-Slope,1))*sign(pixel.y-center)*shift/ScreenSize;
    float3 world = tex2D(World,saturate(uv+offset)).rgb;
    float gray = dot(world,float3(.299,.587,.114));
    world = lerp(world,gray.xxx,.58*Strength) * (1-.24*Strength);
    float4 drawing = tex2D(Drawing,uv);
    float3 background = lerp(world,drawing.rgb,drawing.a*mask*saturate(radius));
    background *= 1-.83*GazeShade;

    if (LocalRadius > 0)
        background = lerp(tex2D(World,uv).rgb,background,
            smoothstep(-1,1,distance));
    float visible = saturate(radius/6)*Strength;
    float underlay = (1-smoothstep(1,4.2,abs(crossEdge)))*visible;
    background *= 1-.64*underlay;
    background = lerp(background,float3(.86,.86,.86),rim*visible);
    return float4(lerp(background,mask.xxx,DebugMask),1);
}
technique Witness { pass Layers { PixelShader = compile ps_3_0 Composite(); } }

float2 SceneSize;
float Coverage(float2 uv)
{
    float4 c = tex2D(World, saturate(uv));
    // Additive particles may have zero alpha and still contribute visible light.
    return saturate(max(c.a, max(c.r, max(c.g,c.b)))*3);
}
float4 PaintedScene(float2 uv : TEXCOORD0) : COLOR0
{
    float tick = floor(Clock*60+.5);
    float event = floor(tick/31);
    float band = floor(uv.y*41 + frac(event*.371)*8);
    float noise = frac(sin(band*13.71+event*7.31)*4317.51);
    float burst = 1-step(7, fmod(tick,31));
    float shift = burst*step(.70,noise)*sign(noise-.86)*(11+42*noise);
    float2 block = floor(uv*float2(12,9));
    float broken = burst*step(.94,frac(sin(dot(block,float2(8.13,15.77))+event)*3183.7));
    float2 pixel = uv*ScreenSize;
    pixel += Deformation*(float2(shift,0)+broken*(floor(pixel/6)*6-pixel+float2(-17,5)));
    uv = saturate(pixel/ScreenSize);
    float2 texel = 1/ScreenSize;
    float cover = Coverage(uv);
    float around = min(min(Coverage(uv+float2(texel.x,0)), Coverage(uv-float2(texel.x,0))),
                       min(Coverage(uv+float2(0,texel.y)), Coverage(uv-float2(0,texel.y))));
    float edge = saturate((cover-around)*2);
    float2 sceneUV = (uv*ScreenSize-.5*(ScreenSize-SceneSize))/SceneSize;
    float paper = dot(tex2D(Drawing,sceneUV).rgb,float3(.299,.587,.114));
    return float4((paper*(1-cover)+edge).xxx,1);
}
technique FinalPainted { pass Paper { PixelShader = compile ps_3_0 PaintedScene(); } }
float4 WorldInk(float2 uv : TEXCOORD0) : COLOR0
{
    float4 color = tex2D(World,uv);
    float2 pixel = uv*ScreenSize;
    float radius = Spread+LocalWidth*saturate(1-2*abs(pixel.x-Scar.x)/ScreenSize.x);
    float mask = LocalRadius < 0 ? 1 : smoothstep(-1,1,RiftDistance(pixel,radius));
    float gray = dot(color.rgb,float3(.299,.587,.114));
    return float4(lerp(color.rgb,gray.xxx,mask),color.a);
}
technique FinalInk { pass Ink { PixelShader = compile ps_3_0 WorldInk(); } }