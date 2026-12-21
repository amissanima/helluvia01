// Mina's Ruby ward: the moving sky matte and the independent refuge emission.
float2 uCanvasSize;
float2 uVisibleSize;
float2 uOrigin;
float uRadius;
float uTime;
float2 uEdgePlayer;
float uEdgeStretch;
float uRayReach;
float uRayAmbient;
float uRayRecall;
float uRayWhitening;
float3 uVoid;
float3 uIndigo;
float3 uBlue;
float3 uTeal;
float3 uCrimson;
float3 uCopper;

float Hash(float2 p)
{
    p = frac(p * float2(0.1031, 0.11369));
    p += dot(p, p.yx + 19.19);
    return frac((p.x + p.y) * p.x);
}

float Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
}

float Gauss(float d) { return exp2(-1.442695 * d * d); }
float Body(float2 p) { return exp2(-1.442695 * dot(p, p)); }

// Taper an octave out when its smallest mapped cells fall below a few pixels.
// Evaluate the footprint after warping; pan, corner stretch and viewport size
// then all share the same filter, without another target or supersampling.
float Resolve(float2 p)
{
    float pitch = max(length(ddx(p)), length(ddy(p)));
    return 1.0 - smoothstep(0.32, 0.64, pitch);
}

float3 Nebula(float2 p, float2 far)
{
    // Broken crescent with a hollow center, an offset second shoulder, and a
    // narrow copper sheet that forks outward instead of crossing the whole sky.
    float2 warp = float2(Noise(p * 6.0 + float2(14.2, 5.4)),
                         Noise(p * 6.3 + float2(-3.6, 13.7))) - 0.5;
    float2 q = p + warp * float2(0.19, 0.15);
    float coarse = Noise(q * float2(12.0, 18.0) + float2(36.5, 1.7));
    float fine = Noise(float2(q.x + 0.48 * q.y, q.y - 0.55 * q.x) *
        float2(30.0, 51.0) + warp.yx * 4.2 + coarse * 0.86);
    float grain = Noise(float2(q.x + 0.28 * q.y, q.y - 0.24 * q.x) *
        float2(96, 148) + coarse * 1.3 + fine);
    float folds = coarse * 0.52 + fine * 0.34 + grain * 0.14;

    float2 left = q - float2(-0.33, -0.085);
    float2 curl = float2(left.x + left.y * 0.76, left.y - left.x * 0.31);
    curl *= float2(3.1, 4.45);
    float wall = length(curl) - 0.91 + (folds - 0.49) * 0.42;
    float asym = smoothstep(-0.14, 0.56, -curl.x - curl.y * 0.31 + coarse * 0.25);
    float shelf = Gauss(wall * 2.25) * (0.34 + 0.66 * asym);
    float filament = Gauss((wall + 0.08) * 7.7) * asym * smoothstep(0.24, 0.76, folds);
    float echo = Gauss((wall - 0.24 - 0.08 * coarse) * 9.4) * asym * fine;
    float cavity = 1.0 - 0.85 * Body(float2(curl.x + 0.06, curl.y - 0.14) * float2(1.72, 2.15));

    float2 upper = q - float2(0.035, -0.258);
    float shoulder = Body(float2(upper.x - upper.y * 1.34, upper.y + upper.x * 0.32) * float2(3.55, 7.6));
    float2 fan = q - float2(0.21, -0.12);
    float sheet = fan.y + 0.49 * fan.x + 1.65 * fan.x * fan.x + (folds - 0.51) * 0.135;
    float taper = Gauss((fan.x + 0.11) * 2.9) * smoothstep(-0.53, -0.17, fan.x);
    float hotFace = (Gauss(sheet * 11.7) * 0.80 + Gauss((sheet - 0.09 - 0.13 * fan.x) * 8.1) * 0.46) * taper;
    float hotThread = Gauss((sheet + 0.011) * 25.0) * taper * smoothstep(0.43, 0.75, fine + grain * 0.14);

    // The absorption lane crosses the shoulder before tapering, and the fine
    // absorption varies inside the larger parcels of gas instead of outlining them.
    float trail = q.y + 0.48 * q.x + 0.11 + 0.18 * sin(q.x * 5.5) + (folds - 0.5) * 0.18;
    float lane = Gauss(trail * 21.0) * Gauss((q.x + 0.22) * 2.9);
    float transmission = (1.0 - 0.71 * lane) * (0.32 + 0.68 * smoothstep(0.17, 0.72, folds)) * cavity;
    float density = 0.49 + smoothstep(0.24, 0.72, coarse) * 0.69;

    float2 hazeQ = far - float2(0.19, -0.10);
    float hazeDepth = Noise(hazeQ * 5.4 + 14.1);
    float haze = Body(float2(hazeQ.x - hazeQ.y * 0.9, hazeQ.y + hazeQ.x * 0.16) * float2(1.18, 2.3)) * hazeDepth;
    float3 gas = uIndigo * (0.28 * haze + 0.43 * shoulder + 0.47 * shelf);
    gas += uBlue * (0.57 * shelf + 0.39 * shoulder + 0.36 * echo) * density;
    gas += uTeal * (0.87 * filament + 0.31 * shoulder * smoothstep(0.47, 0.75, folds));
    gas += uCrimson * hotFace * (0.37 + 0.77 * folds);
    gas += uCopper * (0.56 * hotThread + 0.13 * hotFace);
    // A little backlit, directionally stretched dust inside the existing gas.
    // Do not sharpen its silhouettes or add noise to the black cavity / stars.
    float2 wisps = float2(q.x + q.y * 0.40, trail) * float2(91.0, 242.0) + warp * 2.4;
    float small = (Noise(wisps + 23.7) - 0.50) * Resolve(wisps);
    float grit = (grain - 0.50) * 0.34 + small * 0.69;
    float lit = smoothstep(0.05, 0.53, shelf * asym + hotFace * 0.54 + shoulder * 0.34);
    return gas * transmission * (1.0 + lit * grit);
}

