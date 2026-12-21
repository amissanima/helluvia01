// Ivory Sanctum & Dual-Side Cosmic Nebula Fog shaders (v24).
// D3DCompiler effect target fx_2_0, pixel shaders ps_3_0. All output is premultiplied.
float2 uCanvasSize;
float2 uVisibleSize;
float2 uOrigin;
float uTime;
float uCharge; // In Sky: Act 2 Overdrive Heat (0..1)
float uOpacity;
float uPhase;  // In MirrorVeil: alertY (px)
float4 uVeil;  // x = leftFogInnerX (px), y = rightFogInnerX (px), z = leftAlert (0..1), w = rightAlert (0..1)

float Hash(float2 p)
{
    p = frac(p * float2(0.1031, 0.11369));
    p += dot(p, p.yx + 19.19);
    return frac((p.x + p.y) * p.x);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
        lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x),
        f.y
    );
}

float Bell(float x) { return exp2(-1.4427 * x * x); }

float Line(float d, float w)
{
    return 1.0 - smoothstep(w, w + max(fwidth(d), 0.001), abs(d));
}

float3 Stars(float2 p, float cell, float seed)
{
    float2 id = floor(p / cell), f = p - id * cell;
    float h = Hash(id + seed);
    float2 c = lerp(3.0, cell - 3.0, float2(Hash(id + seed + 8.3), Hash(id + seed + 42.7)));
    float d = length(f - c);
    return lerp(float3(0.55, 0.72, 0.91), float3(0.95, 0.89, 0.72), h) *
        (Bell(d / 0.8) * 0.46 + Bell(d / 2.1) * 0.07) * step(0.56, h);
}

float4 SkyPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float2 px = uv * uCanvasSize;
    float2 centered = px - uCanvasSize * 0.5;
    float2 camera = uCanvasSize * 0.5 - uOrigin;
    float heat = saturate(uCharge);

    float2 p = (centered + camera * 0.065) / max(1.0, uVisibleSize.y);
    float2 far = (centered + camera * 0.025) / max(1.0, uVisibleSize.y);

    float speed = 1.0 + heat * 2.2;
    float warp = Noise(p * 5.3 + float2(7.2, uTime * 0.024 * speed));
    float folds = Noise(p * float2(22, 5) + warp * (2.4 + heat * 0.8));
    float curtain = p.y + 0.20 * sin(p.x * 5.1 + uTime * 0.11 * speed) + 0.12 * sin(p.x * 10.3 + warp * 3.2) + 0.12;
    float veil = Bell((curtain + 0.10) * 6.5) * (0.4 + 0.6 * folds);
    float edge = Bell(curtain * 22.0) * smoothstep(0.25, 0.81, folds);
    float echo = Bell((curtain - 0.18 - 0.07 * warp) * 12.0) * folds;

    // Sky shifts organically from cool obsidian-sapphire into blazing crimson-gold overdrive as Act 2 heats up!
    float3 baseCol = lerp(float3(0.020, 0.030, 0.058), float3(0.055, 0.012, 0.028), heat * 0.85);
    float3 veilCol = lerp(float3(0.08, 0.16, 0.25), float3(0.32, 0.05, 0.11), heat * 0.88);
    float3 edgeCol = lerp(float3(0.30, 0.50, 0.62), float3(0.95, 0.22, 0.30), heat * 0.85);
    float3 echoCol = lerp(float3(0.26, 0.21, 0.13), float3(0.75, 0.42, 0.16), heat * 0.80);

    float3 col = baseCol;
    col += veilCol * veil * (1.0 + heat * 0.45);
    col += edgeCol * edge * (0.58 + heat * 0.34);
    col += echoCol * echo * (0.40 + heat * 0.30);

    // Heartbeat crimson pulse across the corridor sky at high Act 2 heat
    float pulse = 0.5 + 0.5 * sin(uTime * (6.0 + heat * 12.0));
    col += float3(0.20, 0.02, 0.05) * (heat * heat * pulse * 0.55);

    float2 q = (far + float2(0.035, 0.13)) * float2(1.0, 1.42);
    float r = length(q), a = atan2(q.y, q.x);
    float rose = 0.35 + 0.12 * cos(a * 6.0 + uTime * 0.032 * speed);
    float etch = Line(r - rose, 0.0012) + 0.6 * Line(r - 0.49, 0.001) + 0.5 * Line(r - 0.56, 0.001);
    float spokes = pow(abs(cos(a * 6.0)), 145.0) * smoothstep(0.29, 0.42, r) * (1.0 - smoothstep(0.55, 0.58, r));
    float3 astroCol = lerp(float3(0.42, 0.49, 0.56), float3(0.96, 0.62, 0.48), heat * 0.72);
    col += astroCol * (etch * 0.16 + spokes * 0.07) * (0.8 + heat * 0.45);
    col += Stars(far * 720.0, 32.0, 7.1) + Stars(p * 720.0, 83.0, 47.3) * 1.15;

    float grain = (Hash(floor(px)) - 0.5) / 255.0;
    float alpha = saturate(uOpacity * tint.a);
    return float4(saturate(col + grain) * alpha, alpha);
}

