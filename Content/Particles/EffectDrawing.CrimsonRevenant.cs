#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Items;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private enum RevenantVfxKind : byte
    {
        BackwardRecoilWave = 1,
        BoltImpact = 2,
        KillExplosion400 = 3,
        AbyssalNadirImpact = 4,
        NadirArrowDeparture = 5,
        NadirArrowArrival = 6
    }

    private struct RevenantTransientVfx
    {
        public bool Active;
        public RevenantVfxKind Kind;
        public Vector2 WorldPos;
        public float Angle;
        public float MaxRadius;
        public int Age;
        public int MaxAge;
        public float Seed;
        public bool Empowered;
        public Color DarkColor;
        public Color PrimaryColor;
        public Color CoreColor;
        public int OwnerPlayerIndex;
        public Vector2 OwnerLocalOffset;
    }

    private const int MaxRevenantVfx = 128;
    private static readonly RevenantTransientVfx[] _revenantVfxPool = new RevenantTransientVfx[MaxRevenantVfx];
    private static int _revenantVfxCursor;

    private static readonly BurningShockwaveProfile CrimsonRevenantKillWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 240, 238),
        MidColor = new Color(242, 24, 54),
        TrailColor = new Color(64, 4, 18),
        StartRadiusPx = 24f,
        MaxRadiusPx = 400f,
        EdgeThicknessPx = 28f,
        TrailLengthPx = 158f,
        EdgeJaggednessPx = 24f,
        NoiseFrequency = 9.0f,
        TrailTurbulence = 0.80f,
        FlowSpeed = 3.9f,
        ExpandEasePower = 2.45f
    };

    private static readonly BurningShockwaveProfile AbyssalNadirImpactWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 86, 112),
        MidColor = new Color(210, 14, 42),
        TrailColor = new Color(12, 1, 8),
        StartRadiusPx = 16f,
        MaxRadiusPx = 195f,
        EdgeThicknessPx = 14f,
        TrailLengthPx = 76f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 10.2f,
        TrailTurbulence = 0.88f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.60f
    };

    private static readonly OccultSealProfile RevenantMuzzleSealProfile = new(
        Foreshorten: 0.34f,
        FlashIntensity: 1.35f,
        FlashScaleMult: 2.0f,
        RingThickness: 3.4f,
        PentagramThickness: 3.0f
    );

    public static Vector2 ProjectAbyssDepthPoint(Vector2 worldPos, float depthZ)
    {
        Vector2 flat = worldPos - Main.screenPosition;
        Vector2 screenCenter = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float z = MathF.Max(0.35f, depthZ);
        return screenCenter + (flat - screenCenter) / z;
    }

    /// <summary>
    /// 3D перспективная проекция с настоящим параллаксом движения камеры:
    /// чем дальше снаряд в глубине Z, тем сильнее он смещается относительно движения игрока,
    /// а на z = 1.0 идеально сходится в точные мировые координаты цели!
    /// </summary>
    public static Vector2 ProjectAbyssDepthPoint(Vector2 worldPos, float depthZ, Vector2 parallaxAnchorWorld, float parallaxStrength)
    {
        Vector2 screenCenter = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 camCenter = Main.screenPosition + screenCenter;
        float z = MathF.Max(0.35f, depthZ);
        float depthWeight = Math.Clamp(1f - 1f / z, 0f, 1f);
        Vector2 parallaxShift = (camCenter - parallaxAnchorWorld) * (depthWeight * parallaxStrength);
        Vector2 flat = (worldPos + parallaxShift) - Main.screenPosition;
        return screenCenter + (flat - screenCenter) / z;
    }

    private static void PushRevenantVfx(in RevenantTransientVfx vfx)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxRevenantVfx; i++)
        {
            int idx = (_revenantVfxCursor + i) % MaxRevenantVfx;
            if (!_revenantVfxPool[idx].Active)
            {
                _revenantVfxPool[idx] = vfx;
                _revenantVfxCursor = (idx + 1) % MaxRevenantVfx;
                return;
            }
        }

        _revenantVfxPool[_revenantVfxCursor] = vfx;
        _revenantVfxCursor = (_revenantVfxCursor + 1) % MaxRevenantVfx;
    }

    public static void SpawnBowRecoilShockwave(
        Vector2 worldOrigin,
        float backAngle,
        float maxRadiusPx,
        int durationTicks,
        Color darkColor,
        Color primaryColor,
        Color coreColor,
        bool empowered = false,
        int ownerPlayerIndex = -1,
        Vector2 ownerLocalOffset = default)
    {
        PushRevenantVfx(new RevenantTransientVfx
        {
            Active = true,
            Kind = RevenantVfxKind.BackwardRecoilWave,
            WorldPos = worldOrigin,
            Angle = backAngle,
            MaxRadius = maxRadiusPx,
            Age = 0,
            MaxAge = Math.Max(6, durationTicks),
            Seed = Main.rand.NextFloat(1f, 999f),
            Empowered = empowered,
            DarkColor = darkColor,
            PrimaryColor = primaryColor,
            CoreColor = coreColor,
            OwnerPlayerIndex = ownerPlayerIndex,
            OwnerLocalOffset = ownerLocalOffset
        });
    }

    public static void SpawnCrimsonRevenantImpact(Vector2 worldPos, float angle, bool empowered)
    {
        PushRevenantVfx(new RevenantTransientVfx
        {
            Active = true,
            Kind = RevenantVfxKind.BoltImpact,
            WorldPos = worldPos,
            Angle = angle,
            MaxRadius = empowered ? 124f : 72f,
            Age = 0,
            MaxAge = empowered ? 19 : 13,
            Seed = Main.rand.NextFloat(1f, 999f),
            Empowered = empowered,
            DarkColor = new Color(8, 0, 6),
            PrimaryColor = new Color(238, 18, 48),
            CoreColor = empowered ? new Color(255, 206, 112) : new Color(255, 232, 238),
            OwnerPlayerIndex = -1
        });
    }

    public static void SpawnCrimsonRevenantExplosion(Vector2 worldCenter, float radiusPx = 400f)
    {
        PushRevenantVfx(new RevenantTransientVfx
        {
            Active = true,
            Kind = RevenantVfxKind.KillExplosion400,
            WorldPos = worldCenter,
            Angle = 0f,
            MaxRadius = radiusPx,
            Age = 0,
            MaxAge = 36,
            Seed = Main.rand.NextFloat(1f, 999f),
            Empowered = true,
            DarkColor = new Color(6, 0, 5),
            PrimaryColor = new Color(240, 18, 48),
            CoreColor = new Color(255, 214, 138),
            OwnerPlayerIndex = -1
        });
    }

    public static void SpawnAbyssalNadirImpact(Vector2 worldCenter, float incomingAngle, float splashRadiusPx = 142f)
    {
        PushRevenantVfx(new RevenantTransientVfx
        {
            Active = true,
            Kind = RevenantVfxKind.AbyssalNadirImpact,
            WorldPos = worldCenter,
            Angle = incomingAngle,
            MaxRadius = splashRadiusPx,
            Age = 0,
            MaxAge = 24,
            Seed = Main.rand.NextFloat(1f, 999f),
            Empowered = true,
            DarkColor = new Color(5, 0, 7),
            PrimaryColor = new Color(238, 18, 50),
            CoreColor = new Color(255, 230, 238),
            OwnerPlayerIndex = -1
        });
    }

    public static void SpawnNadirArrowDeparture(Vector2 worldCenter, float launchAngle)
    {
        PushRevenantVfx(new RevenantTransientVfx
        {
            Active = true,
            Kind = RevenantVfxKind.NadirArrowDeparture,
            WorldPos = worldCenter,
            Angle = launchAngle,
            MaxRadius = 165f,
            Age = 0,
            MaxAge = 28,
            Seed = Main.rand.NextFloat(1f, 999f),
            Empowered = true,
            DarkColor = new Color(4, 0, 7),
            PrimaryColor = new Color(228, 16, 46),
            CoreColor = new Color(255, 206, 218),
            OwnerPlayerIndex = -1
        });
    }

    public static void SpawnNadirArrowArrival(Vector2 worldCenter, float arrivalAngle, float blastRadiusPx = 220f)
    {
        PushRevenantVfx(new RevenantTransientVfx
        {
            Active = true,
            Kind = RevenantVfxKind.NadirArrowArrival,
            WorldPos = worldCenter,
            Angle = arrivalAngle,
            MaxRadius = blastRadiusPx,
            Age = 0,
            MaxAge = 32,
            Seed = Main.rand.NextFloat(1f, 999f),
            Empowered = true,
            DarkColor = new Color(4, 0, 7),
            PrimaryColor = new Color(234, 16, 48),
            CoreColor = new Color(255, 214, 224),
            OwnerPlayerIndex = -1
        });
    }

    internal static void ClearCrimsonRevenantVfx() =>
        Array.Clear(_revenantVfxPool, 0, _revenantVfxPool.Length);

    internal static void UpdateCrimsonRevenantVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxRevenantVfx; i++)
        {
            ref RevenantTransientVfx v = ref _revenantVfxPool[i];
            if (!v.Active)
                continue;

            v.Age++;
            if (v.Kind == RevenantVfxKind.BackwardRecoilWave && v.Age <= 3 && (uint)v.OwnerPlayerIndex < Main.maxPlayers)
            {
                Player p = Main.player[v.OwnerPlayerIndex];
                if (p.active && !p.dead)
                    v.WorldPos = CustomBowWeapon.GetPlayerVisualAnchor(p) + v.OwnerLocalOffset;
            }

            if (v.Age >= v.MaxAge)
                v.Active = false;
        }
    }

    internal static void DrawAllCrimsonRevenantVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < MaxRevenantVfx; i++)
        {
            ref readonly RevenantTransientVfx v = ref _revenantVfxPool[i];
            if (!v.Active)
                continue;

            float p = Math.Clamp(v.Age / (float)v.MaxAge, 0f, 1f);
            switch (v.Kind)
            {
                case RevenantVfxKind.BackwardRecoilWave:
                    DrawBackwardRecoilWave(sb, in v, p, view);
                    break;
                case RevenantVfxKind.BoltImpact:
                    DrawCrimsonBoltImpact(sb, in v, p, view);
                    break;
                case RevenantVfxKind.KillExplosion400:
                    DrawCrimsonKillExplosion(sb, in v, p, view);
                    break;
                case RevenantVfxKind.AbyssalNadirImpact:
                    DrawAbyssalNadirImpactEffect(sb, in v, p, view);
                    break;
                case RevenantVfxKind.NadirArrowDeparture:
                    DrawNadirArrowDepartureEffect(sb, in v, p, view);
                    break;
                case RevenantVfxKind.NadirArrowArrival:
                    DrawNadirArrowArrivalEffect(sb, in v, p, view);
                    break;
            }
        }
    }

    // =========================================================================
    // 1. ПОЛНОЭКРАННЫЙ ЗАОСТРЁННЫЙ БАГРОВЫЙ ЛУЧ (CRIMSON REVENANT, visualScale = 0.85f)
    // =========================================================================

    public static void DrawCrimsonRevenantFullBeam(
        SpriteBatch sb,
        Vector2 startWorld,
        float beamAngle,
        float fullLengthPx,
        float expandProgress,
        float lifeProgress,
        bool empowered,
        float seed,
        int ageTicks,
        Color darkColor,
        Color primaryColor,
        Color accentColor,
        Color coreColor,
        float visualScale = 0.85f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || fullLengthPx <= 4f || lifeProgress >= 1f)
            return;

        float vs = Math.Clamp(visualScale, 0.35f, 1.5f);
        float time = Main.GlobalTimeWrappedHourly;
        Matrix activeTransform = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        float expand = Math.Clamp(expandProgress, 0.05f, 1f);
        float curLength = fullLengthPx * expand;
        float fade = lifeProgress < 0.20f
            ? 1f
            : MathF.Pow(1f - Math.Clamp((lifeProgress - 0.20f) / 0.80f, 0f, 1f), 1.32f);
        if (fade <= 0.01f)
            return;

        float flash = Math.Clamp(1f - lifeProgress * 4.2f, 0f, 1f);
        float widthDecay = MathHelper.Lerp(empowered ? 1.28f : 1.10f, 0.14f, MathF.Pow(lifeProgress, 0.82f)) * vs;
        float empScale = empowered ? 1.34f : 1.0f;

        Vector2 forward = beamAngle.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);
        Vector2 startScreen = startWorld - Main.screenPosition;
        Vector2 endWorld = startWorld + forward * curLength;
        Vector2 endScreen = endWorld - Main.screenPosition;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D tapered = TaperedRay;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D star = PointedStarRay;

        float muzzleRadius = (empowered ? 64f : 44f) * vs * (0.75f + 0.35f * expand);

        sb.Draw(bloom, startScreen, null, Surface(darkColor, 0.86f * fade),
            0f, bloom.Size() * 0.5f, (muzzleRadius * 3.0f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, startScreen, null, Emission(primaryColor, (empowered ? 0.72f : 0.54f) * fade),
            0f, bloom.Size() * 0.5f, (muzzleRadius * 2.55f) / bloom.Width, SpriteEffects.None, 0f);

        DrawDimensionalTear(
            worldCenter: startWorld,
            rotation: beamAngle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(empowered ? 120f : 82f, empowered ? 196f : 138f, expand) * vs,
            widthPx: (empowered ? 42f : 28f) * vs * fade,
            openProgress: fade,
            seed: seed,
            abyssColor: darkColor,
            nebulaColor: primaryColor,
            rimColor: empowered ? accentColor : coreColor,
            intensity: (empowered ? 1.42f : 1.12f) * fade,
            transformMatrix: activeTransform
        );

        DrawAccretionVortex(
            worldCenter: startWorld,
            diameterPx: muzzleRadius * 2.20f,
            intensity: (empowered ? 1.32f : 1.02f) * fade,
            suctionSpeed: empowered ? 10.5f : 7.5f,
            darkColor: darkColor,
            primaryColor: primaryColor,
            coreColor: empowered ? accentColor : coreColor,
            transformMatrix: activeTransform
        );

        DrawSapphireRays(
            sb, startScreen,
            diameterPx: muzzleRadius * (empowered ? 3.8f : 3.0f),
            rotation: beamAngle + time * 3.2f + seed,
            outerColor: darkColor,
            innerColor: primaryColor,
            coreColor: empowered ? accentColor : coreColor,
            intensity: (empowered ? 1.40f : 1.02f) * fade,
            rayDensity: empowered ? 1.70f : 1.45f,
            coreRadius: 0.14f,
            transformMatrix: activeTransform
        );

        DrawPerspectiveAlchemicalCircle(
            sb: sb,
            screenCenter: startScreen + forward * 4f,
            radiusPx: muzzleRadius * 0.96f,
            aimRotation: beamAngle,
            spinRotation: time * 5.2f + seed,
            opacity: 0.94f * fade,
            darkColor: darkColor,
            primaryColor: primaryColor,
            coreColor: empowered ? accentColor : coreColor,
            foreshorten: 0.34f,
            flashProgress: flash,
            isFrontRing: false
        );

        if (empowered)
        {
            DrawOccultPentagramSeal(
                sb: sb,
                screenCenter: startScreen + forward * 6f,
                radiusPx: muzzleRadius * 1.10f,
                aimRotation: beamAngle,
                spinRotation: -time * 5.8f + seed,
                opacity: fade,
                darkColor: darkColor,
                crimsonColor: primaryColor,
                coreColor: accentColor,
                flashProgress: flash,
                profile: RevenantMuzzleSealProfile
            );
        }

        DrawGodRayPillar(
            worldBasePos: startWorld,
            heightPx: curLength * 0.88f,
            baseWidthPx: (empowered ? 94f : 65f) * widthDecay,
            directionAngle: beamAngle,
            spreadAngle: empowered ? 0.13f : 0.095f,
            rayDensity: 15f,
            darkColor: darkColor,
            primaryColor: primaryColor,
            coreColor: empowered ? accentColor : new Color(255, 110, 92),
            intensity: (empowered ? 1.25f : 0.92f) * fade,
            transformMatrix: activeTransform
        );

        DrawAlchemicalBeam(
            sb: sb,
            startWorld: startWorld,
            directionAngle: beamAngle,
            lengthPx: curLength * 0.74f,
            widthPx: (empowered ? 60f : 42f) * widthDecay,
            time: time,
            seed: seed * 1.7f,
            darkColor: darkColor,
            primaryColor: primaryColor,
            coreColor: empowered ? accentColor : coreColor,
            opacity: 0.96f * fade,
            scrollSpeed: empowered ? 19.5f : 15.5f,
            drawNozzleBloom: true,
            transformMatrix: activeTransform
        );

        const int segments = 26;
        float segStep = curLength / segments;
        float baseDarkW = 52f * empScale * widthDecay;
        float baseMainW = 32f * empScale * widthDecay;
        float baseCoreW = 11.5f * empScale * widthDecay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        for (int i = 0; i < segments; i++)
        {
            float u0 = i / (float)segments;
            float uMid = (i + 0.5f) / segments;
            float profileW = EvaluateBeamTaper(uMid);
            if (profileW <= 0.015f)
                continue;

            Vector2 segStart = startScreen + forward * (u0 * curLength);
            float drawLen = segStep + 3.2f;
            float tipAlpha = fade * MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - u0) / 0.14f, 0f, 1f));

            sb.Draw(ribbon, segStart, null, Surface(darkColor, 0.92f * tipAlpha),
                beamAngle, ribOrig, new Vector2(drawLen / ribbon.Width, (baseDarkW * profileW) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, segStart, null, Emission(primaryColor, 0.96f * tipAlpha),
                beamAngle, ribOrig, new Vector2(drawLen / ribbon.Width, (baseMainW * profileW) / ribbon.Height), SpriteEffects.None, 0f);

            Color innerCol = empowered
                ? Color.Lerp(coreColor, accentColor, Math.Clamp(uMid * 0.85f, 0f, 1f))
                : coreColor;
            sb.Draw(ribbon, segStart, null, Emission(innerCol, 0.94f * tipAlpha * MathF.Sqrt(profileW)),
                beamAngle, ribOrig, new Vector2(drawLen / ribbon.Width, (baseCoreW * profileW) / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 spearBase = startScreen + forward * (curLength * 0.44f);
        float spearLen = curLength * 0.60f;
        float spearThick = (empowered ? 42f : 30f) * widthDecay;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        sb.Draw(tapered, spearBase, null, Surface(darkColor, 0.88f * fade),
            beamAngle, tapOrig, new Vector2((spearLen * 1.04f) / tapered.Width, (spearThick * 1.42f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, spearBase, null, Emission(primaryColor, 0.98f * fade),
            beamAngle, tapOrig, new Vector2(spearLen / tapered.Width, spearThick / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, spearBase, null, Emission(empowered ? accentColor : coreColor, 0.96f * fade),
            beamAngle, tapOrig, new Vector2((spearLen * 0.92f) / tapered.Width, (spearThick * 0.36f) / tapered.Height), SpriteEffects.None, 0f);

        DrawSeraphicRiftSlash(
            screenCenter: startScreen + forward * (curLength * 0.44f),
            rotation: beamAngle,
            progress: lifeProgress,
            lengthPx: curLength * 0.86f,
            thicknessPx: (empowered ? 60f : 42f) * widthDecay,
            darkColor: darkColor,
            primaryColor: primaryColor,
            secondaryColor: empowered ? accentColor : new Color(255, 86, 102),
            coreColor: coreColor,
            intensity: (empowered ? 1.35f : 1.05f) * fade
        );

        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        int streakCount = empowered ? 7 : 5;
        for (int s = 0; s < streakCount; s++)
        {
            float frac = streakCount == 1 ? 0f : (s / (float)(streakCount - 1)) * 2f - 1f;
            float h = Hash01(seed + s * 17.3f);
            float streakStartU = 0.02f + 0.14f * h + lifeProgress * 0.18f;
            float streakLen = curLength * MathHelper.Lerp(0.45f, 0.82f, 1f - MathF.Abs(frac) * 0.45f) * (1f - lifeProgress * 0.25f);
            float streakThick = MathHelper.Lerp(empowered ? 14f : 9.5f, 3.2f, MathF.Abs(frac)) * widthDecay;
            Vector2 root = startScreen + forward * (curLength * streakStartU) + perp * (frac * (empowered ? 22f : 15f) * widthDecay);

            sb.Draw(needle, root, null, Emission(s % 2 == 0 ? primaryColor : (empowered ? accentColor : coreColor), 0.78f * fade),
                beamAngle + frac * 0.018f, needleOrig, new Vector2(streakLen / needle.Width, streakThick / needle.Height), SpriteEffects.None, 0f);
        }

        Vector2 shockOrig = shock.Size() * 0.5f;
        int ringCount = empowered ? 5 : 4;
        for (int r = 0; r < ringCount; r++)
        {
            float local = (lifeProgress - 0.045f * r) / (0.58f + 0.03f * r);
            if (local <= 0f || local >= 1f)
                continue;

            float front = 1f - MathF.Pow(1f - local, 2.4f);
            float distAlong = 26f + front * curLength * (0.76f - 0.095f * r);
            float taperAtRing = EvaluateBeamTaper(Math.Clamp(distAlong / MathF.Max(1f, curLength), 0f, 1f));
            float ringDiam = MathHelper.Lerp(38f, (empowered ? 156f : 114f) - r * 10f, front) * vs * Math.Clamp(0.45f + taperAtRing * 0.65f, 0.35f, 1.15f);
            float ringFade = MathF.Pow(1f - local, 1.45f) * fade;

            Vector2 ringPos = startScreen + forward * distAlong;
            Vector2 scale25D = new((ringDiam * 0.30f) / shock.Width, ringDiam / shock.Height);
            Color ringCol = r == 0 ? primaryColor : (empowered && r % 2 == 1 ? accentColor : primaryColor);

            sb.Draw(shock, ringPos, null, Surface(darkColor, 0.70f * ringFade), beamAngle, shockOrig, scale25D * 1.10f, SpriteEffects.None, 0f);
            sb.Draw(shock, ringPos, null, Emission(ringCol, 0.94f * ringFade), beamAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
            sb.Draw(shock, ringPos, null, Emission(coreColor, 0.76f * ringFade), beamAngle, shockOrig, scale25D * 0.90f, SpriteEffects.None, 0f);
        }

        DrawCrimsonLightning(
            startWorldPos: startWorld,
            endWorldPos: startWorld + forward * (curLength * 0.96f),
            progress: lifeProgress,
            seed: seed + 4.7f,
            intensity: (empowered ? 1.50f : 1.20f) * fade,
            blackMode: true,
            tint: primaryColor,
            transformMatrix: activeTransform
        );

        float boltStep = MathF.Floor(time * 30f) + ageTicks / 2;
        int spineCount = empowered ? 3 : 2;
        for (int c = 0; c < spineCount; c++)
        {
            float cSeed = boltStep * 7.3f + seed + c * 29.1f;
            float sideOff = (c - (spineCount - 1) * 0.5f) * (empowered ? 15f : 10f) * widthDecay;
            Vector2 bStart = startScreen + perp * sideOff;
            Vector2 bEnd = startScreen + forward * (curLength * (0.94f - c * 0.08f));

            DrawBlackLightningArc(
                sb, bStart, bEnd,
                segments: 11,
                jagAmplitude: (empowered ? 22f : 15.5f) * vs * (0.55f + 0.45f * MathF.Min(1f, widthDecay)),
                thickness: (empowered ? 4.2f : 3.0f) * MathF.Max(0.45f, widthDecay),
                edgeColor: c == 0 ? primaryColor : (empowered ? accentColor : primaryColor),
                seed: cSeed,
                withFork: false,
                opacity: 0.98f * fade
            );
        }

        int branchCount = empowered ? 10 : 7;
        for (int b = 0; b < branchCount; b++)
        {
            float s = boltStep * 11.7f + seed + b * 37.3f;
            float alongU = MathHelper.Lerp(0.06f, 0.88f, (b + 0.35f + Hash01(s + 1.9f) * 0.45f) / branchCount);
            float localTaper = EvaluateBeamTaper(alongU);
            Vector2 root = startScreen + forward * (curLength * alongU);

            float sideSign = (b % 2 == 0) ? 1f : -1f;
            float spreadAng = beamAngle + sideSign * MathHelper.Lerp(0.28f, 1.12f, Hash01(s + 5.1f));
            float branchLen = MathHelper.Lerp(42f, empowered ? 118f : 86f, Hash01(s + 8.7f)) * vs * (0.48f + 0.65f * localTaper);

            DrawBlackLightningArc(
                sb, root, root + spreadAng.ToRotationVector2() * branchLen,
                segments: empowered ? 5 : 4,
                jagAmplitude: (empowered ? 16f : 11.5f) * vs,
                thickness: (empowered ? 3.3f : 2.6f) * vs * (0.55f + 0.55f * localTaper),
                edgeColor: empowered && b % 3 == 0 ? accentColor : primaryColor,
                seed: s,
                withFork: true,
                opacity: 0.96f * fade
            );
        }

        if (empowered && fade > 0.15f)
        {
            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: startScreen,
                endScreenPos: startScreen + forward * (curLength * 0.86f),
                seed: boltStep * 5.1f + seed + 88.3f,
                thicknessPx: 3.2f * widthDecay,
                maxDisplacementPx: 24f * vs,
                opacity: 0.82f * fade,
                darkShadowColor: darkColor,
                primaryGlowColor: accentColor,
                coreColor: Color.White,
                spawnBranches: true
            );
        }

        DrawSharpCrossFlare(
            screenPos: startScreen,
            forwardRotation: beamAngle,
            progress: Math.Clamp(lifeProgress * 1.15f, 0f, 1f),
            maxLengthPx: (empowered ? 265f : 185f) * vs,
            maxThicknessPx: (empowered ? 20f : 14f) * vs,
            darkColor: darkColor,
            glowColor: primaryColor,
            coreColor: empowered ? accentColor : coreColor,
            opacity: fade,
            crossRatio: empowered ? 0.68f : 0.54f
        );

        sb.Draw(star, endScreen, null, Emission(empowered ? accentColor : primaryColor, 0.88f * fade),
            beamAngle, star.Size() * 0.5f, new Vector2(((empowered ? 110f : 74f) * vs) / star.Width, ((empowered ? 10f : 7f) * widthDecay) / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, endScreen, null, Emission(coreColor, 0.90f * fade),
            beamAngle, star.Size() * 0.5f, new Vector2(((empowered ? 70f : 46f) * vs) / star.Width, ((empowered ? 4.0f : 2.6f) * widthDecay) / star.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 2. ЦЕПНАЯ МОЛНИЯ ПКМ (CRIMSON REVENANT)
    // =========================================================================

    public static void DrawCrimsonChainLightningArc(
        SpriteBatch sb,
        IReadOnlyList<Vector2> nodesWorld,
        float lifeProgress,
        float seed,
        int ageTicks,
        Color darkColor,
        Color primaryColor,
        Color accentColor,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || nodesWorld.Count < 2 || lifeProgress >= 1f)
            return;

        float fade = MathF.Pow(1f - Math.Clamp(lifeProgress, 0f, 1f), 1.32f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float boltStep = MathF.Floor(time * 32f) + ageTicks / 2;
        Matrix activeTransform = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < nodesWorld.Count - 1; i++)
        {
            Vector2 aWorld = nodesWorld[i];
            Vector2 bWorld = nodesWorld[i + 1];
            Vector2 aScreen = aWorld - Main.screenPosition;
            Vector2 bScreen = bWorld - Main.screenPosition;
            float hopFalloff = MathF.Pow(0.92f, i);
            float segSeed = boltStep * 9.3f + seed + i * 43.1f;

            DrawCrimsonLightning(
                startWorldPos: aWorld,
                endWorldPos: bWorld,
                progress: lifeProgress,
                seed: seed + i * 7.7f,
                intensity: 1.45f * fade * hopFalloff,
                blackMode: i % 2 == 1,
                tint: i == 0 ? accentColor : primaryColor,
                transformMatrix: activeTransform
            );

            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: aScreen,
                endScreenPos: bScreen,
                seed: segSeed,
                thicknessPx: (i == 0 ? 5.6f : 4.2f) * hopFalloff * (0.4f + 0.6f * fade),
                maxDisplacementPx: 28f * hopFalloff,
                opacity: 0.96f * fade,
                darkShadowColor: darkColor,
                primaryGlowColor: i == 0 ? primaryColor : Color.Lerp(primaryColor, accentColor, 0.35f),
                coreColor: coreColor,
                spawnBranches: true
            );

            DrawBlackLightningArc(
                sb, aScreen, bScreen,
                segments: 7,
                jagAmplitude: 24f * hopFalloff,
                thickness: 3.6f * hopFalloff * (0.45f + 0.55f * fade),
                edgeColor: primaryColor,
                seed: segSeed + 19.7f,
                withFork: true,
                opacity: 0.94f * fade
            );

            sb.Draw(bloom, bScreen, null, Emission(primaryColor, 0.55f * fade * hopFalloff),
                0f, bloom.Size() * 0.5f, (88f * hopFalloff) / bloom.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(
                screenPos: bScreen,
                forwardRotation: (bScreen - aScreen).ToRotation(),
                progress: lifeProgress,
                maxLengthPx: 145f * hopFalloff,
                maxThicknessPx: 12f * hopFalloff,
                darkColor: darkColor,
                glowColor: primaryColor,
                coreColor: accentColor,
                opacity: fade,
                crossRatio: 0.72f
            );
        }
    }

    // =========================================================================
    // 3. 3D Z-ГЛУБИННЫЙ ЗАОСТРЁННЫЙ ЗАРЯД (ABYSSAL NADIR)
    // =========================================================================

    public static void DrawAbyssalNadirDepthLance(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        ReadOnlySpan<float> trailZ,
        Vector2 startWorld,
        float startZ,
        Vector2 targetWorld,
        Vector2 parallaxAnchorWorld,
        float parallaxStrength,
        float flightProgress,
        float headScreenAngle,
        float seed,
        int ageTicks,
        Color darkColor,
        Color primaryColor,
        Color accentColor,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || trailWorld.Length < 1)
            return;

        float time = Main.GlobalTimeWrappedHourly;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D tapered = TaperedRay;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D shock = SoftShockwaveRing;
        Texture2D needle = ElongatedNeedleRay;

        Color pitchBlack = new(2, 0, 4);

        // 1. Глубинный портал-вспышка в точке спавна ЗА персонажем в глубоком Z
        if (flightProgress < 0.44f)
        {
            float portalT = flightProgress / 0.44f;
            float portalFade = MathF.Sin(portalT * MathHelper.Pi);
            Vector2 startScreen = ProjectAbyssDepthPoint(startWorld, startZ, parallaxAnchorWorld, parallaxStrength);
            float pScale = 1f / MathF.Max(1f, startZ * 0.72f);
            float portalDiam = MathHelper.Lerp(95f, 260f, portalT) * pScale;

            sb.Draw(bloom, startScreen, null, Emission(primaryColor, 0.76f * portalFade),
                0f, bloom.Size() * 0.5f, (portalDiam * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, startScreen, null, Surface(pitchBlack, 0.94f * portalFade),
                0f, bloom.Size() * 0.5f, (portalDiam * 0.72f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, startScreen, null, Emission(primaryColor, 0.88f * portalFade),
                time * 3.5f + seed, shock.Size() * 0.5f, portalDiam / shock.Width, SpriteEffects.None, 0f);
            DrawSymmetricStar(sb, startScreen, portalDiam * 1.35f, MathF.Max(3f, portalDiam * 0.16f), primaryColor, portalFade * 0.88f);
        }

        // 2. Сжимающийся оккультный маркер на цели
        Vector2 targetScreen = targetWorld - Main.screenPosition;
        float lockEase = 1f - MathF.Pow(1f - flightProgress, 2.2f);
        float targetRadius = MathHelper.Lerp(56f, 14f, lockEase);
        float targetAlpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp(flightProgress / 0.18f, 0f, 1f)) * (0.48f + 0.52f * flightProgress);

        sb.Draw(shock, targetScreen, null, Surface(pitchBlack, 0.65f * targetAlpha),
            time * 4.5f + seed, shock.Size() * 0.5f, (targetRadius * 2.15f) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, targetScreen, null, Emission(primaryColor, 0.74f * targetAlpha),
            -time * 5.2f + seed, shock.Size() * 0.5f, (targetRadius * 2.0f) / shock.Width, SpriteEffects.None, 0f);

        if (flightProgress > 0.62f)
        {
            float warn = (flightProgress - 0.62f) / 0.38f;
            float crossSpan = MathHelper.Lerp(68f, 22f, warn);
            float rot = headScreenAngle + (1f - warn) * 1.25f;
            for (int k = 0; k < 2; k++)
            {
                float a = rot + k * MathHelper.PiOver2;
                sb.Draw(star, targetScreen, null, Emission(primaryColor, 0.82f * warn),
                    a, star.Size() * 0.5f, new Vector2(crossSpan / star.Width, (6.0f + 3f * warn) / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, targetScreen, null, Surface(pitchBlack, 0.90f * warn),
                    a, star.Size() * 0.5f, new Vector2((crossSpan * 0.78f) / star.Width, (2.6f + 1.5f * warn) / star.Height), SpriteEffects.None, 0f);
            }
        }

        Vector2 headScreen = ProjectAbyssDepthPoint(trailWorld[0], trailZ[0], parallaxAnchorWorld, parallaxStrength);
        float headZ = MathF.Max(0.85f, trailZ[0]);
        float headScale = Math.Clamp(1.0f / headZ, 0.12f, 1.38f);
        float nearBoost = MathHelper.SmoothStep(0f, 1f, Math.Clamp((3.6f - headZ) / 2.6f, 0f, 1f));

        // 3. 3D ПЕРСПЕКТИВНАЯ ПАРАБОЛА С НАСТОЯЩИМ ПАРАЛЛАКС-ЭХО И ЧИСТО ЧЁРНЫМ ЯДРОМ!
        if (trailWorld.Length >= 2)
        {
            int count = trailWorld.Length;
            float maxIdx = Math.Max(1f, count - 1);
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

            // 3a. Глубинное параллакс-эхо (чуть дальше по Z -> даёт сильный 3D-объём при движении!)
            for (int i = count - 1; i >= 2; i -= 2)
            {
                Vector2 eA = ProjectAbyssDepthPoint(trailWorld[i], trailZ[i] * 1.18f, parallaxAnchorWorld, parallaxStrength * 1.35f);
                Vector2 eB = ProjectAbyssDepthPoint(trailWorld[i - 2], trailZ[i - 2] * 1.18f, parallaxAnchorWorld, parallaxStrength * 1.35f);
                Vector2 d = eB - eA;
                float l = d.Length();
                if (l < 0.5f) continue;

                float u = i / maxIdx;
                float ds = Math.Clamp(1f / MathF.Max(1f, trailZ[i] * 1.18f), 0.10f, 1.0f);
                float a = MathF.Pow(1f - u, 0.9f) * 0.34f * ds;
                sb.Draw(ribbon, eA, null, Emission(accentColor, a),
                    d.ToRotation(), ribOrig, new Vector2((l + 2f) / ribbon.Width, (24f * ds * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
            }

            // 3b. Основная дуга: алая внешняя корона -> ЧИСТО ЧЁРНОЕ ПЛОТНОЕ ЯДРО!
            for (int i = count - 1; i >= 1; i--)
            {
                Vector2 pA = ProjectAbyssDepthPoint(trailWorld[i], trailZ[i], parallaxAnchorWorld, parallaxStrength);
                Vector2 pB = ProjectAbyssDepthPoint(trailWorld[i - 1], trailZ[i - 1], parallaxAnchorWorld, parallaxStrength);
                Vector2 delta = pB - pA;
                float segLen = delta.Length();
                if (segLen < 0.25f)
                    continue;

                float u = i / maxIdx;
                float zLocal = MathF.Max(0.85f, (trailZ[i] + trailZ[i - 1]) * 0.5f);
                float depthScale = Math.Clamp(1.0f / zLocal, 0.12f, 1.38f);
                float taper = MathF.Pow(1f - u, 1.24f);
                float alpha = MathF.Pow(1f - u, 0.72f) * MathHelper.Lerp(0.46f, 1.0f, depthScale);

                float segAngle = delta.ToRotation();
                float drawLen = segLen + 3.0f;

                float rimW = 36f * depthScale * taper;
                float blackCoreW = 21f * depthScale * taper;

                // Багровая внешняя обводка-сияние
                sb.Draw(ribbon, pA, null, Emission(primaryColor, 0.96f * alpha),
                    segAngle, ribOrig, new Vector2(drawLen / ribbon.Width, rimW / ribbon.Height), SpriteEffects.None, 0f);
                // ЧИСТО ЧЁРНОЕ ЯДРО СТРЕЛЫ И ШЛЕЙФА!
                sb.Draw(ribbon, pA, null, Surface(pitchBlack, 0.99f * alpha),
                    segAngle, ribOrig, new Vector2(drawLen / ribbon.Width, blackCoreW / ribbon.Height), SpriteEffects.None, 0f);
            }

            // Заострённый хвостовой шпиль (чёрный в алой кромке)
            Vector2 tailA = ProjectAbyssDepthPoint(trailWorld[^1], trailZ[^1], parallaxAnchorWorld, parallaxStrength);
            Vector2 tailB = ProjectAbyssDepthPoint(trailWorld[^2], trailZ[^2], parallaxAnchorWorld, parallaxStrength);
            float tailAngle = (tailA - tailB).ToRotation();
            float tailDepthScale = Math.Clamp(1f / MathF.Max(1f, trailZ[^1]), 0.12f, 1f);
            sb.Draw(tapered, tailA, null, Emission(primaryColor, 0.80f * tailDepthScale),
                tailAngle, new Vector2(0f, tapered.Height * 0.5f),
                new Vector2((62f * tailDepthScale) / tapered.Width, (11f * tailDepthScale) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, tailA, null, Surface(pitchBlack, 0.95f * tailDepthScale),
                tailAngle, new Vector2(0f, tapered.Height * 0.5f),
                new Vector2((52f * tailDepthScale) / tapered.Width, (6f * tailDepthScale) / tapered.Height), SpriteEffects.None, 0f);

            if (trailWorld.Length >= 5 && headScale > 0.22f)
            {
                int midIdx = Math.Min(trailWorld.Length - 1, 12);
                Vector2 midScreen = ProjectAbyssDepthPoint(trailWorld[midIdx], trailZ[midIdx], parallaxAnchorWorld, parallaxStrength);
                float boltStep = MathF.Floor(time * 28f) + ageTicks / 2;

                DrawBlackLightningArc(
                    sb, headScreen, midScreen,
                    segments: 6,
                    jagAmplitude: 18f * headScale,
                    thickness: 3.4f * headScale,
                    edgeColor: primaryColor,
                    seed: boltStep * 13.1f + seed,
                    withFork: true,
                    opacity: 0.94f * Math.Clamp(headScale * 1.30f, 0f, 1f)
                );
            }
        }

        // 4. ЗАОСТРЁННАЯ ГОЛОВА-КОПЬЁ С ЧИСТО ЧЁРНЫМ ЯДРОМ И АЛОЙ КОРОНОЙ!
        Vector2 forward = headScreenAngle.ToRotationVector2();
        float spearLen = MathHelper.Lerp(34f, 134f, headScale);
        float spearThick = MathHelper.Lerp(7.5f, 30f, headScale);

        sb.Draw(bloom, headScreen, null, Emission(primaryColor, 0.60f + 0.25f * nearBoost),
            0f, bloom.Size() * 0.5f, (spearLen * 0.92f) / bloom.Width, SpriteEffects.None, 0f);

        Vector2 noseCenter = headScreen + forward * (8f * headScale);
        // Внешний алый ореол-лезвие
        sb.Draw(diamond, noseCenter, null, Emission(primaryColor, 0.99f),
            headScreenAngle, diamond.Size() * 0.5f,
            new Vector2((spearLen * 1.18f) / diamond.Width, (spearThick * 1.24f) / diamond.Height), SpriteEffects.None, 0f);
        // Внутренний резкий обод
        sb.Draw(diamond, noseCenter, null, Emission(coreColor, 0.42f),
            headScreenAngle, diamond.Size() * 0.5f,
            new Vector2((spearLen * 1.06f) / diamond.Width, (spearThick * 0.96f) / diamond.Height), SpriteEffects.None, 0f);
        // ЧИСТО ЧЁРНОЕ ОСТРОЕ ЯДРО НАКОНЕЧНИКА!
        sb.Draw(diamond, noseCenter, null, Surface(pitchBlack, 0.99f),
            headScreenAngle, diamond.Size() * 0.5f,
            new Vector2((spearLen * 0.96f) / diamond.Width, (spearThick * 0.76f) / diamond.Height), SpriteEffects.None, 0f);

        if (nearBoost > 0.15f)
        {
            float ringD = 64f * headScale * (0.75f + 0.45f * nearBoost);
            Vector2 rScale = new((ringD * 0.32f) / shock.Width, ringD / shock.Height);
            sb.Draw(shock, headScreen - forward * (10f * headScale), null, Surface(pitchBlack, 0.80f * nearBoost),
                headScreenAngle, shock.Size() * 0.5f, rScale * 1.14f, SpriteEffects.None, 0f);
            sb.Draw(shock, headScreen - forward * (10f * headScale), null, Emission(primaryColor, 0.92f * nearBoost),
                headScreenAngle, shock.Size() * 0.5f, rScale, SpriteEffects.None, 0f);

            Vector2 needleOrig = new(0f, needle.Height * 0.5f);
            for (int k = -1; k <= 1; k += 2)
            {
                float sAng = headScreenAngle + MathHelper.Pi + k * 0.24f;
                sb.Draw(needle, headScreen, null, Emission(primaryColor, 0.78f * nearBoost),
                    sAng, needleOrig, new Vector2((94f * headScale) / needle.Width, (6.0f * headScale) / needle.Height), SpriteEffects.None, 0f);
                sb.Draw(needle, headScreen, null, Surface(pitchBlack, 0.95f * nearBoost),
                    sAng, needleOrig, new Vector2((82f * headScale) / needle.Width, (3.2f * headScale) / needle.Height), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // 4. МОЩНЫЙ ВЗРЫВ СТОЛКНОВЕНИЯ ABYSSAL NADIR
    // =========================================================================

    /// <summary>
    /// Рисует живые языки ЧЁРНОГО ПЛАМЕНИ с раскалённой багровой обводкой, разлетающиеся во все стороны от эпицентра (360°),
    /// без сплошных конусных столбов.
    /// </summary>
    public static void DrawRadialBlackFlameTongues(
        SpriteBatch sb,
        Vector2 screenCenter,
        float radiusPx,
        float progress,
        float seed,
        int tongueCount,
        Color darkColor,
        Color crimsonColor,
        Color coreColor,
        float opacity = 1f)
    {
        float fade = MathF.Pow(1f - Math.Clamp(progress, 0f, 1f), 1.30f) * opacity;
        if (fade <= 0.01f)
            return;

        float ease = 1f - MathF.Pow(1f - progress, 2.35f);
        Texture2D diamond = SoftSharpDiamond;
        Texture2D tapered = TaperedRay;
        Vector2 diamOrig = new(0f, diamond.Height * 0.5f);
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        for (int i = 0; i < tongueCount; i++)
        {
            float h1 = Hash01(seed + i * 19.3f);
            float h2 = Hash01(seed + i * 37.7f);
            float h3 = Hash01(seed + i * 59.1f);

            float baseAng = (MathHelper.TwoPi * i / tongueCount) + (h1 - 0.5f) * 0.44f;
            float curl = (h2 >= 0.5f ? 1f : -1f) * progress * (0.28f + 0.30f * h3);
            float ang = baseAng + curl;

            float slide = MathHelper.Lerp(6f, radiusPx * (0.24f + 0.36f * h2), ease);
            float len = radiusPx * MathHelper.Lerp(0.36f, 0.92f, h1) * (0.55f + 0.55f * ease) * (1f - progress * 0.35f);
            float width = MathHelper.Lerp(18f, 44f, h3) * (0.45f + 0.55f * fade);

            Vector2 root = screenCenter + baseAng.ToRotationVector2() * slide;

            // Внешняя алая корона огня
            sb.Draw(diamond, root, null, Emission(crimsonColor, 0.92f * fade),
                ang, diamOrig, new Vector2((len * 1.18f) / diamond.Width, (width * 1.32f) / diamond.Height), SpriteEffects.None, 0f);
            // Тонкая горячая кромка
            sb.Draw(diamond, root, null, Emission(coreColor, 0.46f * fade),
                ang, diamOrig, new Vector2((len * 1.07f) / diamond.Width, (width * 1.10f) / diamond.Height), SpriteEffects.None, 0f);
            // Угольно-чёрный язык пламени строго внутри багровой каймы!
            sb.Draw(diamond, root, null, Surface(darkColor, 0.99f * fade),
                ang, diamOrig, new Vector2((len * 0.94f) / diamond.Width, (width * 0.84f) / diamond.Height), SpriteEffects.None, 0f);

            // Вторичный тонкий чёрный «ус» пламени со смещением
            if (i % 2 == 0)
            {
                float wispAng = ang + (h3 >= 0.5f ? 0.18f : -0.18f);
                sb.Draw(tapered, root + ang.ToRotationVector2() * (len * 0.25f), null, Surface(Color.Black, 0.95f * fade),
                    wispAng, tapOrig, new Vector2((len * 0.78f) / tapered.Width, (width * 0.46f) / tapered.Height), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// Рисует игрока, превратившегося в заострённую чёрно-багровую энергетическую стрелу во время ПКМ-полёта.
    /// </summary>
    public static void DrawPlayerAsBlackArrow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float progress,
        float seed,
        int ageTicks)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 forward = angle.ToRotationVector2();

        Color voidBlack = new(3, 0, 6);
        Color crimson = new(235, 16, 48);
        Color coreCol = new(255, 206, 218);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D shock = SoftShockwaveRing;

        // 1. Плотный чёрно-багровый шлейф за стрелой-игроком
        if (trailWorld.Length >= 2)
        {
            int count = trailWorld.Length;
            float maxIdx = Math.Max(1f, count - 1);
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

            for (int i = count - 1; i >= 1; i--)
            {
                Vector2 pA = trailWorld[i] - Main.screenPosition;
                Vector2 pB = trailWorld[i - 1] - Main.screenPosition;
                Vector2 delta = pB - pA;
                float segLen = delta.Length();
                if (segLen < 0.3f)
                    continue;

                float u = i / maxIdx;
                float taper = MathF.Pow(1f - u, 1.30f);
                float alpha = MathF.Pow(1f - u, 0.80f);
                float segAngle = delta.ToRotation();
                float drawLen = segLen + 3.0f;

                sb.Draw(ribbon, pA, null, Emission(crimson, 0.94f * alpha),
                    segAngle, ribOrig, new Vector2(drawLen / ribbon.Width, (38f * taper) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, pA, null, Surface(voidBlack, 0.98f * alpha),
                    segAngle, ribOrig, new Vector2(drawLen / ribbon.Width, (24f * taper) / ribbon.Height), SpriteEffects.None, 0f);
                // Ядро остаётся чисто чёрным в алой короне!
            }

            // Чёрные молнии, обвивающие траекторию игрока-стрелы
            if (count >= 4)
            {
                int midIdx = Math.Min(count - 1, 9);
                DrawBlackLightningArc(
                    sb, headScreen, trailWorld[midIdx] - Main.screenPosition,
                    segments: 6, jagAmplitude: 18f, thickness: 3.6f,
                    edgeColor: crimson, seed: seed + (ageTicks / 2) * 17.3f, withFork: true, opacity: 0.96f
                );
            }
        }

        // 2. Угольно-чёрное тело стрелы в горящей алой кромке
        sb.Draw(bloom, headScreen, null, Surface(voidBlack, 0.88f), 0f, bloom.Size() * 0.5f, 118f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(crimson, 0.62f), 0f, bloom.Size() * 0.5f, 102f / bloom.Width, SpriteEffects.None, 0f);

        Vector2 nose = headScreen + forward * 12f;
        sb.Draw(diamond, nose, null, Emission(crimson, 0.98f),
            angle, diamond.Size() * 0.5f, new Vector2(138f / diamond.Width, 34f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, nose, null, Surface(voidBlack, 0.99f),
            angle, diamond.Size() * 0.5f, new Vector2(118f / diamond.Width, 21f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, nose + forward * 4f, null, Surface(voidBlack, 0.99f),
            angle, diamond.Size() * 0.5f, new Vector2(114f / diamond.Width, 19f / diamond.Height), SpriteEffects.None, 0f);

        // 3. Два 2.5D-кольца сжатия на корпусе стрелы
        Vector2 shockOrig = shock.Size() * 0.5f;
        float rPulse = 1f + 0.12f * MathF.Sin(time * 24f);
        Vector2 s25 = new((64f * 0.30f * rPulse) / shock.Width, (64f * rPulse) / shock.Height);
        sb.Draw(shock, headScreen - forward * 12f, null, Surface(voidBlack, 0.80f), angle, shockOrig, s25 * 1.12f, SpriteEffects.None, 0f);
        sb.Draw(shock, headScreen - forward * 12f, null, Emission(crimson, 0.94f), angle, shockOrig, s25, SpriteEffects.None, 0f);
    }

    private static void DrawAbyssalNadirImpactEffect(SpriteBatch sb, in RevenantTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.30f);
        float ease = 1f - MathF.Pow(1f - p, 2.45f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = v.WorldPos - Main.screenPosition;
        float backAngle = v.Angle + MathHelper.Pi;
        Vector2 backDir = backAngle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D needle = ElongatedNeedleRay;

        // 1. Чёрно-багровый BurningShockwave (БЕЗ чёрной дыры / аккреционного вихря в центре!)
        BurningShockwaveProfile wave = AbyssalNadirImpactWave with
        {
            MaxRadiusPx = v.MaxRadius * 1.25f,
            Seed = v.Seed
        };
        DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.05f, transformMatrix: view);

        DrawDimensionalTear(
            worldCenter: v.WorldPos,
            rotation: v.Angle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(92f, 255f, ease),
            widthPx: 48f * fade,
            openProgress: fade,
            seed: v.Seed,
            abyssColor: v.DarkColor,
            nebulaColor: v.PrimaryColor,
            rimColor: v.CoreColor,
            intensity: 1.48f * fade,
            transformMatrix: view
        );

        Draw3DGyroscopeQuad(
            sb, DemonicRuneRing, v.WorldPos,
            radiusPx: MathHelper.Lerp(32f, v.MaxRadius * 0.85f, ease),
            spinZ: time * 4.2f + v.Seed,
            pitchX: 0.95f,
            yawY: 0.42f,
            rollAfterZ: v.Angle,
            tint: v.PrimaryColor * (0.78f * fade),
            additive: true,
            transformMatrix: view
        );

        // 3. Языки ЧЁРНОГО ПЛАМЕНИ, разлетающиеся во все стороны 360° (вместо конусного столба!)
        DrawRadialBlackFlameTongues(
            sb, center,
            radiusPx: v.MaxRadius * 1.30f,
            progress: p,
            seed: v.Seed + 3.7f,
            tongueCount: 14,
            darkColor: v.DarkColor,
            crimsonColor: v.PrimaryColor,
            coreColor: v.CoreColor,
            opacity: 0.98f
        );

        // 4. Каскадные 2.5D кольца + клинья света, бьющие ОБРАТНО по траектории прилёта
        Vector2 shockOrig = shock.Size() * 0.5f;
        for (int w = 0; w < 3; w++)
        {
            float local = (p - w * 0.08f) / (1f - w * 0.08f);
            if (local <= 0f || local >= 1f)
                continue;

            float wEase = 1f - MathF.Pow(1f - local, 2.35f);
            float wFade = MathF.Pow(1f - local, 1.35f) * fade;
            float travel = MathHelper.Lerp(10f, 134f + w * 26f, wEase);
            float diam = MathHelper.Lerp(40f, 182f + w * 24f, wEase);
            Vector2 ringPos = center + backDir * travel;
            Vector2 scale25D = new((diam * 0.34f) / shock.Width, diam / shock.Height);

            sb.Draw(shock, ringPos, null, Surface(v.DarkColor, 0.85f * wFade), backAngle, shockOrig, scale25D * 1.14f, SpriteEffects.None, 0f);
            sb.Draw(shock, ringPos, null, Emission(w == 0 ? v.PrimaryColor : v.CoreColor, (w == 0 ? 0.90f : 0.68f) * wFade),
                backAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
        }

        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        for (int r = 0; r < 7; r++)
        {
            float frac = (r / 6f) * 2f - 1f;
            float h = Hash01(v.Seed + r * 17.1f);
            float ang = backAngle + frac * 0.56f;
            float len = MathHelper.Lerp(82f, 210f, 1f - MathF.Abs(frac) * 0.4f) * (0.7f + 0.3f * h) * ease;
            float thick = MathHelper.Lerp(13f, 3.8f, MathF.Abs(frac)) * fade;
            Vector2 root = center + ang.ToRotationVector2() * (12f + 38f * ease * h);

            sb.Draw(needle, root, null, Emission(v.PrimaryColor, 0.88f * fade), ang, needleOrig, new Vector2((len * 1.04f) / needle.Width, (thick * 1.38f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root, null, Surface(v.DarkColor, 0.96f * fade), ang, needleOrig, new Vector2(len / needle.Width, (thick * 0.72f) / needle.Height), SpriteEffects.None, 0f);
        }

        // 5. Радиальные побеги ЧЁРНОЙ молнии во все стороны (360°)
        if (p < 0.78f)
        {
            float boltAlpha = MathF.Pow(1f - p / 0.78f, 1.15f);
            DrawCrimsonLightning(
                startWorldPos: v.WorldPos,
                endWorldPos: v.WorldPos + backDir * (v.MaxRadius * 1.55f * ease),
                progress: p,
                seed: v.Seed + 11.4f,
                intensity: 1.40f * boltAlpha,
                blackMode: true,
                tint: v.PrimaryColor,
                transformMatrix: view
            );

            for (int b = 0; b < 7; b++)
            {
                float ang = (MathHelper.TwoPi * b / 7f) + (Hash01(v.Seed + b * 13.7f) - 0.5f) * 0.38f;
                Vector2 bEnd = center + ang.ToRotationVector2() * (v.MaxRadius * MathHelper.Lerp(0.75f, 1.38f, ease));
                DrawBlackLightningArc(sb, center, bEnd, 5, 20f, 3.8f, v.PrimaryColor, v.Seed + b * 27.3f, withFork: true, opacity: boltAlpha);
            }
        }

        // 6. Чистый алый отблеск + бритвенный CrossFlare в точке взрыва (без чёрной сферы в центре!)
        sb.Draw(bloom, center, null, Emission(v.PrimaryColor, 0.42f * fade),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(42f, 88f, ease) / bloom.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: center,
            forwardRotation: v.Angle,
            progress: p,
            maxLengthPx: 330f,
            maxThicknessPx: 22f,
            darkColor: v.DarkColor,
            glowColor: v.PrimaryColor,
            coreColor: v.CoreColor,
            opacity: fade,
            crossRatio: 0.76f
        );
    }

    private static void DrawNadirArrowDepartureEffect(SpriteBatch sb, in RevenantTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.25f);
        float ease = 1f - MathF.Pow(1f - p, 2.4f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = v.WorldPos - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(bloom, center, null, Surface(v.DarkColor, 0.90f * fade),
            0f, bloom.Size() * 0.5f, (v.MaxRadius * 1.45f) / bloom.Width, SpriteEffects.None, 0f);

        DrawDimensionalTear(
            worldCenter: v.WorldPos,
            rotation: v.Angle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(110f, 275f, ease),
            widthPx: 54f * fade,
            openProgress: fade,
            seed: v.Seed,
            abyssColor: v.DarkColor,
            nebulaColor: v.PrimaryColor,
            rimColor: v.CoreColor,
            intensity: 1.55f * fade,
            transformMatrix: view
        );

        DrawAccretionVortex(
            worldCenter: v.WorldPos,
            diameterPx: MathHelper.Lerp(95f, 230f, ease),
            intensity: 1.45f * fade,
            suctionSpeed: 11f,
            darkColor: v.DarkColor,
            primaryColor: v.PrimaryColor,
            coreColor: v.CoreColor,
            transformMatrix: view
        );

        DrawOccultPentagramSeal(
            sb: sb,
            screenCenter: center,
            radiusPx: MathHelper.Lerp(42f, 112f, ease),
            aimRotation: v.Angle,
            spinRotation: time * 4.5f + v.Seed,
            opacity: fade,
            darkColor: v.DarkColor,
            crimsonColor: v.PrimaryColor,
            coreColor: v.CoreColor,
            flashProgress: Math.Clamp(1f - p * 3.2f, 0f, 1f),
            profile: RevenantMuzzleSealProfile
        );

        DrawRadialBlackFlameTongues(sb, center, v.MaxRadius * 1.15f, p, v.Seed + 6.1f, 12, v.DarkColor, v.PrimaryColor, v.CoreColor, 0.95f);

        if (p < 0.72f)
        {
            float boltAlpha = MathF.Pow(1f - p / 0.72f, 1.15f);
            for (int b = 0; b < 6; b++)
            {
                float a = (MathHelper.TwoPi * b / 6f) + v.Seed;
                DrawBlackLightningArc(sb, center, center + a.ToRotationVector2() * (v.MaxRadius * 1.15f * ease), 5, 22f, 3.8f, v.PrimaryColor, v.Seed + b * 23f, true, boltAlpha);
            }
        }

        DrawSharpCrossFlare(center, v.Angle, p, 290f, 22f, v.DarkColor, v.PrimaryColor, v.CoreColor, fade, 0.72f);
    }

    private static void DrawNadirArrowArrivalEffect(SpriteBatch sb, in RevenantTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.22f);
        float ease = 1f - MathF.Pow(1f - p, 2.5f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = v.WorldPos - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(bloom, center, null, Surface(v.DarkColor, 0.94f * fade),
            0f, bloom.Size() * 0.5f, (v.MaxRadius * 1.55f * (0.5f + 0.5f * ease)) / bloom.Width, SpriteEffects.None, 0f);

        BurningShockwaveProfile wave = AbyssalNadirImpactWave with
        {
            MaxRadiusPx = v.MaxRadius * 1.15f,
            EdgeThicknessPx = 22f,
            TrailLengthPx = 110f,
            Seed = v.Seed
        };
        DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.18f, transformMatrix: view);

        DrawDimensionalTear(
            worldCenter: v.WorldPos,
            rotation: v.Angle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(130f, v.MaxRadius * 1.45f, ease),
            widthPx: 64f * fade,
            openProgress: fade,
            seed: v.Seed,
            abyssColor: v.DarkColor,
            nebulaColor: v.PrimaryColor,
            rimColor: v.CoreColor,
            intensity: 1.60f * fade,
            transformMatrix: view
        );

        Draw3DGyroscopeQuad(
            sb, DemonicRuneRing, v.WorldPos,
            radiusPx: MathHelper.Lerp(45f, v.MaxRadius * 0.98f, ease),
            spinZ: -time * 5.2f + v.Seed,
            pitchX: 0.85f,
            yawY: -0.55f,
            rollAfterZ: v.Angle,
            tint: v.PrimaryColor * (0.86f * fade),
            additive: true,
            transformMatrix: view,
            passes: 2
        );

        DrawRadialBlackFlameTongues(sb, center, v.MaxRadius * 1.25f, p, v.Seed + 9.4f, 16, v.DarkColor, v.PrimaryColor, v.CoreColor, 1.0f);

        if (p < 0.78f)
        {
            float boltAlpha = MathF.Pow(1f - p / 0.78f, 1.15f);
            for (int b = 0; b < 8; b++)
            {
                float a = (MathHelper.TwoPi * b / 8f) + (Hash01(v.Seed + b * 11.1f) - 0.5f) * 0.3f;
                DrawBlackLightningArc(sb, center, center + a.ToRotationVector2() * (v.MaxRadius * 1.25f * ease), 6, 26f, 4.2f, v.PrimaryColor, v.Seed + b * 31f, true, boltAlpha);
            }
        }

        DrawSharpCrossFlare(center, v.Angle, p, v.MaxRadius * 1.75f, 26f, v.DarkColor, v.PrimaryColor, v.CoreColor, fade, 0.86f);
    }

    private static float EvaluateBeamTaper(float u)
    {
        if (u <= 0f) return 0.78f;
        if (u >= 1f) return 0f;

        if (u < 0.06f)
            return MathHelper.Lerp(0.78f, 1.08f, u / 0.06f);

        if (u < 0.46f)
            return MathHelper.Lerp(1.08f, 0.88f, (u - 0.06f) / 0.40f);

        float tailU = (u - 0.46f) / 0.54f;
        return 0.88f * MathF.Pow(1f - tailU, 1.48f);
    }

    public static void DrawBlackLightningArc(
        SpriteBatch sb,
        Vector2 startScreen,
        Vector2 endScreen,
        int segments,
        float jagAmplitude,
        float thickness,
        Color edgeColor,
        float seed,
        bool withFork = true,
        float opacity = 1f)
    {
        Vector2 delta = endScreen - startScreen;
        float len = delta.Length();
        if (len < 3f || opacity <= 0.01f)
            return;

        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);
        int segCount = Math.Clamp(segments, 2, 16);

        Color rimCol = Emission(edgeColor, 0.96f * opacity);
        Color inkCol = Surface(new Color(3, 0, 6), 0.99f * opacity);

        Vector2 prev = startScreen;
        Vector2 forkOrigin = Vector2.Zero;
        bool hasForkOrigin = false;

        for (int i = 1; i <= segCount; i++)
        {
            float t = i / (float)segCount;
            float env = MathF.Sin(t * MathHelper.Pi);
            float jitter = (Hash01(seed + i * 19.7f) * 2f - 1f) * jagAmplitude * env;
            Vector2 next = i == segCount
                ? endScreen
                : Vector2.Lerp(startScreen, endScreen, t) + perp * jitter;

            float w = thickness * MathHelper.Lerp(1.08f, 0.36f, t);
            DrawBeamSegment(sb, prev, next, w + 3.0f, rimCol);
            DrawBeamSegment(sb, prev, next, w, inkCol);

            if (withFork && !hasForkOrigin && i == segCount / 2)
            {
                forkOrigin = next;
                hasForkOrigin = true;
            }

            prev = next;
        }

        if (withFork && hasForkOrigin)
        {
            float forkSign = Hash01(seed + 71.3f) >= 0.5f ? 1f : -1f;
            float forkAngle = dir.ToRotation() + forkSign * MathHelper.Lerp(0.42f, 1.08f, Hash01(seed + 83.1f));
            Vector2 forkEnd = forkOrigin + forkAngle.ToRotationVector2() * (len * 0.52f);
            DrawBlackLightningArc(sb, forkOrigin, forkEnd, 3, jagAmplitude * 0.58f, thickness * 0.68f, edgeColor, seed + 149.2f, withFork: false, opacity: opacity * 0.90f);
        }
    }

    private static void DrawBackwardRecoilWave(SpriteBatch sb, in RevenantTransientVfx v, float p, Matrix view)
    {
        float ease = 1f - MathF.Pow(1f - p, 2.5f);
        float fade = MathF.Pow(1f - p, 1.42f);
        if (fade <= 0.01f)
            return;

        Vector2 dir = v.Angle.ToRotationVector2();
        Vector2 originScreen = v.WorldPos - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;
        Texture2D ray = TaperedRay;
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(bloom, originScreen + dir * (12f * ease), null, Emission(v.PrimaryColor, 0.52f * fade),
            0f, bloom.Size() * 0.5f, (v.MaxRadius * (0.80f + 0.48f * ease)) / bloom.Width, SpriteEffects.None, 0f);

        for (int r = 0; r < 2; r++)
        {
            float rp = Math.Clamp((p - r * 0.10f) / (1f - r * 0.10f), 0f, 1f);
            if (rp <= 0f)
                continue;

            float rEase = 1f - MathF.Pow(1f - rp, 2.35f);
            float rFade = MathF.Pow(1f - rp, 1.32f);
            float travel = (r == 0 ? 42f : 20f) * rEase;
            float radius = MathHelper.Lerp(20f, v.MaxRadius * (r == 0 ? 1.05f : 0.74f), rEase);
            Vector2 ringPos = originScreen + dir * travel;
            Vector2 ringScale = new Vector2((radius * 0.40f) / ring.Width, (radius * 1.48f) / ring.Height);

            sb.Draw(ring, ringPos, null, Surface(v.DarkColor, 0.80f * rFade), v.Angle, ring.Size() * 0.5f, ringScale * 1.12f, SpriteEffects.None, 0f);
            sb.Draw(ring, ringPos, null, Emission(r == 0 ? v.PrimaryColor : v.CoreColor, (r == 0 ? 0.95f : 0.78f) * rFade),
                v.Angle, ring.Size() * 0.5f, ringScale, SpriteEffects.None, 0f);
        }

        float jetLen = MathHelper.Lerp(36f, v.MaxRadius * 1.48f, ease);
        float jetThick = MathHelper.Lerp(v.Empowered ? 28f : 20f, 3f, p);
        sb.Draw(ray, originScreen, null, Surface(v.DarkColor, 0.76f * fade),
            v.Angle, new Vector2(0f, ray.Height * 0.5f), new Vector2((jetLen * 1.06f) / ray.Width, (jetThick * 1.45f) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, originScreen, null, Emission(v.PrimaryColor, 0.88f * fade),
            v.Angle, new Vector2(0f, ray.Height * 0.5f), new Vector2(jetLen / ray.Width, jetThick / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, originScreen, null, Emission(v.CoreColor, 0.78f * fade),
            v.Angle, new Vector2(0f, ray.Height * 0.5f), new Vector2((jetLen * 0.72f) / ray.Width, (jetThick * 0.40f) / ray.Height), SpriteEffects.None, 0f);

        if (v.Empowered && p < 0.75f)
        {
            DrawCrimsonLightning(
                startWorldPos: v.WorldPos,
                endWorldPos: v.WorldPos + dir * (v.MaxRadius * 1.85f * ease),
                progress: p,
                seed: v.Seed + 9.2f,
                intensity: 1.15f * fade,
                blackMode: true,
                tint: v.PrimaryColor,
                transformMatrix: view
            );
        }
    }

    private static void DrawCrimsonBoltImpact(SpriteBatch sb, in RevenantTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.38f);
        float ease = 1f - MathF.Pow(1f - p, 2.4f);
        Vector2 center = v.WorldPos - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;

        if (v.Empowered)
        {
            DrawDimensionalTear(
                worldCenter: v.WorldPos,
                rotation: v.Angle + MathHelper.PiOver2,
                lengthPx: MathHelper.Lerp(82f, 195f, ease),
                widthPx: 38f * fade,
                openProgress: fade,
                seed: v.Seed,
                abyssColor: v.DarkColor,
                nebulaColor: v.PrimaryColor,
                rimColor: v.CoreColor,
                intensity: 1.35f * fade,
                transformMatrix: view
            );
        }

        float rad = MathHelper.Lerp(14f, v.MaxRadius, ease);
        sb.Draw(ring, center, null, Surface(v.DarkColor, 0.75f * fade), v.Angle, ring.Size() * 0.5f, (rad * 2.08f) / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, center, null, Emission(v.PrimaryColor, 0.88f * fade), v.Angle, ring.Size() * 0.5f, (rad * 2f) / ring.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: center,
            forwardRotation: v.Angle + MathHelper.PiOver4,
            progress: p,
            maxLengthPx: v.Empowered ? 235f : 128f,
            maxThicknessPx: v.Empowered ? 18f : 11f,
            darkColor: v.DarkColor,
            glowColor: v.PrimaryColor,
            coreColor: v.CoreColor,
            opacity: fade,
            crossRatio: 0.82f
        );

        if (v.Empowered && p < 0.74f)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = v.Angle + i * (MathHelper.TwoPi / 5f) + Hash01(v.Seed + i * 7.1f) * 0.45f;
                Vector2 end = center + a.ToRotationVector2() * (rad * 1.32f);
                DrawBlackLightningArc(sb, center, end, 4, 16f, 3.2f, v.PrimaryColor, v.Seed + i * 29.3f, withFork: true, opacity: fade);
            }
        }
    }

    private static void DrawCrimsonKillExplosion(SpriteBatch sb, in RevenantTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.25f);
        float ease = 1f - MathF.Pow(1f - p, 2.5f);
        Vector2 center = v.WorldPos - Main.screenPosition;

        BurningShockwaveProfile wave = CrimsonRevenantKillWave with
        {
            MaxRadiusPx = v.MaxRadius,
            Seed = v.Seed
        };
        DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.20f, transformMatrix: view);

        DrawDimensionalTear(
            worldCenter: v.WorldPos,
            rotation: MathHelper.PiOver4 + p * 0.4f,
            lengthPx: MathHelper.Lerp(140f, v.MaxRadius * 1.25f, ease),
            widthPx: 68f * fade,
            openProgress: fade,
            seed: v.Seed,
            abyssColor: v.DarkColor,
            nebulaColor: v.PrimaryColor,
            rimColor: v.CoreColor,
            intensity: 1.55f * fade,
            transformMatrix: view
        );

        DrawSapphireRays(
            sb, center,
            diameterPx: v.MaxRadius * 2.05f * (0.45f + 0.55f * ease),
            rotation: p * 1.4f + v.Seed,
            outerColor: v.DarkColor,
            innerColor: v.PrimaryColor,
            coreColor: v.CoreColor,
            intensity: 1.45f * fade,
            rayDensity: 1.75f,
            coreRadius: 0.14f,
            transformMatrix: view
        );

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;

        sb.Draw(bloom, center, null, Surface(v.DarkColor, 0.88f * fade),
            0f, bloom.Size() * 0.5f, (v.MaxRadius * 1.15f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, center, null, Emission(v.PrimaryColor, 0.60f * fade),
            0f, bloom.Size() * 0.5f, (v.MaxRadius * 1.30f * (0.35f + 0.65f * ease)) / bloom.Width, SpriteEffects.None, 0f);

        float exactDiam = (v.MaxRadius * 2f / 0.84f) * ease;
        sb.Draw(ring, center, null, Surface(v.DarkColor, 0.82f * fade), 0f, ring.Size() * 0.5f, (exactDiam * 1.04f) / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, center, null, Emission(v.PrimaryColor, 0.94f * fade), 0f, ring.Size() * 0.5f, exactDiam / ring.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: center,
            forwardRotation: p * 0.25f,
            progress: p,
            maxLengthPx: v.MaxRadius * 1.65f,
            maxThicknessPx: 30f,
            darkColor: v.DarkColor,
            glowColor: v.PrimaryColor,
            coreColor: v.CoreColor,
            opacity: fade,
            crossRatio: 0.92f
        );

        if (p < 0.78f)
        {
            float boltAlpha = MathF.Pow(1f - p / 0.78f, 1.15f);
            float stepSeed = v.Seed + (v.Age / 3) * 19.3f;
            const int arcCount = 10;
            for (int i = 0; i < arcCount; i++)
            {
                float a = (MathHelper.TwoPi * i / arcCount) + (Hash01(stepSeed + i * 5.7f) - 0.5f) * 0.35f;
                float reach = v.MaxRadius * MathHelper.Lerp(0.48f, 1.04f, ease);
                DrawBlackLightningArc(
                    sb,
                    center + a.ToRotationVector2() * 18f,
                    center + a.ToRotationVector2() * reach,
                    segments: 6,
                    jagAmplitude: 26f,
                    thickness: 4.5f,
                    edgeColor: i % 3 == 0 ? v.CoreColor : v.PrimaryColor,
                    seed: stepSeed + i * 41.1f,
                    withFork: true,
                    opacity: boltAlpha
                );
            }
        }
    }

    public static void DrawRevenantMarkOverNpc(
        SpriteBatch sb,
        NPC npc,
        int stacks,
        int requiredStacks,
        float popFlash)
    {
        if (Main.dedServ || stacks <= 0)
            return;

        bool primed = stacks >= requiredStacks;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 anchor = new Vector2(npc.Center.X, npc.Top.Y - 26f) - Main.screenPosition;

        Color dark = new(10, 1, 6);
        Color crimson = new(238, 22, 52);
        Color gold = new(255, 194, 78);
        Color core = new(255, 240, 224);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float pop = 1f + popFlash * 0.35f;

        if (!primed)
        {
            sb.Draw(bloom, anchor, null, Emission(crimson, 0.32f), 0f, bloom.Size() * 0.5f, (30f * pop) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, anchor, null, Surface(dark, 0.90f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(22f * pop / diamond.Width, 12f * pop / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, anchor, null, Emission(crimson, 0.92f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(18f * pop / diamond.Width, 8f * pop / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, anchor, null, Emission(core, 0.85f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(11f * pop / diamond.Width, 3f * pop / diamond.Height), SpriteEffects.None, 0f);
            return;
        }

        float pulse = 0.92f + 0.12f * MathF.Sin(time * 12f);
        float size = 34f * pop * pulse;

        sb.Draw(bloom, anchor, null, Surface(dark, 0.78f), 0f, bloom.Size() * 0.5f, (size * 1.9f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, anchor, null, Emission(crimson, 0.52f), 0f, bloom.Size() * 0.5f, (size * 1.65f) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(ring, anchor, null, Surface(dark, 0.85f), time * 2.4f, ring.Size() * 0.5f, (size * 1.32f) / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, anchor, null, Emission(crimson, 0.88f), time * 2.4f, ring.Size() * 0.5f, (size * 1.24f) / ring.Width, SpriteEffects.None, 0f);

        sb.Draw(diamond, anchor, null, Surface(dark, 0.96f), 0f, diamond.Size() * 0.5f, new Vector2((size * 1.25f) / diamond.Width, (size * 0.64f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, anchor, null, Emission(crimson, 0.95f), 0f, diamond.Size() * 0.5f, new Vector2((size * 1.08f) / diamond.Width, (size * 0.50f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, anchor, null, Emission(gold, 0.95f), 0f, diamond.Size() * 0.5f, new Vector2((size * 0.74f) / diamond.Width, (size * 0.34f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, anchor, null, Surface(dark, 0.98f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((size * 0.42f) / diamond.Width, (size * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, anchor, null, Emission(gold, 0.80f), 0f, star.Size() * 0.5f, new Vector2((size * 1.55f) / star.Width, 3.6f / star.Height), SpriteEffects.None, 0f);
    }
}

public sealed class CrimsonRevenantVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawRevenantEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawRevenantEffectsAfterProjectiles;
        EffectDrawing.ClearCrimsonRevenantVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearCrimsonRevenantVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateCrimsonRevenantVfx();

    private static void DrawRevenantEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (Main.dedServ)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        EffectDrawing.DrawAllCrimsonRevenantVfx(sb);
        sb.End();
    }
}