float3 Stars(float2 p, float cellSize, float seed, float brightPlane, float minPixel)
{
    float2 id = floor(p / cellSize);
    float2 f = p - id * cellSize;
    float h = Hash(id + seed);
    float2 shift = float2(Hash(id + seed + 31.8), Hash(id + seed + 74.3));
    // Keep the entire kernel inside its cell: no clipped halo or discontinuity.
    float2 at = lerp(float2(3.4, 3.4), cellSize - 3.4, shift);
    float dist = length(f - at);
    float mag = frac(h * 37.37);
    float radius = max(minPixel, lerp(0.39, 0.85 + 0.5 * brightPlane, mag * mag));
    float light = (0.16 + 0.55 * mag * mag) * (0.64 + 0.36 * brightPlane);
    float halo = Gauss(dist / (1.7 + 0.7 * brightPlane)) * step(0.78, mag) * (0.07 + 0.12 * brightPlane);
    float3 color = lerp(float3(0.53, 0.69, 0.82), float3(0.98, 0.85, 0.70), smoothstep(0.67, 0.97, shift.x));
    return color * (Gauss(dist / radius) * light + halo) * (1.0 - smoothstep(2.1, 3.4, dist)) * step(0.44 + 0.10 * brightPlane, h);
}

float3 LanternStars(float2 p, float minPixel)
{
    // A sparse third plane of round pale blue / amber stars, not red crosses.
    const float cell = 136.0;
    float2 id = floor(p / cell);
    float2 f = p - id * cell;
    float pick = Hash(id + 106.2);
    float2 shift = float2(Hash(id + 218.9), Hash(id + 167.8));
    float dist = length(f - lerp(float2(7.0, 7.0), cell - 7.0, shift));
    float mag = Hash(id + 247.6);
    float radius = max(minPixel * 1.18, lerp(1.20, 1.88, mag));
    float core = Gauss(dist / radius) * lerp(0.32, 0.55, mag);
    float halo = Gauss(dist / (radius * 2.20)) * (0.095 + 0.045 * mag);
    float3 color = lerp(float3(0.52, 0.70, 0.96), float3(0.96, 0.71, 0.41), step(0.53, shift.x));
    return color * (core + halo) * (1.0 - smoothstep(4.5, 7.0, dist)) * step(0.56, pick);
}

