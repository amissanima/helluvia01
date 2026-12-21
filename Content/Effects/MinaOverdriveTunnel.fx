sampler uImage0 : register(s0);

float2 uCanvasSize;
float2 uCenter;
float uTime;
float uDrive;            // 0..1 escalating intensity over the 15 seconds
float uOpacity;
float uActiveSectorAngle; // Radians of Mina's current 45° sector center
float uSectorIntensity;   // 0..1 (spikes during palm warning!)
float uDashSurge;         // 0..1 burst on every Mina dash / 180° reversal
float uParryFlash;        // 0..1 icy-gold surge when player nails a parry-dash!

float Hash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.5);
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

// Wrap angle difference to [-PI, PI]
float AngleDiff(float a, float b)
{
    float d = a - b;
    return atan2(sin(d), cos(d));
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float baseA = tex2D(uImage0, coords).a;
    float t = fmod(uTime, 180.0);

    float2 px = coords * uCanvasSize;
    float2 rel = px - uCenter;
    float minDim = max(1.0, min(uCanvasSize.x, uCanvasSize.y));
    float maxDim = max(1.0, max(uCanvasSize.x, uCanvasSize.y));

    float distPx = length(rel);
    float normR = distPx / (maxDim * 0.55);
    float ang = atan2(rel.y, rel.x + 0.0001);
    float2 uDir = float2(cos(ang), sin(ang));

    // 145 BPM combat heartbeat rhythm (accelerates slightly with uDrive)
    float bpmPhase = t * (14.5 + 4.5 * uDrive);
    float beat = pow(0.5 + 0.5 * sin(bpmPhase), 3.0);

    // -------------------------------------------------------------------------
    // 1. DEEP VELVETY ARENA CORE (100% readable!) -> FIERY OVERDRIVE PERIPHERY
    // -------------------------------------------------------------------------
    // Keep inner 32% of screen super dark so compass, text, and Mina pop cleanly
    float outerBand = smoothstep(0.28, 0.96, normR);
    float edgeMask = smoothstep(0.42, 1.15, normR);

    // Swirling dark violet-crimson vortex clouds only around the mid-outer ring
    float swirlAng = ang + t * (0.65 + 0.85 * uDrive) - normR * (1.8 + 1.2 * uDrive);
    float2 swirlUv = float2(cos(swirlAng), sin(swirlAng)) * (2.4 + normR * 1.4) + float2(t * 0.35, -t * 0.25);
    float n1 = Noise(swirlUv);
    float n2 = Noise(swirlUv * 2.15 - float2(t * 0.85, n1 * 1.3));
    float vortex = smoothstep(0.32, 0.86, n1 * 0.58 + n2 * 0.42);

    // -------------------------------------------------------------------------
    // 2. ANIME SPEEDLINES (dual-frequency radial manga action streaks!)
    // -------------------------------------------------------------------------
    // Layer A: Bold fast streaks along the screen border
    float spokeCountA = 78.0;
    float spokeIdA = floor((ang + 3.14159265) / 6.2831853 * spokeCountA);
    float spokeFracA = frac((ang + 3.14159265) / 6.2831853 * spokeCountA) - 0.5;
    float hA = Hash11(spokeIdA * 17.3 + floor(t * (16.0 + 10.0 * uDrive)) * 0.37);
    float spokeSharpA = exp(-pow(spokeFracA / lerp(0.11, 0.22, hA), 2.0));
    float radialScrollA = frac(normR * 2.2 - t * (3.2 + 2.4 * uDrive) + hA * 5.0);
    float streakLenA = smoothstep(0.12, 0.52, radialScrollA) * smoothstep(1.0, 0.65, radialScrollA);
    float speedLineA = spokeSharpA * streakLenA * step(0.44 - 0.16 * uDrive - 0.12 * uDashSurge, hA) * edgeMask;

    // Layer B: Finer razor-sharp high-frequency wind needles racing inward
    float spokeCountB = 156.0;
    float spokeIdB = floor((ang + 3.14159265) / 6.2831853 * spokeCountB);
    float spokeFracB = frac((ang + 3.14159265) / 6.2831853 * spokeCountB) - 0.5;
    float hB = Hash11(spokeIdB * 31.7 + floor(t * (24.0 + 12.0 * uDrive)) * 0.53);
    float spokeSharpB = exp(-pow(spokeFracB / 0.13, 2.0));
    float speedLineB = spokeSharpB * step(0.62 - 0.18 * uDrive - 0.15 * uDashSurge, hB) * smoothstep(0.55, 1.18, normR);

    // -------------------------------------------------------------------------
    // 3. RADIAL SONIC SHOCK RINGS PULSING OUTWARD FROM CENTER
    // -------------------------------------------------------------------------
    float ringCycle = frac(normR * 1.45 - t * (1.25 + 0.95 * uDrive));
    float sonicRing = exp(-pow((ringCycle - 0.5) / 0.045, 2.0)) * smoothstep(0.22, 0.85, normR) * (0.28 + 0.42 * uDrive);

    // -------------------------------------------------------------------------
    // 4. ACTIVE 45° SECTOR SPOTLIGHT (highlights Mina's current threat wedge!)
    // -------------------------------------------------------------------------
    float dSector = abs(AngleDiff(ang, uActiveSectorAngle));
    // 45° sector = half-angle 0.3927 rad; soft outer feather
    float inSector = 1.0 - smoothstep(0.32, 0.46, dSector);
    float sectorRays = pow(0.5 + 0.5 * sin(dSector * 26.0 - t * 9.0), 2.0);
    float sectorBeam = inSector * smoothstep(0.18, 0.82, normR) * (0.45 + 0.55 * sectorRays) * uSectorIntensity;

    // -------------------------------------------------------------------------
    // 5. COLOR COMPOSITION (Deep Obsidian -> Arcane Violet -> Arterial Ruby -> Overdrive Gold!)
    // -------------------------------------------------------------------------
    float3 baseVoid   = float3(0.014, 0.004, 0.028);
    float3 deepViolet = float3(0.155, 0.024, 0.295);
    float3 vividRuby  = float3(0.960, 0.075, 0.215);
    float3 solarGold  = float3(1.000, 0.720, 0.260);
    float3 parryCyan  = float3(0.560, 0.900, 1.000);
    float3 hotWhite   = float3(1.000, 0.960, 0.980);

    // Escalate edge tint from arcane violet -> burning ruby -> ruby-gold in final 5 seconds!
    float3 driveTint = lerp(deepViolet, vividRuby, saturate(0.35 + 0.65 * uDrive));
    driveTint = lerp(driveTint, solarGold, smoothstep(0.62, 1.0, uDrive) * 0.42);

    float3 rgb = baseVoid;

    // Outer swirling overdrive vortex
    rgb += deepViolet * (outerBand * vortex * (0.42 + 0.36 * beat));
    rgb += driveTint  * (edgeMask * vortex * (0.34 + 0.48 * uDrive + 0.25 * uDashSurge));

    // Sonic pressure rings
    rgb += lerp(vividRuby, solarGold, uDrive * 0.55) * (sonicRing * (0.38 + 0.35 * beat));

    // Active 45° sector spotlight behind Mina
    rgb += vividRuby * (sectorBeam * 0.62);
    rgb += solarGold * (sectorBeam * sectorRays * 0.28 * uDrive);

    // Anime speedlines!
    float3 lineColA = lerp(vividRuby, solarGold, smoothstep(0.50, 1.0, uDrive) * 0.60);
    rgb += lineColA * (speedLineA * (0.85 + 0.55 * uDrive + 0.45 * uDashSurge));
    rgb += hotWhite * (speedLineB * (0.52 + 0.38 * uDrive + 0.45 * uDashSurge));

    // Parry clash shock ripple (icy pearl-cyan flash across speedlines & vignette!)
    if (uParryFlash > 0.005)
    {
        float parryRingR = lerp(0.12, 1.25, 1.0 - uParryFlash);
        float parryWave = exp(-pow((normR - parryRingR) / 0.085, 2.0));
        rgb += parryCyan * (parryWave * uParryFlash * 1.15 + speedLineB * uParryFlash * 0.85);
        rgb += hotWhite  * (parryWave * parryWave * uParryFlash * 0.65);
    }

    float a = saturate(uOpacity) * baseA;
    return float4(rgb * a, a);
}

technique Technique1
{
    pass P0 { PixelShader = compile ps_3_0 MainPS(); }
}