float4 PrismPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = uv * 2.0 - 1.0;
    float r = length(p), a = atan2(p.y, p.x);
    float fac = cos(a * 6.0 + uTime * 0.88 + uPhase);
    float inner = 0.41 + 0.024 * fac;
    float body = 1.0 - smoothstep(inner - 0.02, inner + 0.02, r);
    float rim = Bell((r - inner) * 45.0);
    float corona = Bell((r - inner) * 11.0);
    float spokes = pow(abs(cos(a * 3.0 - uTime * 0.8)), 18.0) * Bell((r - 0.32) * 8.0);
    float3 glass = lerp(float3(0.26, 0.48, 0.67), float3(0.91, 0.94, 0.98), saturate(0.54 + 0.32 * fac - 0.4 * r));
    float caustic = pow(saturate(0.5 + 0.5 * sin(a * 9.0 + r * 36.0 - uTime * 4.1)), 9.0) * body;
    float3 col = glass * body * 0.56 + float3(0.91, 0.98, 1.0) * (rim * 0.90 + caustic * 0.26)
        + float3(0.62, 0.84, 1.0) * corona * 0.34 + float3(1.0, 0.89, 0.65) * spokes * (0.25 + uCharge * 0.42);
    float alpha = saturate(max(body * 0.84, rim * 0.88) + corona * 0.28 + spokes * 0.16) * uOpacity * tint.a;
    return float4(saturate(col) * alpha, alpha);
}

technique Sky { pass P0 { PixelShader = compile ps_3_0 SkyPS(); } }
technique Prism { pass P0 { PixelShader = compile ps_3_0 PrismPS(); } }

sampler Scene : register(s0);
float4 uFacet;

float4 GlassPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float y = uv.y;
    float l = lerp(-0.28, -0.91, saturate(y / 0.345)) + 0.38 * saturate((y - 0.345) / 0.655);
    float r = lerp(-0.28, 0.98, saturate(y / 0.64)) - 1.51 * saturate((y - 0.64) / 0.36);
    float x = uv.x * 2 - 1;
    float e = min(x - l, r - x);
    clip(e);
    float2 q = float2(x, y * 2 - 1) * uFacet.xy;
    float2 n = float2(uFacet.z, uFacet.w);
    float2 axis = float2(-n.y, n.x);
    float2 ray = n * (-q.x * 1.21 + sin(uPhase + q.y * 0.013) * 28) + axis * q.y * 1.09;
    float2 sampleUV = (uOrigin + ray) / uCanvasSize;
    float rim = exp2(-18 * e);
    float2 spread = n * (1.8 + rim * 8) / uCanvasSize;
    float3 col = float3(tex2D(Scene, sampleUV + spread).r, tex2D(Scene, sampleUV).g, tex2D(Scene, sampleUV - spread).b);
    col = col * float3(0.80, 0.9, 1) + float3(0.07, 0.095, 0.13);
    col += rim * (0.55 + 0.45 * cos(float3(0, 2.09, 4.18) + y * 12 + uPhase));
    float alpha = uOpacity * 0.91;
    return float4(col * alpha, alpha);
}