float4 RefugeRaysPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    // The quad uses the same world-space center, radius and SpriteBatch matrix
    // as the gameplay rim. UV therefore stays circular in world space even if
    // zoom, output scaling or capture padding makes it elliptical on screen.
    float2 rel = (2.0 * uv - 1.0) * uRayReach;
    float radius = length(rel);
    float beyondRim = radius - 1.0;
    if (beyondRim <= 0.0) return 0.0;

    float2 dir = rel / radius;
    float wobble = Noise(dir * 4.7 + float2(6.3, 9.1));
    float strata = Noise(dir * 10.0 + float2(13.5, 4.8));
    float angle = atan2(dir.y, dir.x) * 0.15915494;
    float distanceToShaft = abs(frac(angle * 12.0 + 0.26 + 0.32 * (wobble - 0.5)) - 0.5);
    float progress = saturate(beyondRim / lerp(1.48, 2.32, wobble));
    float rays = Gauss(distanceToShaft * lerp(8.4, 12.6, strata) * (1.0 + 2.8 * progress));
    float root = smoothstep(0.0, 0.042, beyondRim);
    float envelope = 1.0 - smoothstep(0.08, 1.0, progress);
    float3 rayColor = lerp(uBlue, uCrimson, smoothstep(-0.45, 0.74, dir.x));
    float3 light = rayColor * rays * envelope * uRayAmbient * (0.11 + 0.13 * wobble + 0.05 * strata);

    // The near-star pull adds a second, shorter fan on the same rim, not a
    // center flash. The growing center star and its arrival needles are separate.
    float recallShaft = abs(frac(angle * 17.0 + 0.54 + strata * 0.22) - 0.5);
    float recallTail = 1.0 - smoothstep(0.10, lerp(0.96, 1.55, strata), beyondRim);
    float3 recallColor = lerp(uCrimson, float3(0.59, 0.59, 0.59), uRayWhitening);
    light += recallColor * Gauss(recallShaft * (10.6 + 14.0 * progress)) * recallTail * uRayRecall * 0.105;
    return float4(light * root * tint.a, 0.0);
}

float3 DeepObjects(float2 p, float minPixel)
{
    // An inclined disk with a dust cut, a compact core and an unequal outer arm.
    float2 d = p - float2(0.252, -0.332);
    float2 disk = float2(d.x - 0.68 * d.y, d.y + 0.68 * d.x);
    float arm = Body(float2(disk.x * 24.0, (disk.y - 2.9 * disk.x * abs(disk.x)) * 91.0));
    float fog = Body(disk * float2(27.0, 54.0));
    float gap = 1.0 - 0.78 * Gauss((disk.y + 0.005 + 0.13 * disk.x) * 365.0);
    float core = Body((disk - float2(-0.001, 0.002)) * float2(139.0, 174.0));
    float3 objects = (uBlue * (0.47 * arm + 0.27 * fog) + uCopper * (0.20 * fog)) * gap;
    objects += float3(0.37, 0.38, 0.37) * core * 0.57;

    // A resolved open cluster rather than a second smeared galaxy.
    float2 cluster = p - float2(-0.678, -0.170);
    float cloudlet = Body(float2(cluster.x + 0.47 * cluster.y, cluster.y) * float2(21.0, 29.0));
    float sparkSize = minPixel / 720.0;
    float pins = Body((cluster - float2(-0.012, 0.005)) / (sparkSize * 1.5)) * 0.53;
    pins += Body((cluster - float2(0.002, -0.013)) / (sparkSize * 2.6)) * 0.70;
    pins += Body((cluster - float2(0.018, -0.008)) / (sparkSize * 1.8)) * 0.49;
    pins += Body((cluster - float2(-0.006, 0.024)) / (sparkSize * 1.4)) * 0.67;
    pins += Body((cluster - float2(0.026, 0.016)) / (sparkSize * 2.1)) * 0.29;
    objects += uTeal * (cloudlet * 0.21) + float3(0.44, 0.63, 0.72) * pins;

    // A smaller edge-on object at a different angle and distance.
    float2 mote = p - float2(0.435, 0.052);
    float2 slender = float2(0.53 * mote.x + mote.y, mote.x - 0.53 * mote.y);
    objects += float3(0.24, 0.18, 0.17) * Body(slender * float2(51, 210)) * 0.41;
    objects += uIndigo * Body(slender * float2(38, 102)) * 0.34;
    return objects;
}

