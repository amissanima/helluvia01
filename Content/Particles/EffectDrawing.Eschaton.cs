#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly MinaBossPalette EschatonSolarAbyssPalette = new(
        ObsidianVoid: new Color(6, 1, 5),
        DeepViolet: new Color(86, 8, 22),
        ArcaneViolet: new Color(238, 26, 52),
        AmuletRuby: new Color(255, 68, 32),
        AmuletGold: new Color(255, 212, 108),
        EyeAmber: new Color(255, 234, 162),
        HotCore: new Color(255, 252, 244)
    );

    private static readonly BurningShockwaveProfile EschatonLmbCrimsonWave = BurningShockwaveProfile.SolarCrimson with
    {
        StartRadiusPx = 22f,
        MaxRadiusPx = 460f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 165f,
        EdgeJaggednessPx = 26f,
        FlowSpeed = 4.4f,
        ExpandEasePower = 2.35f
    };

    private static readonly BurningShockwaveProfile EschatonLmbGoldWave = BurningShockwaveProfile.SeraphicGold with
    {
        StartRadiusPx = 18f,
        MaxRadiusPx = 380f,
        EdgeThicknessPx = 20f,
        TrailLengthPx = 140f,
        EdgeJaggednessPx = 18f,
        FlowSpeed = 3.8f,
        ExpandEasePower = 2.15f
    };

    private static readonly BurningShockwaveProfile EschatonMicroWave = BurningShockwaveProfile.SolarCrimson with
    {
        StartRadiusPx = 12f,
        MaxRadiusPx = 165f,
        EdgeThicknessPx = 14f,
        TrailLengthPx = 68f,
        EdgeJaggednessPx = 16f,
        FlowSpeed = 4.2f,
        ExpandEasePower = 2.55f
    };

    private static readonly BurningShockwaveProfile EschatonApocalypseWaveA = BurningShockwaveProfile.SolarCrimson with
    {
        StartRadiusPx = 36f,
        MaxRadiusPx = 1580f,
        EdgeThicknessPx = 38f,
        TrailLengthPx = 430f,
        EdgeJaggednessPx = 36f,
        FlowSpeed = 3.8f,
        ExpandEasePower = 2.20f
    };

    private static readonly BurningShockwaveProfile EschatonApocalypseWaveB = BurningShockwaveProfile.SeraphicGold with
    {
        StartRadiusPx = 28f,
        MaxRadiusPx = 1360f,
        EdgeThicknessPx = 32f,
        TrailLengthPx = 360f,
        EdgeJaggednessPx = 24f,
        FlowSpeed = 3.4f,
        ExpandEasePower = 2.05f
    };

    private static readonly BurningShockwaveProfile EschatonApocalypseWaveC = BurningShockwaveProfile.RubyConstellation with
    {
        StartRadiusPx = 32f,
        MaxRadiusPx = 1680f,
        EdgeThicknessPx = 34f,
        TrailLengthPx = 440f,
        EdgeJaggednessPx = 34f,
        FlowSpeed = 4.0f,
        ExpandEasePower = 2.35f
    };

    private struct EschatonTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = RailBeamRift, 2 = DoubleSupernova, 3 = MicroCollapse, 4 = RiftBoltStrike
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    public struct EschatonDiesIraeFrame
    {
        public Vector2 EpicenterWorld;
        public int AgeTicks;
        public int TotalTicks;
        public float Seed;
        public float Surge01;
        public ulong LastFrame;
    }

    private const int MaxEschatonVfx = 64;
    private static readonly EschatonTransientVfx[] _eschatonVfxPool = new EschatonTransientVfx[MaxEschatonVfx];
    private static int _eschatonVfxCursor;
    private static EschatonDiesIraeFrame _activeDiesIrae;

    public static void SubmitActiveDiesIrae(Vector2 epicenterWorld, int ageTicks, int totalTicks, float seed, float surge01)
    {
        if (Main.dedServ)
            return;

        _activeDiesIrae = new EschatonDiesIraeFrame
        {
            EpicenterWorld = epicenterWorld,
            AgeTicks = ageTicks,
            TotalTicks = Math.Max(60, totalTicks),
            Seed = seed,
            Surge01 = surge01,
            LastFrame = Main.GameUpdateCount
        };
    }

    public static void SpawnEschatonRailBeam(Vector2 startWorld, Vector2 endWorld, float angle)
    {
        if (Main.dedServ)
            return;

        _eschatonVfxPool[_eschatonVfxCursor] = new EschatonTransientVfx
        {
            Active = true,
            Kind = 1,
            StartWorld = startWorld,
            EndWorld = endWorld,
            Angle = angle,
            RadiusPx = 115f,
            Age = 0,
            MaxAge = 28,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _eschatonVfxCursor = (_eschatonVfxCursor + 1) % MaxEschatonVfx;
    }

    public static void SpawnEschatonDoubleSupernova(Vector2 epicenterWorld, float impactAngle, float blastRadiusPx = 350f)
    {
        if (Main.dedServ)
            return;

        _eschatonVfxPool[_eschatonVfxCursor] = new EschatonTransientVfx
        {
            Active = true,
            Kind = 2,
            StartWorld = epicenterWorld,
            EndWorld = epicenterWorld,
            Angle = impactAngle,
            RadiusPx = blastRadiusPx,
            Age = 0,
            MaxAge = 46,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _eschatonVfxCursor = (_eschatonVfxCursor + 1) % MaxEschatonVfx;
    }

    public static void SpawnEschatonMicroCollapse(Vector2 posWorld, float angle)
    {
        if (Main.dedServ)
            return;

        _eschatonVfxPool[_eschatonVfxCursor] = new EschatonTransientVfx
        {
            Active = true,
            Kind = 3,
            StartWorld = posWorld,
            EndWorld = posWorld,
            Angle = angle,
            RadiusPx = 140f,
            Age = 0,
            MaxAge = 18,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _eschatonVfxCursor = (_eschatonVfxCursor + 1) % MaxEschatonVfx;
    }

    public static void SpawnEschatonRiftStrikeBeam(Vector2 riftWorld, Vector2 targetWorld)
    {
        if (Main.dedServ)
            return;

        _eschatonVfxPool[_eschatonVfxCursor] = new EschatonTransientVfx
        {
            Active = true,
            Kind = 4,
            StartWorld = riftWorld,
            EndWorld = targetWorld,
            Angle = (targetWorld - riftWorld).ToRotation(),
            RadiusPx = 130f,
            Age = 0,
            MaxAge = 26,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _eschatonVfxCursor = (_eschatonVfxCursor + 1) % MaxEschatonVfx;
    }

    internal static void ClearEschatonVfx()
    {
        Array.Clear(_eschatonVfxPool, 0, _eschatonVfxPool.Length);
        _activeDiesIrae = default;
    }

    internal static void UpdateEschatonVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxEschatonVfx; i++)
        {
            if (!_eschatonVfxPool[i].Active)
                continue;
            _eschatonVfxPool[i].Age++;
            if (_eschatonVfxPool[i].Age >= _eschatonVfxPool[i].MaxAge)
                _eschatonVfxPool[i].Active = false;
        }
    }

    private static bool IsDiesIraeLive() =>
        _activeDiesIrae.LastFrame != 0 && Main.GameUpdateCount - _activeDiesIrae.LastFrame <= 2;

    // =========================================================================
    // 1. НАТЯЖЕНИЕ ЛКМ ESCHATON (0.95с СИНГУЛЯРНО-РЕЛЬСОВЫЙ ЗАРЯД НА ДУЛЕ)
    // =========================================================================

    public static void DrawEschatonRailCharge(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        int ageTicks,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.1f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 32f;
        Vector2 muzzleScreen = muzzleWorld - Main.screenPosition;

        Color pitchBlack = new(5, 0, 4);
        Color crimson = new(245, 24, 52);
        Color solarGold = new(255, 212, 108);
        Color pureWhite = Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;

        // 1. Тёмная сингулярная тень + ало-золотое сияние перед дулом
        float r = MathHelper.Lerp(18f, 78f, ease);
        sb.Draw(bloom, muzzleScreen, null, Surface(pitchBlack, 0.85f * ease), 0f, bloom.Size() * 0.5f, (r * 2.4f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzleScreen, null, Emission(crimson, (0.45f + 0.45f * t) * ease), 0f, bloom.Size() * 0.5f, (r * 2.5f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Шейдерный вихрь AccretionVortex + пространственный разлом AbyssWindow
        DrawAccretionVortex(
            worldCenter: muzzleWorld,
            diameterPx: r * 1.95f,
            intensity: (0.75f + 0.65f * t) * ease,
            suctionSpeed: 2.2f + 2.4f * t,
            darkColor: pitchBlack,
            primaryColor: crimson,
            coreColor: solarGold,
            transformMatrix: view
        );

        if (t > 0.28f)
        {
            float tearT = (t - 0.28f) / 0.72f;
            DrawDimensionalTear(
                worldCenter: muzzleWorld,
                rotation: aimAngle + MathHelper.PiOver2,
                lengthPx: MathHelper.Lerp(32f, 148f, tearT),
                widthPx: MathHelper.Lerp(12f, 44f, tearT),
                openProgress: tearT,
                seed: seed,
                abyssColor: pitchBlack,
                nebulaColor: crimson,
                rimColor: solarGold,
                intensity: 1.35f * tearT,
                transformMatrix: view
            );
        }

        // 3. Два встречных 3D-гироскопа (DemonicRuneRing + SeraphicRuneRing) прямо у дула!
        Draw3DGyroscopeQuad(
            sb, DemonicRuneRing, muzzleWorld,
            radiusPx: r * 1.12f,
            spinZ: time * (4.5f + 5.0f * t) + seed,
            pitchX: 0f, yawY: 1.18f, rollAfterZ: aimAngle,
            tint: crimson * (0.95f * ease),
            additive: true, transformMatrix: view, passes: 2
        );
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, muzzleWorld + fwd * (14f * ease),
            radiusPx: r * 0.78f,
            spinZ: -time * (6.2f + 5.5f * t) - seed,
            pitchX: 0f, yawY: 1.18f, rollAfterZ: aimAngle,
            tint: solarGold * (0.92f * ease),
            additive: true, transformMatrix: view, passes: 2
        );

        // 4. Прицельный сжимающийся рельсовый коридор + 2.5D-печать
        DrawOccultPentagramSeal(
            sb, muzzleScreen, r * 0.85f, aimAngle, time * 5.2f + seed,
            ease * 0.92f, pitchBlack, crimson, solarGold, flashProgress: t * 0.8f
        );

        float sightLen = MathHelper.Lerp(200f, 1180f, ease);
        float sightW = MathHelper.Lerp(16f, 2.2f, t);
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        sb.Draw(ribbon, muzzleScreen, null, Emission(crimson, 0.30f + 0.58f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, (sightW * 2.0f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, muzzleScreen, null, Emission(solarGold, 0.45f + 0.52f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, sightW / ribbon.Height), SpriteEffects.None, 0f);

        // 5. Трещащие ало-золотые молнии вдоль рельс в финальной фазе натяжения
        if (t > 0.45f)
        {
            float boltAlpha = (t - 0.45f) / 0.55f;
            float snap = MathF.Floor(time * 28f) + ageTicks / 2;
            Vector2 railBack = crossbowWorld - Main.screenPosition - fwd * 18f;
            DrawUltraHDLightning(sb, railBack, muzzleScreen + fwd * 18f, snap * 7.3f + seed, 2.6f, 14f, boltAlpha, pitchBlack, crimson, pureWhite, spawnBranches: false);

            float ringD = MathHelper.Lerp(130f, 32f, boltAlpha);
            Vector2 s25 = new((ringD * 0.32f) / shock.Width, ringD / shock.Height);
            sb.Draw(shock, muzzleScreen, null, Emission(solarGold, 0.85f * boltAlpha), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 2. РЕЛЯТИВИСТСКИЙ СИНГУЛЯРНЫЙ БОЛТ В ПОЛЁТЕ (ЛКМ ESCHATON)
    // =========================================================================

    public static void DrawEschatonCataclysmBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        int ageTicks,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();

        Color pitchBlack = new(4, 0, 5);
        Color crimson = new(245, 22, 52);
        Color solarGold = new(255, 214, 108);
        Color pureWhite = Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // 1. Гигантский обсидианово-ало-золотой плазменный хвост
        if (trailWorld.Length >= 2)
        {
            int count = trailWorld.Length;
            float maxIdx = Math.Max(1f, count - 1);
            for (int i = count - 1; i >= 1; i--)
            {
                Vector2 a = trailWorld[i] - Main.screenPosition;
                Vector2 b = trailWorld[i - 1] - Main.screenPosition;
                Vector2 d = b - a;
                float len = d.Length();
                if (len < 0.3f) continue;

                float u = i / maxIdx;
                float fade = MathF.Pow(1f - u, 1.15f);
                float segAng = d.ToRotation();
                sb.Draw(ribbon, a, null, Emission(crimson, 0.72f * fade), segAng, ribOrig, new Vector2((len + 3f) / ribbon.Width, (46f * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, a, null, Surface(pitchBlack, 0.92f * fade), segAng, ribOrig, new Vector2((len + 3f) / ribbon.Width, (24f * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, a, null, Emission(solarGold, 0.95f * fade), segAng, ribOrig, new Vector2((len + 3f) / ribbon.Width, (9f * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Аккреционное ядро + сверхзвуковое копьё-болт
        DrawAccretionVortex(headWorld, 118f, 1.25f, 3.6f, pitchBlack, crimson, pureWhite, view);
        sb.Draw(bloom, headScreen, null, Emission(crimson, 0.78f), 0f, bloom.Size() * 0.5f, 128f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 12f, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(142f / diamond.Width, 34f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 12f, null, Emission(crimson, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(126f / diamond.Width, 22f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 16f, null, Emission(pureWhite, 1.0f), angle, diamond.Size() * 0.5f, new Vector2(104f / diamond.Width, 8f / diamond.Height), SpriteEffects.None, 0f);

        // 3. 2.5D кольцо сжатия Маха на острие болта
        Vector2 s25 = new((88f * 0.30f) / shock.Width, 88f / shock.Height);
        sb.Draw(shock, headScreen - fwd * 8f, null, Emission(solarGold, 0.92f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        // 4. Спиральные чёрно-алые молнии назад по хвосту
        if (trailWorld.Length >= 4)
        {
            float snap = MathF.Floor(time * 30f) + ageTicks;
            Vector2 tailPt = trailWorld[Math.Min(trailWorld.Length - 1, 6)] - Main.screenPosition;
            DrawUltraHDLightning(sb, tailPt, headScreen, snap * 9.1f + seed, 3.2f, 24f, 0.92f, pitchBlack, solarGold, pureWhite, spawnBranches: false);
        }
    }

    // =========================================================================
    // 3. BACKDROP PASS (ПЕРЕД СНАРЯДАМИ) — ЗАТМЕНИЕ + ЗВЁЗДНОЕ ПОЛЕ + OVERDRIVE TUNNEL!
    // =========================================================================

    internal static void DrawEschatonBackdropPass(SpriteBatch sb)
    {
        if (Main.dedServ || !IsDiesIraeLive())
            return;

        ref readonly EschatonDiesIraeFrame f = ref _activeDiesIrae;
        float t = Math.Clamp(f.AgeTicks / (float)f.TotalTicks, 0f, 1f);
        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(f.AgeTicks / 24f, 0f, 1f));
        float fadeOut = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((f.AgeTicks - (f.TotalTicks - 48)) / 48f, 0f, 1f));
        float env = fadeIn * fadeOut;
        if (env <= 0.01f)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Viewport vp = Main.graphics.GraphicsDevice.Viewport;
        int vpW = vp.Width > 0 ? vp.Width : Main.screenWidth;
        int vpH = vp.Height > 0 ? vp.Height : Main.screenHeight;
        Vector2 centerViewport = Vector2.Transform(f.EpicenterWorld - Main.screenPosition, view);

        // 1. Затмение неба + багровое параллаксное звёздное поле в координатах мира
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );
        DrawBlackEclipseBackdrop(sb, 0.56f * env);
        DrawCrimsonStarfield(sb, view, 0.92f * env, skipTilesAndWalls: false, beginEndBatch: false);
        sb.End();

        // 2. Периферийный кинематографический туннель скорости MinaOverdriveTunnel.fxb (Matrix.Identity!)
        float drive = Math.Clamp(f.AgeTicks / 228f, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        DrawMinaOverdriveBackdrop(
            sb: sb,
            centerViewportPx: centerViewport,
            driveProgress: drive,
            opacity: 0.62f * env,
            activeSectorAngle: time * 1.4f + f.Seed,
            sectorIntensity: 0.45f + 0.55f * f.Surge01,
            dashSurge: f.Surge01,
            parryFlash: f.AgeTicks >= 228 && f.AgeTicks <= 255 ? 1f - (f.AgeTicks - 228) / 27f : 0f,
            viewportWidth: vpW,
            viewportHeight: vpH
        );
        sb.End();
    }

    // =========================================================================
    // 4. FOREGROUND PASS (ПОСЛЕ СНАРЯДОВ) — ВСЕ ЛУЧИ, СВЕРХНОВЫЕ, ГАРГАНТЮА И СУДНЫЙ ДЕНЬ!
    // =========================================================================

    internal static void DrawEschatonForegroundPass(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        // 1. Все схлопывающиеся лазеры чёрной дыры (HoleCollapseLasers)
        UpdateAndDrawHoleCollapseLasers(sb);

        // 2. Все активные разовые VFX (рельсовые разломы ЛКМ, Двойные Сверхновые, 7 разломных лучей ПКМ)
        for (int i = 0; i < MaxEschatonVfx; i++)
        {
            ref readonly EschatonTransientVfx v = ref _eschatonVfxPool[i];
            if (!v.Active)
                continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            if (v.Kind == 1)
                DrawRailBeamRiftTransient(sb, in v, p, view);
            else if (v.Kind == 2)
                DrawDoubleSupernovaTransient(sb, in v, p, view);
            else if (v.Kind == 3)
                DrawMicroCollapseTransient(sb, in v, p, view);
            else if (v.Kind == 4)
                DrawRiftStrikeBeamTransient(sb, in v, p, view);
        }

        // 3. Главный 3-актовый кинематограф-апокалипсис ПКМ "DIES IRAE"!
        if (IsDiesIraeLive())
            DrawDiesIraeForeground(sb, in _activeDiesIrae, view);

        sb.End();
    }

    private static void DrawRailBeamRiftTransient(SpriteBatch sb, in EschatonTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.32f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 startScreen = v.StartWorld - Main.screenPosition;
        Vector2 endScreen = v.EndWorld - Main.screenPosition;
        Vector2 delta = endScreen - startScreen;
        float len = delta.Length();
        if (len < 8f)
            return;

        Color pitchBlack = new(5, 0, 4);
        Color crimson = new(245, 22, 52);
        Color solarGold = new(255, 212, 108);
        Color pureWhite = Color.White;

        // Пусковой портал Мины в багрово-золотой палитре Eschaton прямо на дуле!
        DrawMinaDashLaunchPortal(sb, v.StartWorld, v.Angle, p, v.Seed, isSuddenStrike: true, transformMatrix: view, palette: EschatonSolarAbyssPalette);
        if (v.Age < MinaDashHitRayTicks)
            DrawMinaDashHitRays(sb, v.StartWorld, v.Angle, v.Age);

        // Рельсовый плазменный разлом (AlchemicalBeam + SeraphicRiftSlash + двойной CrimsonLightning!)
        float beamW = MathHelper.Lerp(64f, 12f, p);
        DrawAlchemicalBeam(sb, v.StartWorld, v.Angle, len, beamW, time, v.Seed, pitchBlack, crimson, solarGold, fade, scrollSpeed: 26f, drawNozzleBloom: true, transformMatrix: view);

        Vector2 midScreen = (startScreen + endScreen) * 0.5f;
        DrawSeraphicRiftSlash(midScreen, v.Angle, p, len, MathHelper.Lerp(155f, 32f, p), pitchBlack, crimson, solarGold, pureWhite, 1.35f * fade);

        DrawCrimsonLightning(v.StartWorld, v.EndWorld, p, v.Seed, 1.05f * fade, blackMode: false, tint: solarGold, transformMatrix: view);
        DrawCrimsonLightning(v.StartWorld, v.EndWorld, p, v.Seed + 17.3f, 0.90f * fade, blackMode: true, tint: crimson, transformMatrix: view);

        // 2.5D кольца сжатия вдоль траектории рельсы
        Texture2D shock = SoftShockwaveRing;
        Vector2 shockOrig = shock.Size() * 0.5f;
        float ease = 1f - MathF.Pow(1f - p, 2.4f);
        for (int r = 0; r < 4; r++)
        {
            float frac = 0.12f + r * 0.22f;
            Vector2 rPos = Vector2.Lerp(startScreen, endScreen, frac);
            float d = MathHelper.Lerp(38f, 156f, ease);
            Vector2 s25 = new((d * 0.30f) / shock.Width, d / shock.Height);
            sb.Draw(shock, rPos, null, Emission(r % 2 == 0 ? solarGold : crimson, 0.88f * fade), v.Angle, shockOrig, s25, SpriteEffects.None, 0f);
        }

        DrawSharpCrossFlare(startScreen, v.Angle, p, 320f, 22f, pitchBlack, crimson, pureWhite, fade, 0.78f);
    }

    private static void DrawDoubleSupernovaTransient(SpriteBatch sb, in EschatonTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.18f);
        if (fade <= 0.01f)
            return;

        float ease = 1f - MathF.Pow(1f - p, 2.35f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 centerScreen = v.StartWorld - Main.screenPosition;

        Color pitchBlack = new(5, 0, 4);
        Color crimson = new(245, 22, 52);
        Color solarGold = new(255, 212, 108);
        Color pureWhite = Color.White;

        // 1. Двойная горящая ударная волна BurningShockwave.fx (Алая + Золотая!)
        BurningShockwaveProfile w1 = EschatonLmbCrimsonWave with { MaxRadiusPx = v.RadiusPx * 1.38f, Seed = v.Seed };
        BurningShockwaveProfile w2 = EschatonLmbGoldWave with { MaxRadiusPx = v.RadiusPx * 1.12f, Seed = v.Seed + 9.4f };
        DrawBurningShockwave(sb, v.StartWorld, p, in w1, opacity: 1.30f, transformMatrix: view);
        if (p > 0.08f)
            DrawBurningShockwave(sb, v.StartWorld, (p - 0.08f) / 0.92f, in w2, opacity: 1.18f, transformMatrix: view);

        // 2. Коллапс сингулярности (UniverseCollapse.fx + AccretionVortex.fx) + чёрные языки пламени
        float collapseDiam = MathHelper.Lerp(110f, v.RadiusPx * 1.25f, MathF.Sin(p * MathHelper.PiOver2)) * (1f - MathF.Pow(p, 3.2f));
        DrawAccretionVortex(v.StartWorld, collapseDiam * 1.25f, 1.35f * fade, 3.4f, pitchBlack, crimson, pureWhite, view);
        DrawUniverseCollapse(v.StartWorld, collapseDiam, MathHelper.Lerp(0.28f, 0.98f, p), 1.05f, Color.White * fade, view);
        DrawRadialBlackFlameTongues(sb, centerScreen, v.RadiusPx * 0.85f * ease, p, v.Seed, 10, pitchBlack, crimson, solarGold, fade);

        // 3. Встречные гигантские RadialRays + 3D гироскоп + чернеющая звезда Сверхновой!
        DrawSapphireRays(sb, centerScreen, MathHelper.Lerp(140f, v.RadiusPx * 2.4f, ease), time * 2.2f + v.Seed, pitchBlack, crimson, pureWhite, 1.55f * fade, 1.75f, 0.14f, view);
        DrawSapphireRays(sb, centerScreen, MathHelper.Lerp(110f, v.RadiusPx * 1.85f, ease), -time * 3.1f - v.Seed, crimson, solarGold, pureWhite, 1.30f * fade, 2.0f, 0.11f, view);

        Draw3DGyroscopeQuad(sb, DemonicRuneRing, v.StartWorld, MathHelper.Lerp(54f, v.RadiusPx * 0.85f, ease), time * 5.2f + v.Seed, 0.86f, 0.42f, v.Angle, solarGold * (0.88f * fade), true, view, passes: 2);

        if (v.Age >= 6 && v.Age <= 26)
            DrawSupernovaCrispStar(sb, v.StartWorld, v.Age, powerRatio: 0.78f, opacity: 1f);

        DrawSharpCrossFlare(centerScreen, v.Angle, p, v.RadiusPx * 1.65f, 28f, pitchBlack, crimson, pureWhite, fade, 0.86f);
    }

    private static void DrawMicroCollapseTransient(SpriteBatch sb, in EschatonTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.3f);
        if (fade <= 0.01f)
            return;

        Vector2 centerScreen = v.StartWorld - Main.screenPosition;
        BurningShockwaveProfile mw = EschatonMicroWave with { Seed = v.Seed };
        DrawBurningShockwave(sb, v.StartWorld, p, in mw, opacity: 1.15f, transformMatrix: view);
        DrawUniverseCollapse(v.StartWorld, MathHelper.Lerp(45f, 155f, p), MathHelper.Lerp(0.35f, 0.96f, p), 0.75f, Color.White * fade, view);
        DrawSharpCrossFlare(centerScreen, v.Angle, p, 190f, 14f, new Color(5, 0, 4), new Color(245, 24, 52), new Color(255, 232, 162), fade, 0.72f);
    }

    private static void DrawRiftStrikeBeamTransient(SpriteBatch sb, in EschatonTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.35f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 aScreen = v.StartWorld - Main.screenPosition;
        Vector2 bScreen = v.EndWorld - Main.screenPosition;
        float len = Vector2.Distance(aScreen, bScreen);
        if (len < 10f)
            return;

        Color pitchBlack = new(5, 0, 4);
        Color crimson = new(245, 22, 52);
        Color solarGold = new(255, 212, 108);
        Color pureWhite = Color.White;

        // Портал-разлом запуска на периферии + сходящийся луч-болт Судного Дня прямо в Гаргантюа!
        DrawMinaDashLaunchPortal(sb, v.StartWorld, v.Angle, p, v.Seed, isSuddenStrike: true, transformMatrix: view, palette: EschatonSolarAbyssPalette);
        if (v.Age < MinaDashHitRayTicks)
            DrawMinaDashHitRays(sb, v.EndWorld, v.Angle, v.Age);

        float beamW = MathHelper.Lerp(56f, 10f, p);
        DrawAlchemicalBeam(sb, v.StartWorld, v.Angle, len, beamW, time, v.Seed, pitchBlack, crimson, solarGold, fade, scrollSpeed: 28f, drawNozzleBloom: true, transformMatrix: view);
        DrawSeraphicRiftSlash((aScreen + bScreen) * 0.5f, v.Angle, p, len, MathHelper.Lerp(140f, 28f, p), pitchBlack, crimson, solarGold, pureWhite, 1.25f * fade);
        DrawCrimsonLightning(v.StartWorld, v.EndWorld, p, v.Seed, 1.10f * fade, blackMode: false, tint: solarGold, transformMatrix: view);
        DrawUltraHDLightning(sb, aScreen, bScreen, MathF.Floor(time * 26f) + v.Seed, 4.2f * fade, 28f, fade, pitchBlack, crimson, pureWhite, spawnBranches: true);
    }

    // =========================================================================
    // 5. ТРЁХАКТОВЫЙ КИНЕМАТОГРАФ-АПОКАЛИПСИС "DIES IRAE" (ПКМ ESCHATON!)
    //    Act I   (0..72):   Затмение + 3D-печать + Рождение Гаргантюа
    //    Act II  (72..204): 7 Небесных Разломов (AbyssWindow + PalmWarning + 7 сходящихся лучей)
    //    Act III (204..330): Коллапс Вселенной -> 10-тиковый BW -> СВЕРХНОВАЯ СУДНОГО ДНЯ!
    // =========================================================================

    private static void DrawDiesIraeForeground(SpriteBatch sb, in EschatonDiesIraeFrame f, Matrix view)
    {
        int age = f.AgeTicks;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 epicWorld = f.EpicenterWorld;
        Vector2 epicScreen = epicWorld - Main.screenPosition;

        Color pitchBlack = new(4, 0, 5);
        Color deepCrimson = new(148, 8, 28);
        Color crimson = new(245, 22, 52);
        Color solarGold = new(255, 212, 108);
        Color pureWhite = Color.White;

        // ---------------------------------------------------------------------
        // АКТ I & II (тики 0..228): Печать Бездны + Всасывание + Релятивистская Чёрная Дыра Гаргантюа!
        // ---------------------------------------------------------------------
        if (age < 232)
        {
            float birth01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp(age / 58f, 0f, 1f));
            float implosion01 = Math.Clamp((age - 204) / 24f, 0f, 1f);
            float shrinkMul = 1f - MathF.Pow(implosion01, 2.2f) * 0.88f;
            float drive01 = Math.Clamp(age / 204f, 0f, 1f);

            // 1. Трёхслойная демоническая ритуальная печать + 3 наклонных 3D-гироскопа!
            float sealR = MathHelper.Lerp(65f, 340f, birth01) * shrinkMul;
            DrawDemonicHexSeal(
                sb, epicScreen, sealR, time * 0.85f + f.Seed,
                0.92f * birth01 * (1f - implosion01 * 0.7f),
                crimson, solarGold,
                blackOuterRing: true, includePentagram: true, transformMatrix: view
            );

            Draw3DGyroscopeQuad(sb, DemonicRuneRing, epicWorld, sealR * 1.18f, time * 2.2f + f.Seed, 1.05f, 0.25f, 0.22f, crimson * (0.85f * birth01), true, view, passes: 2);
            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, epicWorld, sealR * 0.94f, -time * 3.1f - f.Seed, -0.82f, 0.48f, -0.35f, solarGold * (0.88f * birth01), true, view, passes: 2);
            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, epicWorld, sealR * 1.38f, time * 1.3f + f.Seed, 0.42f, -0.92f, 0.52f, crimson * (0.55f * birth01), true, view, passes: 1);

            // 2. Вихревое всасывание AccretionVortex + 8 спиральных рукавов
            float bhWorldDiam = MathHelper.Lerp(80f, 410f, birth01) * (1f + 0.16f * f.Surge01) * shrinkMul;
            DrawAccretionVortex(epicWorld, bhWorldDiam * 1.32f, (1.15f + 0.45f * drive01) * birth01, 2.4f + 2.2f * drive01, pitchBlack, crimson, solarGold, view);
            DrawVortexSuctionArms(sb, epicScreen, time, armCount: 8, outerRadiusPx: bhWorldDiam * 0.65f, innerRadiusPx: bhWorldDiam * 0.14f, twistRadians: 3.1f, maxThicknessPx: 8.5f, darkColor: pitchBlack, glowColor: crimson, coreColor: solarGold, opacity: 0.92f * birth01);

            // 3. МАССИВНАЯ РЕЛЯТИВИСТСКАЯ ЧЁРНАЯ ДЫРА ГАРГАНТЮА (MinaGargantuaBlackHole.fxb — Matrix.Identity!)
            Vector2 viewportCenter = Vector2.Transform(epicScreen, view);
            float zoom = MathF.Sqrt(view.M11 * view.M11 + view.M12 * view.M12);
            if (zoom < 0.1f) zoom = 1f;
            float gargantuaDiamPx = bhWorldDiam * zoom;
            float diskTilt = -0.36f + MathF.Sin(time * 1.2f + f.Seed) * 0.08f;

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
            DrawGargantuaSuctionField(sb, viewportCenter, gargantuaDiamPx * 1.15f, diskTilt, 0.95f * birth01, 1.15f);
            DrawGargantuaBlackHole(
                sb: sb,
                screenCenter: viewportCenter,
                diameterPx: gargantuaDiamPx,
                diskTiltRad: diskTilt,
                opacity: birth01 * (1f - implosion01 * 0.25f),
                spinSpeed: 1.2f + 1.8f * drive01,
                intensity: 1.05f + 0.30f * f.Surge01,
                centerClear: 0f
            );
            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                view
            );

            // 4. АКТ II (тики 56..204): 7 орбитальных пространственных разломов + телеграфы PalmWarning вокруг Гаргантюа!
            if (age >= 56 && age <= 212)
            {
                const int riftCount = 7;
                for (int k = 0; k < riftCount; k++)
                {
                    int strikeTick = 84 + k * 18; // 84, 102, 120, 138, 156, 174, 192
                    int appearTick = strikeTick - 26;
                    if (age < appearTick || age > strikeTick + 16)
                        continue;

                    Vector2 riftWorld = GetDiesIraeRiftPosition(epicWorld, k, f.Seed);
                    Vector2 riftScreen = riftWorld - Main.screenPosition;
                    float toCenterAng = (epicWorld - riftWorld).ToRotation();

                    float riftOpen = age <= strikeTick
                        ? MathHelper.SmoothStep(0f, 1f, (age - appearTick) / 26f)
                        : 1f - (age - strikeTick) / 16f;

                    DrawDimensionalTear(
                        worldCenter: riftWorld,
                        rotation: toCenterAng + MathHelper.PiOver2,
                        lengthPx: MathHelper.Lerp(64f, 240f, riftOpen),
                        widthPx: MathHelper.Lerp(22f, 78f, riftOpen),
                        openProgress: riftOpen,
                        seed: f.Seed + k * 11.7f,
                        abyssColor: pitchBlack,
                        nebulaColor: crimson,
                        rimColor: solarGold,
                        intensity: 1.55f * riftOpen,
                        transformMatrix: view
                    );

                    if (age < strikeTick)
                    {
                        float warnP = (age - appearTick) / 26f;
                        DrawMinaPalmWarning(sb, riftScreen, warnP, scale: 0.52f);
                    }
                }
            }

            // 5. Коллапс Вселенной прямо перед детонацией (тики 204..228)
            if (age >= 204)
            {
                float cPhase = MathHelper.Lerp(0.05f, 0.50f, implosion01);
                DrawUniverseCollapse(epicWorld, MathHelper.Lerp(560f, 160f, implosion01), cPhase, 1.35f, Color.White, view);
                DrawSapphireRays(sb, epicScreen, MathHelper.Lerp(220f, 820f, implosion01), time * 5.5f, deepCrimson, crimson, pureWhite, 1.85f * implosion01, 2.0f, 0.14f, view);
            }
        }

        // ---------------------------------------------------------------------
        // АКТ III (тики 228..330): КОЛЛАПС ВСЕЛЕННОЙ И СВЕРХНОВАЯ СУДНОГО ДНЯ!
        // ---------------------------------------------------------------------
        if (age >= 228)
        {
            int blastAge = age - 228; // 0..102
            float bp = Math.Clamp(blastAge / 102f, 0f, 1f);
            float bFade = MathF.Pow(1f - bp, 1.15f);
            float bEase = 1f - MathF.Pow(1f - bp, 2.25f);

            // 1. Небесный столб Судного Дня: VolumetricRays (DrawGodRayPillar) + TartarusHellfire.fxb!
            if (bFade > 0.02f)
            {
                Vector2 skyBottomWorld = epicWorld + new Vector2(0f, 850f);
                DrawGodRayPillar(skyBottomWorld, 1950f, MathHelper.Lerp(260f, 440f, bEase), -MathHelper.PiOver2, 0.14f, 18f, pitchBlack, crimson, solarGold, 1.45f * bFade, view);
                TryDrawTartarusHellfireVolume(sb, skyBottomWorld - Main.screenPosition, -MathHelper.PiOver2, 1850f, MathHelper.Lerp(420f, 120f, bp), speed: 6.2f, opacity: 0.92f * bFade, seed: f.Seed, tipTaper: 0.35f, heatBoost: 0.95f * bFade, view: view);
            }

            // 2. Тройной каскад гигантских BurningShockwave (SolarCrimson + SeraphicGold + RubyConstellation до 1680px!)
            BurningShockwaveProfile wa = EschatonApocalypseWaveA with { Seed = f.Seed };
            BurningShockwaveProfile wb = EschatonApocalypseWaveB with { Seed = f.Seed + 7.1f };
            BurningShockwaveProfile wc = EschatonApocalypseWaveC with { Seed = f.Seed + 19.3f };
            DrawBurningShockwave(sb, epicWorld, bp, in wa, opacity: 1.45f, transformMatrix: view);
            if (bp > 0.07f)
                DrawBurningShockwave(sb, epicWorld, (bp - 0.07f) / 0.93f, in wb, opacity: 1.35f, transformMatrix: view);
            if (bp > 0.15f)
                DrawBurningShockwave(sb, epicWorld, (bp - 0.15f) / 0.85f, in wc, opacity: 1.25f, transformMatrix: view);

            // 3. ПОЛНЫЙ СТЕК СВЕРХНОВОЙ (DrawSupernovaDetonationVisuals + DrawSupernovaCrispStar — гигантские RadialRays 1280px, чернеющая звезда, 5 волн, чёрная дыра!)
            if (blastAge <= 62)
            {
                DrawSupernovaDetonationVisuals(sb, epicWorld, blastAge, 62, blastRadiusPx: 720f, powerRatio: 1.42f);
                DrawSupernovaCrispStar(sb, epicWorld, blastAge, powerRatio: 1.45f, opacity: 1f);
            }

            // 4. Радиальные чёрные языки пламени + 3D-гироскопы детонации + 14 радиальных ало-золотых молний!
            DrawRadialBlackFlameTongues(sb, epicScreen, 620f * bEase, bp, f.Seed, 14, pitchBlack, crimson, solarGold, bFade);
            Draw3DGyroscopeQuad(sb, DemonicRuneRing, epicWorld, MathHelper.Lerp(120f, 640f, bEase), time * 4.5f + f.Seed, 0.82f, 0.38f, 0.25f, crimson * (0.90f * bFade), true, view, passes: 2);
            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, epicWorld, MathHelper.Lerp(90f, 520f, bEase), -time * 5.8f - f.Seed, -0.74f, 0.52f, -0.45f, solarGold * (0.90f * bFade), true, view, passes: 2);

            if (bp < 0.72f)
            {
                float boltAlpha = 1f - bp / 0.72f;
                float snap = MathF.Floor(time * 28f) + blastAge / 2;
                for (int b = 0; b < 14; b++)
                {
                    float a = (MathHelper.TwoPi * b / 14f) + (Hash01(f.Seed + b * 13.7f) - 0.5f) * 0.28f;
                    float len = MathHelper.Lerp(260f, 880f, bEase) * (0.75f + 0.35f * Hash01(f.Seed + b * 29.1f));
                    Vector2 endScreen = epicScreen + a.ToRotationVector2() * len;
                    DrawUltraHDLightning(sb, epicScreen, endScreen, snap * 7.1f + f.Seed + b * 31.3f, (b % 2 == 0 ? 5.8f : 3.8f) * boltAlpha, 44f, boltAlpha, pitchBlack, b % 2 == 0 ? crimson : solarGold, pureWhite, spawnBranches: b % 2 == 0);
                }
            }
        }
    }

    public static Vector2 GetDiesIraeRiftPosition(Vector2 epicenterWorld, int index, float seed)
    {
        // 7 равномерно-драматических небесных разломов вокруг Гаргантюа (дуга 360° с радиусом 460..580px)
        float angle = -MathHelper.PiOver2 + index * (MathHelper.TwoPi / 7f) + MathF.Sin(seed + index * 2.1f) * 0.14f;
        float dist = 480f + (index % 2 == 0 ? 85f : 0f);
        return epicenterWorld + angle.ToRotationVector2() * dist;
    }
}

public sealed class EschatonVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += HookDrawEschatonAroundProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= HookDrawEschatonAroundProjectiles;
        EffectDrawing.ClearEschatonVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearEschatonVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateEschatonVfx();

    private static void HookDrawEschatonAroundProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        if (!Main.dedServ)
            EffectDrawing.DrawEschatonBackdropPass(Main.spriteBatch);

        orig(self);

        if (!Main.dedServ)
            EffectDrawing.DrawEschatonForegroundPass(Main.spriteBatch);
    }
}