technique Glass { pass P0 { PixelShader = compile ps_3_0 GlassPS(); } }

float2 IvorySheet(float2 p, float t, float depth)
{
    float x = p.x + uPhase * depth + t * 0.041 * depth;
    float fold = sin(x * 4.7 + t * 0.31 + depth * 9) + 0.32 * sin(x * 12.8 - t * 0.52);
    float h = p.y - 0.41 - 0.102 * fold + 0.08 * depth;
    float u = x + 0.12 * fold + h * (0.16 + 0.075 * sin(x * 7 + t));
    float wave = Noise(float2(u * 8, t * 0.23));
    h += 0.088 * (wave - 0.5);
    float fiber = u * 115 + wave * 5;
    float striae = lerp(Noise(float2(fiber, t * 0.71)), 0.5, saturate(fwidth(fiber)));
    float fine = lerp(sin(fiber * 5 + wave * 13) * 0.5 + 0.5, 0.5, saturate(fwidth(fiber) * 2));
    float edge = smoothstep(-0.009, 0.012, h);
    float rays = edge * exp2(-abs(h) * (10 + wave * 8)) * (0.32 + 0.76 * striae + 0.28 * fine);
    float lip = Bell(h * 87) * (0.3 + 0.7 * wave);
    return float2(rays + lip, Bell(h * 7) * 0.35 + lip * 0.45);
}

float4 IvoryAuroraPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = float2((uv.x - 0.5) * uCanvasSize.x / uCanvasSize.y, 1 - uv.y);
    float2 distant = IvorySheet(p + float2(0.6, -0.24), uTime, 0.19);
    float2 nearVeil = IvorySheet(p, uTime, 0.73);
    float red = saturate(distant.x * 0.76 + distant.y + nearVeil.y * 1.14);
    float ink = saturate(nearVeil.x * 0.94 + distant.x * 0.22);
    float3 c = lerp(float3(1, 1, 1), float3(0.96, 0.005, 0.043), red);
    c = lerp(c, float3(0.012, 0.002, 0.009), ink);
    return float4(c, 1);
}

technique Aurora { pass P0 { PixelShader = compile ps_3_0 IvoryAuroraPS(); } }

