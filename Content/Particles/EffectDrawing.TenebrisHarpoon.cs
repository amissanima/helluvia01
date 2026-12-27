#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle TenebrisVoidWispParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(3, 5, 14),
        MainColor = new Color(18, 44, 118),
        CoreColor = new Color(128, 224, 255),
        AlignToVelocity = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle TenebrisDarkNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(3, 6, 16),
        MainColor = new Color(26, 62, 148),
        CoreColor = new Color(175, 236, 255),
        Lifetime = 18,
        Drag = 0.91f,
        StretchBySpeed = 5.4f
    };

    private static readonly MinaBossPalette TenebrisMinaDashPalette = new(
        ObsidianVoid: new Color(4, 8, 22),
        DeepViolet: new Color(14, 34, 96),
        ArcaneViolet: new Color(38, 128, 245),
        AmuletRuby: new Color(64, 178, 255),
        AmuletGold: new Color(168, 232, 255),
        EyeAmber: new Color(214, 244, 255),
        HotCore: new Color(248, 253, 255)
    );

    private static readonly BurningShockwaveProfile TenebrisHarpoonHitWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(235, 248, 255),
        MidColor = new Color(42, 138, 255),
        TrailColor = new Color(6, 12, 34),
        StartRadiusPx = 18f,
        MaxRadiusPx = 285f,
        EdgeThicknessPx = 22f,
        TrailLengthPx = 128f,
        EdgeJaggednessPx = 24f,
        NoiseFrequency = 9.6f,
        TrailTurbulence = 0.84f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.50f
    };

    private struct TenebrisTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = MinaDashBouquet, 2 = HarpoonImpactBurst, 3 = PortalClose, 4 = LockedTelegraph
        public Vector2 WorldPos;
        public float Angle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct ActiveTenebrisPortalFrame
    {
        public Vector2 WorldPos;
        public float Angle;
        public float Open01;
        public int HoldTicks;
        public float Seed;
        public bool IsWarmingUp;
        public ulong LastFrame;
    }

    private const int MaxTenebrisVfx = 48;
    private static readonly TenebrisTransientVfx[] _tenebrisVfxPool = new TenebrisTransientVfx[MaxTenebrisVfx];
    private static int _tenebrisVfxCursor;
    private static ActiveTenebrisPortalFrame _activePortal;

    public static void SubmitActiveTenebrisPortal(Vector2 worldPos, float aimAngle, float open01, int holdTicks, float seed, bool isWarmingUp = false)
    {
        if (Main.dedServ)
            return;

        _activePortal = new ActiveTenebrisPortalFrame
        {
            WorldPos = worldPos,
            Angle = aimAngle,
            Open01 = open01,
            HoldTicks = holdTicks,
            Seed = seed,
            IsWarmingUp = isWarmingUp,
            LastFrame = Main.GameUpdateCount
        };
    }

    public static void SpawnTenebrisPortalClose(Vector2 worldPos, float aimAngle, float seed)
    {
        if (Main.dedServ)
            return;

        _activePortal.LastFrame = 0;
        _tenebrisVfxPool[_tenebrisVfxCursor] = new TenebrisTransientVfx
        {
            Active = true,
            Kind = 3,
            WorldPos = worldPos,
            Angle = aimAngle,
            Age = 0,
            MaxAge = 18,
            Seed = seed
        };
        _tenebrisVfxCursor = (_tenebrisVfxCursor + 1) % MaxTenebrisVfx;
    }

    public static void SpawnTenebrisLockedTelegraph(Vector2 anchorWorldPos, float aimAngle, int durationTicks)
    {
        if (Main.dedServ)
            return;

        _tenebrisVfxPool[_tenebrisVfxCursor] = new TenebrisTransientVfx
        {
            Active = true,
            Kind = 4,
            WorldPos = anchorWorldPos,
            Angle = aimAngle,
            Age = 0,
            MaxAge = Math.Max(4, durationTicks),
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _tenebrisVfxCursor = (_tenebrisVfxCursor + 1) % MaxTenebrisVfx;
    }

    public static void SpawnTenebrisMinaDashBouquet(Vector2 launchWorldOrigin, float dashAngle)
    {
        if (Main.dedServ)
            return;

        _tenebrisVfxPool[_tenebrisVfxCursor] = new TenebrisTransientVfx
        {
            Active = true,
            Kind = 1,
            WorldPos = launchWorldOrigin,
            Angle = dashAngle,
            Age = 0,
            MaxAge = 28,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _tenebrisVfxCursor = (_tenebrisVfxCursor + 1) % MaxTenebrisVfx;
    }

    public static void SpawnTenebrisHarpoonImpact(Vector2 hitWorldPos, float harpoonAngle)
    {
        if (Main.dedServ)
            return;

        _tenebrisVfxPool[_tenebrisVfxCursor] = new TenebrisTransientVfx
        {
            Active = true,
            Kind = 2,
            WorldPos = hitWorldPos,
            Angle = harpoonAngle,
            Age = 0,
            MaxAge = 24,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _tenebrisVfxCursor = (_tenebrisVfxCursor + 1) % MaxTenebrisVfx;
    }

    internal static void ClearTenebrisVfx() { Array.Clear(_tenebrisVfxPool, 0, _tenebrisVfxPool.Length); _activePortal = default; }

    internal static void UpdateTenebrisVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxTenebrisVfx; i++)
        {
            if (!_tenebrisVfxPool[i].Active)
                continue;
            _tenebrisVfxPool[i].Age++;
            if (_tenebrisVfxPool[i].Age >= _tenebrisVfxPool[i].MaxAge)
                _tenebrisVfxPool[i].Active = false;
        }
    }

    internal static void DrawAllTenebrisVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < MaxTenebrisVfx; i++)
        {
            ref readonly TenebrisTransientVfx v = ref _tenebrisVfxPool[i];
            if (!v.Active)
                continue;

            float p = Math.Clamp(v.Age / (float)v.MaxAge, 0f, 1f);
            if (v.Kind == 1)
            {
                // Полный фирменный букет рывка MinaBoss: DrawMinaDashLaunchPortal + DrawMinaDashHitRays!
                DrawMinaDashLaunchPortal(
                    sb: sb,
                    worldOrigin: v.WorldPos,
                    dashAngle: v.Angle,
                    progress: p,
                    seed: v.Seed,
                    isSuddenStrike: true,
                    transformMatrix: view,
                    palette: TenebrisMinaDashPalette
                );

                if (v.Age < MinaDashHitRayTicks)
                    DrawMinaDashHitRays(sb, v.WorldPos, v.Angle, v.Age);
            }
            else if (v.Kind == 2)
            {
                float fade = MathF.Pow(1f - p, 1.25f);
                float ease = 1f - MathF.Pow(1f - p, 2.4f);
                Vector2 center = v.WorldPos - Main.screenPosition;

                BurningShockwaveProfile wave = TenebrisHarpoonHitWave with { Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.18f, transformMatrix: view);

                DrawDimensionalTear(
                    worldCenter: v.WorldPos,
                    rotation: v.Angle + MathHelper.PiOver2,
                    lengthPx: MathHelper.Lerp(110f, 290f, ease),
                    widthPx: 52f * fade,
                    openProgress: fade,
                    seed: v.Seed,
                    abyssColor: new Color(4, 8, 22),
                    nebulaColor: new Color(34, 118, 240),
                    rimColor: new Color(210, 242, 255),
                    intensity: 1.48f * fade,
                    transformMatrix: view
                );

                if (v.Age < MinaDashHitRayTicks)
                    DrawMinaDashHitRays(sb, v.WorldPos, v.Angle, v.Age);

                DrawSharpCrossFlare(
                    screenPos: center,
                    forwardRotation: v.Angle,
                    progress: p,
                    maxLengthPx: 380f,
                    maxThicknessPx: 24f,
                    darkColor: new Color(4, 8, 22),
                    glowColor: new Color(56, 168, 255),
                    coreColor: Color.White,
                    opacity: fade,
                    crossRatio: 0.78f
                );
            }
            else if (v.Kind == 3)
            {
                float closeFade = MathF.Pow(1f - p, 1.35f);
                DrawTenebrisParallaxPortal(sb, v.WorldPos, v.Angle, closeFade, v.Age, v.Seed, isClosing: true, transformMatrix: view);
            }
            else if (v.Kind == 4)
            {
                // Зафиксированный раскалённый телеграф-лазер на время молниеносного рывка игрока в точку ПКМ!
                float lockFade = 1f - MathF.Pow(p, 2.2f);
                Vector2 anchorScreen = v.WorldPos - Main.screenPosition;
                Texture2D ribbon = SoftBeamRibbon;
                Texture2D bloom = SoftBloomCircle;
                Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
                sb.Draw(ribbon, anchorScreen, null, Emission(new Color(64, 178, 255), 0.92f * lockFade),
                    v.Angle, ribOrig, new Vector2(1180f / ribbon.Width, 24f / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, anchorScreen, null, Emission(Color.White, 0.98f * lockFade),
                    v.Angle, ribOrig, new Vector2(1180f / ribbon.Width, 6.5f / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(bloom, anchorScreen, null, Emission(new Color(148, 232, 255), 0.72f * lockFade),
                    0f, bloom.Size() * 0.5f, 110f / bloom.Width, SpriteEffects.None, 0f);
            }
        }

        // Отрисовка активного 2.5D параллакс-портала ЛКМ (работает даже когда игрок улетел далеко от портала!)
        if (_activePortal.LastFrame != 0 && Main.GameUpdateCount - _activePortal.LastFrame <= 2)
        {
            DrawTenebrisParallaxPortal(
                sb,
                _activePortal.WorldPos,
                _activePortal.Angle,
                _activePortal.Open01,
                _activePortal.HoldTicks,
                _activePortal.Seed,
                isClosing: _activePortal.IsWarmingUp,
                transformMatrix: view
            );
        }
    }

    // =========================================================================
    // 0. КРАСИВЫЙ 2.5D ПАРАЛЛАКС-ПОРТАЛ (РЕВОРК ЛКМ TENEBRIS HARPOON)
    //    - Реальная 2.5D глубина с многослойным параллаксом камеры;
    //    - Плавно поворачивается в 3D за курсором игрока (даже из-за экрана);
    //    - Разлом бездны + аккреционный вихрь + 3D руническое кольцо + молнии и волны отдачи!
    // =========================================================================

    public static void DrawTenebrisParallaxPortal(
        SpriteBatch sb,
        Vector2 portalWorld,
        float aimAngle,
        float open01,
        int ageTicks,
        float seed,
        bool isClosing = false,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || open01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 centerScreen = portalWorld - Main.screenPosition;
        Vector2 screenMid = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        // Настоящий 2.5D параллакс-сдвиг внутренних колец портала относительно положения камеры!
        Vector2 camParallax = Vector2.Clamp((centerScreen - screenMid) * 0.048f, new Vector2(-28f), new Vector2(28f));

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 back = -fwd;
        Vector2 perp = new(-fwd.Y, fwd.X);

        float op = Math.Clamp(open01, 0f, 1f);
        float breath = 0.94f + 0.06f * MathF.Sin(time * 9.5f + seed);
        float baseH = MathHelper.Lerp(24f, 134f, op) * breath;
        float foreshorten = 0.36f; // Эллипс 2.5D, строго ориентированный на курсор!

        Color pitchBlack = new(3, 5, 14);
        Color deepNavy = new(14, 38, 108);
        Color abyssBlue = new(44, 142, 255);
        Color electricCyan = new(138, 228, 255);
        Color pureWhite = Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D tapered = TaperedRay;
        Texture2D star = PointedStarRay;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        // 1. Глубокая 2.5D параллакс-воронка (3 уходящих вглубь слоя позади портала!)
        for (int depth = 3; depth >= 1; depth--)
        {
            float dFrac = depth / 3f;
            Vector2 layerPos = centerScreen + back * (depth * 13.5f * op) - camParallax * (depth * 0.52f);
            float dH = baseH * MathHelper.Lerp(0.92f, 0.44f, dFrac);
            Vector2 dScale = new((dH * foreshorten) / shock.Width, dH / shock.Height);
            float dAlpha = op * MathHelper.Lerp(0.84f, 0.36f, dFrac);

            sb.Draw(bloom, layerPos, null, Surface(pitchBlack, 0.90f * dAlpha),
                aimAngle, bloom.Size() * 0.5f, new Vector2((dH * foreshorten * 1.25f) / bloom.Width, (dH * 1.12f) / bloom.Height), SpriteEffects.None, 0f);
            sb.Draw(shock, layerPos, null, Emission(depth == 1 ? electricCyan : abyssBlue, 0.88f * dAlpha),
                aimAngle, shockOrig, dScale, SpriteEffects.None, 0f);
            sb.Draw(shock, layerPos, null, Emission(pureWhite, 0.48f * dAlpha),
                aimAngle, shockOrig, dScale * 0.94f, SpriteEffects.None, 0f);
        }

        // 2. Главный пространственный разлом (AbyssWindow.fx) + аккреционный вихрь (AccretionVortex.fx)
        sb.Draw(bloom, centerScreen, null, Surface(pitchBlack, 0.86f * op),
            0f, bloom.Size() * 0.5f, (baseH * 1.65f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, centerScreen, null, Emission(abyssBlue, 0.52f * op),
            0f, bloom.Size() * 0.5f, (baseH * 1.55f) / bloom.Width, SpriteEffects.None, 0f);

        DrawDimensionalTear(
            worldCenter: portalWorld,
            rotation: aimAngle + MathHelper.PiOver2,
            lengthPx: baseH * 1.38f,
            widthPx: baseH * 0.46f,
            openProgress: op,
            seed: seed,
            abyssColor: pitchBlack,
            nebulaColor: abyssBlue,
            rimColor: electricCyan,
            intensity: 1.42f * op,
            transformMatrix: view
        );

        DrawAccretionVortex(
            worldCenter: portalWorld,
            diameterPx: baseH * 0.96f,
            intensity: 1.05f * op,
            suctionSpeed: 2.6f,
            darkColor: pitchBlack,
            primaryColor: abyssBlue,
            coreColor: pureWhite,
            transformMatrix: view
        );

        // 3. Вращающееся 3D руническое кольцо, физически повёрнутое вслед за курсором!
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, portalWorld,
            radiusPx: baseH * 0.62f,
            spinZ: time * 3.4f + seed,
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: aimAngle,
            tint: electricCyan * (0.90f * op),
            additive: true,
            transformMatrix: view,
            passes: 2
        );
        Draw3DGyroscopeQuad(
            sb, DemonicRuneRing, portalWorld - fwd * 8f,
            radiusPx: baseH * 0.52f,
            spinZ: -time * 4.2f - seed,
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: aimAngle,
            tint: abyssBlue * (0.76f * op),
            additive: true,
            transformMatrix: view,
            passes: 1
        );

        // 4. Яркий передний контур апертуры + вылетающие вперёд 2.5D импульсы выстрела стрел!
        Vector2 frontScale = new((baseH * foreshorten) / shock.Width, baseH / shock.Height);
        sb.Draw(shock, centerScreen, null, Surface(pitchBlack, 0.85f * op), aimAngle, shockOrig, frontScale * 1.12f, SpriteEffects.None, 0f);
        sb.Draw(shock, centerScreen, null, Emission(abyssBlue, 0.95f * op), aimAngle, shockOrig, frontScale * 1.03f, SpriteEffects.None, 0f);
        sb.Draw(shock, centerScreen, null, Emission(pureWhite, 0.92f * op), aimAngle, shockOrig, frontScale * 0.94f, SpriteEffects.None, 0f);

        if (!isClosing)
        {
            for (int w = 0; w < 2; w++)
            {
                float wp = (time * 3.2f + w * 0.5f) % 1f;
                float wFade = MathF.Sin(wp * MathHelper.Pi) * 0.82f * op;
                Vector2 wPos = centerScreen + fwd * MathHelper.Lerp(4f, 62f, wp);
                float wH = baseH * MathHelper.Lerp(0.86f, 0.34f, wp);
                Vector2 wScale = new((wH * foreshorten) / shock.Width, wH / shock.Height);
                sb.Draw(shock, wPos, null, Emission(electricCyan, wFade), aimAngle, shockOrig, wScale, SpriteEffects.None, 0f);
            }

            // Конус-вспышка выхода струи стрел спереди портала
            float jetPulse = 0.78f + 0.22f * MathF.Sin(time * 28f);
            sb.Draw(tapered, centerScreen + fwd * 4f, null, Emission(abyssBlue, 0.42f * op * jetPulse),
                aimAngle, tapOrig, new Vector2(112f / tapered.Width, (baseH * 0.52f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(star, centerScreen + fwd * 12f, null, Emission(pureWhite, 0.85f * op * jetPulse),
                aimAngle, star.Size() * 0.5f, new Vector2(68f / star.Width, 6.5f / star.Height), SpriteEffects.None, 0f);
        }

        // 5. Трещащие чёрно-голубые разряды по краям портала
        float snap = MathF.Floor(time * 24f) + ageTicks / 2;
        for (int b = 0; b < 3; b++)
        {
            float bSeed = snap * 8.1f + seed + b * 23.7f;
            float a0 = Hash01(bSeed + 1.1f) * MathHelper.TwoPi;
            float a1 = a0 + MathHelper.Lerp(0.7f, 1.8f, Hash01(bSeed + 4.3f));
            Vector2 p0 = centerScreen + fwd * (MathF.Cos(a0) * baseH * foreshorten * 0.48f) + perp * (MathF.Sin(a0) * baseH * 0.48f);
            Vector2 p1 = centerScreen + fwd * (MathF.Cos(a1) * baseH * foreshorten * 0.48f) + perp * (MathF.Sin(a1) * baseH * 0.48f);
            DrawBlackLightningArc(sb, p0, p1, 4, 10f, 2.6f, b % 2 == 0 ? electricCyan : abyssBlue, bSeed, false, 0.92f * op);
        }
    }


    // =========================================================================
    // 0b. КРАСИВЫЙ КАНАЛ-СИГИЛ ПЕРЕД ПЕРСОНАЖЕМ НА ЛУКЕ ВО ВРЕМЯ УДЕРЖАНИЯ (ЛКМ / ПКМ)
    // =========================================================================

    public static void DrawTenebrisBowChannelSigil(
        SpriteBatch sb,
        Vector2 bowCenterWorld,
        float aimAngle,
        float charge01,
        bool isActiveStream,
        bool isRmbMode,
        int holdTicks,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        Vector2 sigilWorld = bowCenterWorld + fwd * 26f;
        Vector2 sigilScreen = sigilWorld - Main.screenPosition;

        float intro = MathHelper.SmoothStep(0f, 1f, Math.Clamp(holdTicks / 10f, 0f, 1f));
        float pulse = 0.88f + 0.12f * MathF.Sin(time * (isActiveStream ? 18f : 11f) + seed);
        float radius = MathHelper.Lerp(20f, isActiveStream ? 52f : 44f, MathF.Pow(charge01, 0.75f)) * pulse;

        Color pitchBlack = new(3, 5, 14);
        Color abyssBlue = new(44, 142, 255);
        Color electricCyan = new(148, 232, 255);
        Color pureWhite = Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        // 1. Тёмная бездна + лазурное свечение фокуса прямо перед луком
        sb.Draw(bloom, sigilScreen, null, Surface(pitchBlack, 0.72f * intro),
            0f, bloom.Size() * 0.5f, (radius * 1.9f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sigilScreen, null, Emission(abyssBlue, (isActiveStream ? 0.65f : 0.48f) * intro),
            0f, bloom.Size() * 0.5f, (radius * 2.2f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Компактный аккреционный вихрь перед дулом лука
        DrawAccretionVortex(
            worldCenter: sigilWorld,
            diameterPx: radius * 1.45f,
            intensity: (isActiveStream ? 1.15f : 0.85f) * intro,
            suctionSpeed: isActiveStream ? 3.4f : 2.2f,
            darkColor: pitchBlack,
            primaryColor: abyssBlue,
            coreColor: pureWhite,
            transformMatrix: view
        );

        // 3. 2.5D вращающийся рунический диск перед персонажем, наклонённый по линии выстрела!
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, sigilWorld,
            radiusPx: radius * 0.96f,
            spinZ: time * (isActiveStream ? 5.6f : 3.2f) + seed,
            pitchX: 0f,
            yawY: 1.16f,
            rollAfterZ: aimAngle,
            tint: electricCyan * (0.92f * intro),
            additive: true,
            transformMatrix: view,
            passes: 2
        );

        // 4. Второе тонкое 2.5D кольцо сжатия + бегущий фокусный ромб
        Vector2 s25 = new((radius * 2f * 0.34f) / shock.Width, (radius * 2f) / shock.Height);
        sb.Draw(shock, sigilScreen, null, Emission(abyssBlue, 0.88f * intro), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        sb.Draw(shock, sigilScreen, null, Emission(pureWhite, 0.72f * intro), aimAngle, shock.Size() * 0.5f, s25 * (0.72f + 0.18f * charge01), SpriteEffects.None, 0f);

        // 5. Тонкие энергетические лучи от плеч лука к фокусному кристаллу перед персонажем
        Vector2 topLimb = bowCenterWorld - Main.screenPosition - fwd * 4f + perp * 28f;
        Vector2 botLimb = bowCenterWorld - Main.screenPosition - fwd * 4f - perp * 28f;
        DrawBeamSegment(sb, topLimb, sigilScreen, 3.0f, Emission(abyssBlue, 0.65f * intro));
        DrawBeamSegment(sb, topLimb, sigilScreen, 1.2f, Emission(pureWhite, 0.90f * intro));
        DrawBeamSegment(sb, botLimb, sigilScreen, 3.0f, Emission(abyssBlue, 0.65f * intro));
        DrawBeamSegment(sb, botLimb, sigilScreen, 1.2f, Emission(pureWhite, 0.90f * intro));

        // 6. Центральный фокусный блик-звезда (усиливается на ПКМ или когда ЛКМ-портал открылся!)
        float starLen = (isRmbMode || isActiveStream ? 56f : 36f) * pulse * intro;
        sb.Draw(diamond, sigilScreen, null, Emission(electricCyan, 0.92f * intro),
            aimAngle, diamond.Size() * 0.5f, new Vector2((26f * pulse) / diamond.Width, (11f * pulse) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sigilScreen, null, Emission(pureWhite, 0.96f * intro),
            aimAngle, star.Size() * 0.5f, new Vector2(starLen / star.Width, 4.2f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sigilScreen, null, Emission(electricCyan, 0.86f * intro),
            aimAngle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((starLen * 0.78f) / star.Width, 3.6f / star.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 1. ПКМ ТЕЛЕГРАФ ЛАЗЕРА ОТ ТОЧКИ НАЖАТИЯ ПКМ В СТОРОНУ КУРСОРА
    // =========================================================================

    public static void DrawTenebrisLaserTelegraph(
        SpriteBatch sb,
        Vector2 playerWorld,
        Vector2 pressAnchorWorld,
        float aimAngle,
        int holdTicks,
        float seed)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 playerScreen = playerWorld - Main.screenPosition;
        Vector2 anchorScreen = pressAnchorWorld - Main.screenPosition;
        Vector2 aimDir = aimAngle.ToRotationVector2();
        Vector2 perp = new(-aimDir.Y, aimDir.X);

        float intro = MathHelper.SmoothStep(0f, 1f, Math.Clamp(holdTicks / 10f, 0f, 1f));
        float pulse = 0.85f + 0.15f * MathF.Sin(time * 18f);

        Color obsidian = new(4, 8, 22);
        Color abyssBlue = new(36, 128, 255);
        Color iceCyan = new(148, 232, 255);
        Color pureWhite = Color.White;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        // 1. Лёгкая нить-связь от игрока к точке нажатия ПКМ (чтобы ощущался вектор рывка)
        Vector2 toAnchor = anchorScreen - playerScreen;
        float distToAnchor = toAnchor.Length();
        if (distToAnchor > 12f)
        {
            float linkAng = toAnchor.ToRotation();
            sb.Draw(ribbon, playerScreen, null, Emission(abyssBlue, 0.24f * intro),
                linkAng, ribOrig, new Vector2(distToAnchor / ribbon.Width, 5.5f / ribbon.Height), SpriteEffects.None, 0f);
        }

        // 2. Главный телеграф-лазер: стартует от точки нажатия ПКМ и бьёт лучом в сторону текущего курсора!
        float telegraphLen = 1120f * intro;
        float mainW = MathHelper.Lerp(18f, 12f, MathF.Sin(time * 12f) * 0.5f + 0.5f);

        // Тёмный контрастный коридор + голубой лазер + бритвенная белая ось прицеливания
        sb.Draw(ribbon, anchorScreen, null, Surface(obsidian, 0.72f * intro),
            aimAngle, ribOrig, new Vector2(telegraphLen / ribbon.Width, (mainW * 2.2f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, anchorScreen, null, Emission(abyssBlue, 0.78f * intro * pulse),
            aimAngle, ribOrig, new Vector2(telegraphLen / ribbon.Width, (mainW * 1.15f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, anchorScreen, null, Emission(pureWhite, 0.94f * intro),
            aimAngle, ribOrig, new Vector2(telegraphLen / ribbon.Width, 2.6f / ribbon.Height), SpriteEffects.None, 0f);

        // Сужающиеся боковые направляющие-рельсы (визуальный «коридор» гарпуна!)
        float railGap = MathHelper.Lerp(38f, 16f, intro);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 railStart = anchorScreen + perp * (side * railGap);
            sb.Draw(tapered, railStart, null, Emission(iceCyan, 0.58f * intro),
                aimAngle, tapOrig, new Vector2((telegraphLen * 0.85f) / tapered.Width, 3.0f / tapered.Height), SpriteEffects.None, 0f);
        }

        // Бегущие вперёд шевроны-вспышки вдоль телеграфа
        for (int k = 0; k < 4; k++)
        {
            float frac = (time * 1.85f + k * 0.25f) % 1f;
            Vector2 chevronPos = anchorScreen + aimDir * (telegraphLen * frac);
            float cFade = MathF.Sin(frac * MathHelper.Pi) * intro;
            Vector2 s25 = new((34f * 0.32f) / shock.Width, 34f / shock.Height);
            sb.Draw(shock, chevronPos, null, Emission(iceCyan, 0.72f * cFade), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }

        // 3. Якорь-прицел в месте нажатия ПКМ (в стиле креста Мины DrawMinaPalmWarning!)
        float warnProgress = Math.Clamp(holdTicks / 28f, 0f, 1f);
        DrawMinaPalmWarning(sb, anchorScreen, warnProgress, scale: 0.56f);

        sb.Draw(bloom, anchorScreen, null, Emission(abyssBlue, 0.52f * intro),
            0f, bloom.Size() * 0.5f, 84f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, anchorScreen, null, Emission(iceCyan, 0.85f * intro),
            time * 3.8f + seed, shock.Size() * 0.5f, (52f * pulse) / shock.Width, SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 2. СВЕРХМОЩНЫЙ СГУСТОК ТЁМНОЙ ЭНЕРГИИ В ФОРМЕ ГАРПУНА
    //    С АБСУРДНО ДЛИННЫМИ ШИПАМИ СНИЗУ ГОЛОВКИ ГАРПУНА!
    // =========================================================================

    public static void DrawTenebrisDarkHarpoon(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float barbLengthPx,
        float seed,
        int ageTicks,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Vector2 back = -fwd;
        Vector2 perp = new(-fwd.Y, fwd.X);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color pitchBlack = new(2, 3, 10);
        Color darkNavy = new(14, 34, 86);
        Color steelBlue = new(48, 128, 240);
        Color razorSilver = new(206, 232, 255);
        Color pureWhite = Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D tapered = TaperedRay;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D shock = SoftShockwaveRing;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);

        // 1. Плотный кильватерный шлейф тёмной энергии за гарпуном
        if (trailWorld.Length >= 2)
        {
            int count = trailWorld.Length;
            float maxIdx = Math.Max(1f, count - 1);
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
            for (int i = count - 1; i >= 1; i--)
            {
                Vector2 a = trailWorld[i] - Main.screenPosition;
                Vector2 b = trailWorld[i - 1] - Main.screenPosition;
                Vector2 d = b - a;
                float len = d.Length();
                if (len < 0.3f) continue;

                float u = i / maxIdx;
                float taper = MathF.Pow(1f - u, 1.25f);
                float alpha = MathF.Pow(1f - u, 0.78f);
                float segAng = d.ToRotation();
                sb.Draw(ribbon, a, null, Emission(steelBlue, 0.58f * alpha), segAng, ribOrig, new Vector2((len + 3f) / ribbon.Width, (42f * taper) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, a, null, Surface(pitchBlack, 0.96f * alpha), segAng, ribOrig, new Vector2((len + 3f) / ribbon.Width, (24f * taper) / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Древко гарпуна (массивный обсидианово-стальной стержень назад от головки)
        float shaftLen = barbLengthPx * 1.15f;
        Vector2 collarPos = headScreen + back * 36f;

        sb.Draw(tapered, collarPos, null, Emission(steelBlue, 0.78f),
            angle + MathHelper.Pi, tapOrig, new Vector2((shaftLen * 1.04f) / tapered.Width, 24f / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, collarPos, null, Surface(pitchBlack, 0.99f),
            angle + MathHelper.Pi, tapOrig, new Vector2(shaftLen / tapered.Width, 14f / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, collarPos, null, Emission(razorSilver, 0.85f),
            angle + MathHelper.Pi, tapOrig, new Vector2((shaftLen * 0.92f) / tapered.Width, 3.2f / tapered.Height), SpriteEffects.None, 0f);

        // Утолщение-муфта на древке (как на референсе гарпуна!)
        Vector2 midCollar = headScreen + back * 124f;
        sb.Draw(diamond, midCollar, null, Emission(steelBlue, 0.88f), angle, diamond.Size() * 0.5f, new Vector2(56f / diamond.Width, 24f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, midCollar, null, Surface(pitchBlack, 0.99f), angle, diamond.Size() * 0.5f, new Vector2(44f / diamond.Width, 15f / diamond.Height), SpriteEffects.None, 0f);

        // 3. АБСУРДНО ДЛИННЫЕ ШИПЫ СНИЗУ ГОЛОВКИ ГАРПУНА (3 яруса чудовищно длинных зазубренных крыльев-шипов!)
        //    Тянутся назад от основания головки на ~335-380px (в 3.5 раза длиннее самой головки гарпуна!)
        float snap = MathF.Floor(time * 24f) + ageTicks / 2;
        for (int side = -1; side <= 1; side += 2)
        {
            // Ярус 1 (главные гигантские внешние шипы гарпуна — максимальная абсурдная длина!)
            Vector2 root1 = headScreen + back * 26f + perp * (side * 16f);
            float ang1 = angle + MathHelper.Pi + side * 0.24f;
            float len1 = barbLengthPx * 1.08f;
            float thick1 = 30f;

            sb.Draw(tapered, root1, null, Emission(steelBlue, 0.92f), ang1, tapOrig, new Vector2((len1 * 1.05f) / tapered.Width, (thick1 * 1.38f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, root1, null, Surface(darkNavy, 0.98f), ang1, tapOrig, new Vector2((len1 * 1.01f) / tapered.Width, (thick1 * 1.02f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, root1, null, Surface(pitchBlack, 0.99f), ang1, tapOrig, new Vector2((len1 * 0.96f) / tapered.Width, (thick1 * 0.68f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root1, null, Emission(razorSilver, 0.94f), ang1 - side * 0.014f, needleOrig, new Vector2((len1 * 0.98f) / needle.Width, 3.6f / needle.Height), SpriteEffects.None, 0f);

            // Ярус 2 (средние агрессивные шипы чуть глубже под головкой)
            Vector2 root2 = headScreen + back * 46f + perp * (side * 11f);
            float ang2 = angle + MathHelper.Pi + side * 0.42f;
            float len2 = barbLengthPx * 0.78f;
            float thick2 = 22f;

            sb.Draw(tapered, root2, null, Emission(steelBlue, 0.88f), ang2, tapOrig, new Vector2((len2 * 1.05f) / tapered.Width, (thick2 * 1.35f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, root2, null, Surface(pitchBlack, 0.99f), ang2, tapOrig, new Vector2((len2 * 0.96f) / tapered.Width, (thick2 * 0.78f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root2, null, Emission(razorSilver, 0.88f), ang2 - side * 0.012f, needleOrig, new Vector2((len2 * 0.95f) / needle.Width, 2.8f / needle.Height), SpriteEffects.None, 0f);

            // Ярус 3 (внутренние бритвенные шипы вдоль древка!)
            Vector2 root3 = headScreen + back * 62f + perp * (side * 7f);
            float ang3 = angle + MathHelper.Pi + side * 0.13f;
            float len3 = barbLengthPx * 0.92f;
            float thick3 = 16f;

            sb.Draw(tapered, root3, null, Emission(steelBlue, 0.85f), ang3, tapOrig, new Vector2((len3 * 1.04f) / tapered.Width, (thick3 * 1.35f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, root3, null, Surface(pitchBlack, 0.99f), ang3, tapOrig, new Vector2(len3 / tapered.Width, (thick3 * 0.75f) / tapered.Height), SpriteEffects.None, 0f);

            // Чёрно-голубые молнии, стекающие с кончиков абсурдно длинных шипов!
            Vector2 barbTip = root1 + ang1.ToRotationVector2() * (len1 * 0.88f);
            DrawBlackLightningArc(sb, root1, barbTip, 6, 16f, 3.0f, steelBlue, snap * 7.3f + seed + side * 19f, withFork: false, opacity: 0.90f);
        }

        // 4. МОЩНАЯ ЗАОСТРЁННАЯ ГОЛОВКА ГАРПУНА (сверхплотный тёмно-синий металл + обсидиановое ядро + стальная грань!)
        sb.Draw(bloom, headScreen, null, Surface(pitchBlack, 0.86f), 0f, bloom.Size() * 0.5f, 138f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(steelBlue, 0.65f), 0f, bloom.Size() * 0.5f, 118f / bloom.Width, SpriteEffects.None, 0f);

        Vector2 noseCenter = headScreen + fwd * 20f;
        sb.Draw(diamond, noseCenter, null, Emission(steelBlue, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(148f / diamond.Width, 56f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, noseCenter, null, Surface(darkNavy, 0.99f), angle, diamond.Size() * 0.5f, new Vector2(138f / diamond.Width, 44f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, noseCenter, null, Surface(pitchBlack, 0.99f), angle, diamond.Size() * 0.5f, new Vector2(124f / diamond.Width, 28f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, headScreen - fwd * 12f, null, Emission(pureWhite, 0.95f), angle, tapOrig, new Vector2(108f / tapered.Width, 5.2f / tapered.Height), SpriteEffects.None, 0f);

        // 5. Сверхзвуковое 2.5D-кольцо сжатия на острие гарпуна
        float ringD = 98f + 12f * MathF.Sin(time * 22f);
        Vector2 s25 = new((ringD * 0.30f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, headScreen - fwd * 6f, null, Surface(pitchBlack, 0.84f), angle, shock.Size() * 0.5f, s25 * 1.14f, SpriteEffects.None, 0f);
        sb.Draw(shock, headScreen - fwd * 6f, null, Emission(steelBlue, 0.94f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        sb.Draw(shock, headScreen - fwd * 6f, null, Emission(razorSilver, 0.80f), angle, shock.Size() * 0.5f, s25 * 0.88f, SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 3. ВИЗУАЛ СВЕРХБЫСТРОЙ СТРЕЛЫ ДОЖДЯ (ЛКМ TENEBRIS HARPOON)
    // =========================================================================

    public static void DrawTenebrisRainArrow(
        SpriteBatch sb,
        Vector2 headWorld,
        float angle,
        bool isSignalUpward,
        float seed)
    {
        if (Main.dedServ)
            return;

        Vector2 pos = headWorld - Main.screenPosition;
        Color pitchBlack = new(3, 5, 14);
        Color abyssBlue = new(44, 142, 255);
        Color iceWhite = new(215, 242, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        float len = isSignalUpward ? 88f : 118f;
        float thick = isSignalUpward ? 11f : 13.5f;

        sb.Draw(bloom, pos, null, Emission(abyssBlue, 0.45f), 0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);

        // Длинный острый хвост падающей стрелы назад
        sb.Draw(tapered, pos, null, Emission(abyssBlue, 0.92f), angle + MathHelper.Pi, tapOrig, new Vector2((len * 1.06f) / tapered.Width, (thick * 1.35f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, pos, null, Surface(pitchBlack, 0.98f), angle + MathHelper.Pi, tapOrig, new Vector2(len / tapered.Width, (thick * 0.72f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, pos, null, Emission(iceWhite, 0.95f), angle + MathHelper.Pi, tapOrig, new Vector2((len * 0.72f) / tapered.Width, 2.8f / tapered.Height), SpriteEffects.None, 0f);

        // Заострённый гарпунный наконечник вперёд
        sb.Draw(diamond, pos + angle.ToRotationVector2() * 6f, null, Emission(abyssBlue, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(36f / diamond.Width, 14f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos + angle.ToRotationVector2() * 6f, null, Surface(pitchBlack, 0.99f), angle, diamond.Size() * 0.5f, new Vector2(26f / diamond.Width, 8f / diamond.Height), SpriteEffects.None, 0f);
    }
}

public sealed class TenebrisHarpoonVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawTenebrisEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawTenebrisEffectsAfterProjectiles;
        EffectDrawing.ClearTenebrisVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearTenebrisVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateTenebrisVfx();

    private static void DrawTenebrisEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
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
        EffectDrawing.DrawAllTenebrisVfx(sb);
        sb.End();
    }
}