float4 MainPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float2 px = uv * uCanvasSize;
    float2 mid = uCanvasSize * 0.5;
    float2 offset = px - mid;
    // Camera displacement is relative to the ward's fixed world origin. A pad
    // change on Terraria's background target does not rescale the composition.
    float2 camera = mid - uOrigin;
    // Inverse radial map of the sky only, with an exact unwarped player island.
    // Leave the scene matte, tactical nodes, world and guides in native coordinates.
    float2 fromPlayer = px - uEdgePlayer;
    float2 screenEdge = abs(offset) / (0.5 * uVisibleSize);
    float periphery = smoothstep(0.48, 1.13, max(screenEdge.x, screenEdge.y));
    float playerClear = smoothstep(0.20, 0.49, length(fromPlayer / uVisibleSize.y));
    float2 sampleOffset = offset - fromPlayer * (uEdgeStretch * periphery * playerClear);
    float2 far = (sampleOffset + camera * 0.027) / uVisibleSize.y;
    float2 neb = (sampleOffset + camera * 0.083) / uVisibleSize.y;
    float2 near = (sampleOffset + camera * 0.151) / uVisibleSize.y;
    float minPixel = max(0.61, 375.0 / uVisibleSize.y);
    float3 sky = uVoid + Nebula(neb, far) + DeepObjects(far, minPixel);
    sky += Stars(far * 720.0, 19.0, 23.4, 0.0, minPixel);
    sky += Stars(near * 720.0, 56.0, 73.1, 1.0, minPixel);
    sky += LanternStars((sampleOffset + camera * 0.10) * (720.0 / uVisibleSize.y), minPixel);

    float2 rel = px - uOrigin;
    float dist = length(rel);
    float2 dir = rel / max(1.0, dist);
    float wobble = Noise(dir * 4.7 + float2(6.3, 9.1));
    float strata = Noise(dir * 10.0 + float2(13.5, 4.8));
    float t = uTime * (6.2831853 / 15.0);
    float large = saturate(uRadius / 425.0);
    float irregularity = lerp(3.3, 23.0, large);
    float sweep = (wobble - 0.50) * 1.9 + (strata - 0.51) * 0.53 +
        sin(dir.x * 4.1 + dir.y * 6.8 + t) * 0.16;
    float edge = dist - max(2.0, uRadius + sweep * irregularity);
    float inside = 1.0 - smoothstep(-8.0, 7.0, edge);
    float filament = Gauss((edge + 2.1) / 2.8) * (0.27 + 0.73 * strata);
    float scallop = smoothstep(0.36, 0.76, wobble * 0.71 + strata * 0.40);
    float split = Gauss((edge - 6.0 - strata * 5.2) / 3.9) * scallop;
    float mist = Gauss((edge + 5.0) / 17.5) * (0.42 + 0.58 * wobble);
    float3 corona = uIndigo * (0.56 * mist) + lerp(uBlue, uTeal, strata) * (0.68 * filament);
    corona += lerp(uCrimson, uCopper, wobble) * (0.40 * split + 0.05 * mist);
    float alpha = saturate(inside + 0.16 * mist + 0.20 * split);
    // Premultiplied color: a little outer light can remain without a wide opaque ring.
    float noise = (Hash(floor(px)) - 0.5) / 255.0;
    return float4(max(0.0, sky + noise) * inside + corona, alpha) * tint.a;
}

technique Technique1
{
    pass P0 { PixelShader = compile ps_3_0 MainPS(); }
}

technique RefugeRays
{
    pass P0 { PixelShader = compile ps_3_0 RefugeRaysPS(); }
}