// ============================================================================
// DUAL-SIDE COSMIC NEBULA FOG (Act 1):
// Smoothly continuous across BOTH left and right flanks (zero hard step seam!).
// ============================================================================
float4 MirrorVeilPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float2 px = uv * uCanvasSize;
    float t = fmod(uTime, 180.0);

    float leftEdge   = uVeil.x;
    float rightEdge  = uVeil.y;
    float leftAlert  = saturate(uVeil.z);
    float rightAlert = saturate(uVeil.w);
    float alertY = uPhase;

    float minDim = max(1.0, min(uCanvasSize.x, uCanvasSize.y));
    float2 gp = px / minDim;

    // Swirling organic nebula turbulence (evaluated symmetrically per side!)
    float n1L = Noise(gp * 3.4 + float2(-t * 0.11, t * 0.06));
    float n2L = Noise(gp * 7.2 + float2(n1L * 1.6 + t * 0.08, -t * 0.12));
    float n1R = Noise(gp * 3.4 + float2(t * 0.11, -t * 0.05) + 17.3);
    float n2R = Noise(gp * 7.2 + float2(-n1R * 1.6 - t * 0.08, t * 0.11) + 9.1);

    float nebL = saturate(n1L * 0.58 + n2L * 0.42);
    float nebR = saturate(n1R * 0.58 + n2R * 0.42);
    float wispL = pow(saturate(n2L * 0.72 + n1L * 0.28), 1.75);
    float wispR = pow(saturate(n2R * 0.72 + n1R * 0.28), 1.75);

    // Billowing mist edge displacement (organic soft frontier, zero straight line!)
    float jitterL = (n1L - 0.5) * 66.0 + (n2L - 0.5) * 32.0;
    float jitterR = (n1R - 0.5) * 66.0 + (n2R - 0.5) * 32.0;

    float dLeft  = (leftEdge - px.x) + jitterL;
    float dRight = (px.x - rightEdge) + jitterR;

    float maskL = saturate(smoothstep(-54.0, 52.0, dLeft) * 0.56 + smoothstep(12.0, 130.0, dLeft) * 0.44);
    float maskR = saturate(smoothstep(-54.0, 52.0, dRight) * 0.56 + smoothstep(12.0, 130.0, dRight) * 0.44);
    float fogMask = saturate(max(maskL, maskR));

    // CONTINUOUS screen-side blend — NEVER jumps when maskL hits 0!
    float sideBlend = smoothstep(0.35, 0.65, uv.x);
    float neb = lerp(nebL, nebR, sideBlend);
    float wisp = lerp(wispL, wispR, sideBlend);

    float3 voidObsidian = float3(0.010, 0.013, 0.032);
    float3 deepSapphire = float3(0.052, 0.120, 0.245);
    float3 astralViolet = float3(0.115, 0.068, 0.235);
    float3 starIvory    = float3(0.860, 0.945, 1.000);
    float3 crimsonGlow  = float3(1.000, 0.085, 0.235);
    float3 rubyHot      = float3(1.000, 0.420, 0.500);

    float3 fogRgb = lerp(voidObsidian, deepSapphire, neb * 0.68);
    fogRgb += astralViolet * (wisp * 0.44);
    fogRgb += starIvory * (pow(wisp, 2.5) * 0.18);

    float2 starUvA = px + float2(t * 4.0 * lerp(1.0, -1.0, sideBlend), t * 2.5);
    float2 starUvB = px * 0.62 + float2(-t * 2.0, -t * 1.5);
    float3 stars = Stars(starUvA, 42.0, 11.3) * 1.35 + Stars(starUvB, 32.0, 53.7) * 0.90;
    fogRgb += stars * (0.45 + 0.55 * fogMask);

    // ULTRA-SMOOTH SYMMETRIC DIFFUSE CRIMSON WARNING RADIANCE
    float dy = abs(px.y - alertY) / minDim;
    float vertBand = exp2(-dy * dy * 10.5);
    float pulseL = 0.76 + 0.24 * sin(t * 17.0 - nebL * 4.5);
    float pulseR = 0.76 + 0.24 * sin(t * 17.0 - nebR * 4.5);

    float bleedL = smoothstep(-210.0, 65.0, dLeft)  * leftAlert  * vertBand;
    float bleedR = smoothstep(-210.0, 65.0, dRight) * rightAlert * vertBand;

    float coreL = exp2(-pow((px.x - leftEdge)  / 105.0, 2.0)) * exp2(-dy * dy * 24.0) * leftAlert;
    float coreR = exp2(-pow((px.x - rightEdge) / 105.0, 2.0)) * exp2(-dy * dy * 24.0) * rightAlert;

    float3 alertRgb =
        crimsonGlow * (bleedL * (0.78 + 0.65 * wispL) * pulseL + bleedR * (0.78 + 0.65 * wispR) * pulseR) +
        rubyHot     * (coreL  * (0.48 + 0.40 * wispL) * pulseL + coreR  * (0.48 + 0.40 * wispR) * pulseR);

    float grain = (Hash(floor(px) + floor(t * 18.0)) - 0.5) / 255.0;
    float op = saturate(uOpacity * tint.a);

    float fogAlpha = fogMask * op;
    float alertAlpha = saturate((bleedL + bleedR) * 0.68 + (coreL + coreR) * 0.45) * op;
    float outAlpha = max(fogAlpha, alertAlpha);
    float3 outRgb = fogRgb * fogAlpha + alertRgb * op + grain * fogAlpha;

    return float4(saturate(outRgb), outAlpha);
}

technique MirrorVeil { pass P0 { PixelShader = compile ps_3_0 MirrorVeilPS(); } }
