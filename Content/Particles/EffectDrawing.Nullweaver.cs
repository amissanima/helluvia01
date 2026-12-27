#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle NullweaverVoidNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(6, 0, 12),
        MainColor = new Color(168, 42, 245),
        CoreColor = new Color(255, 206, 244),
        Lifetime = 18,
        Drag = 0.90f,
        StretchBySpeed = 5.4f
    };

    private static readonly BurningShockwaveProfile NullweaverCritBlastWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(255, 224, 244),
        MidColor = new Color(224, 28, 92),
        TrailColor = new Color(48, 8, 96),
        StartRadiusPx = 16f,
        MaxRadiusPx = 215f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 88f,
        EdgeJaggednessPx = 18f,
        NoiseFrequency = 9.0f,
        TrailTurbulence = 0.74f,
        FlowSpeed = 4.5f,
        ExpandEasePower = 2.40f
    };

    private struct NullweaverTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = MiniRefractionPortal, 2 = Crit10Explosion, 3 = PortalCloseImplosion, 4 = MuzzleShotPulse
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public bool IsCrit;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxNullweaverVfx = 80;
    private static readonly NullweaverTransientVfx[] _nullweaverVfxPool = new NullweaverTransientVfx[MaxNullweaverVfx];
    private static int _nullweaverVfxCursor;

    public static void SpawnNullweaverMiniPortal(Vector2 worldPos, float aimAngle, bool isCritShot)
    {
        if (Main.dedServ)
            return;

        _nullweaverVfxPool[_nullweaverVfxCursor] = new NullweaverTransientVfx
        {
            Active = true, Kind = 1, WorldPos = worldPos, Angle = aimAngle,
            RadiusPx = isCritShot ? 44f : 32f, IsCrit = isCritShot,
            Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nullweaverVfxCursor = (_nullweaverVfxCursor + 1) % MaxNullweaverVfx;
    }

    public static void SpawnNullweaverCritExplosion(Vector2 worldPos, float impactAngle, float radiusPx = 155f)
    {
        if (Main.dedServ)
            return;

        _nullweaverVfxPool[_nullweaverVfxCursor] = new NullweaverTransientVfx
        {
            Active = true, Kind = 2, WorldPos = worldPos, Angle = impactAngle,
            RadiusPx = radiusPx, IsCrit = true,
            Age = 0, MaxAge = 24, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nullweaverVfxCursor = (_nullweaverVfxCursor + 1) % MaxNullweaverVfx;
    }

    public static void SpawnNullweaverPortalClose(Vector2 worldPos)
    {
        if (Main.dedServ)
            return;

        _nullweaverVfxPool[_nullweaverVfxCursor] = new NullweaverTransientVfx
        {
            Active = true, Kind = 3, WorldPos = worldPos, Angle = 0f,
            RadiusPx = 105f, IsCrit = false,
            Age = 0, MaxAge = 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nullweaverVfxCursor = (_nullweaverVfxCursor + 1) % MaxNullweaverVfx;
    }


    public static void SpawnNullweaverMuzzleShot(Vector2 muzzleWorld, float aimAngle, bool isCrit10)
    {
        if (Main.dedServ)
            return;

        _nullweaverVfxPool[_nullweaverVfxCursor] = new NullweaverTransientVfx
        {
            Active = true, Kind = 4, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = isCrit10 ? 38f : 24f, IsCrit = isCrit10,
            Age = 0, MaxAge = isCrit10 ? 13 : 9, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nullweaverVfxCursor = (_nullweaverVfxCursor + 1) % MaxNullweaverVfx;

        // Скромная, но чёткая отдача из пары мелких искр пустоты прямо с дула лука
        int sparkCount = isCrit10 ? 6 : 3;
        Vector2 dir = aimAngle.ToRotationVector2();
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 v = dir.RotatedBy(Main.rand.NextFloat(-0.65f, 0.65f)) * Main.rand.NextFloat(4.5f, isCrit10 ? 12f : 8.5f);
            ParticleSystem.Spawn(
                NullweaverVoidNeedleParticle,
                muzzleWorld + dir * 4f,
                v,
                scaleMult: Main.rand.NextFloat(0.45f, isCrit10 ? 0.95f : 0.72f),
                lifetimeOverride: Main.rand.Next(8, 14)
            );
        }
    }

    internal static void ClearNullweaverVfx() => Array.Clear(_nullweaverVfxPool, 0, _nullweaverVfxPool.Length);

    internal static void UpdateNullweaverVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxNullweaverVfx; i++)
        {
            if (!_nullweaverVfxPool[i].Active) continue;
            _nullweaverVfxPool[i].Age++;
            if (_nullweaverVfxPool[i].Age >= _nullweaverVfxPool[i].MaxAge)
                _nullweaverVfxPool[i].Active = false;
        }
    }

    // =========================================================================
    // 1. ТЁМНАЯ ИГЛА-СТРЕЛА NULLWEAVER (ОБЫЧНАЯ + 10-Я ПОДРЫВНАЯ КРИТ-ИГЛА + РЕФРАКЦИЯ)
    // =========================================================================

    public static void DrawNullweaverNeedleArrow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isCrit10,
        bool isRefracted,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(6, 0, 14);
        Color deepViolet = isCrit10 ? new Color(165, 12, 48) : new Color(118, 24, 212);
        Color mainGlow = isCrit10 ? new Color(248, 28, 78) : (isRefracted ? new Color(204, 72, 255) : new Color(168, 48, 248));
        Color coreCol = isCrit10 ? new Color(255, 232, 240) : new Color(246, 218, 255);

        // 1. Бесшовный сглаженный GPU TriangleStrip-шлейф (0 разрывов и плавное заострение в иголку!)
        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: isCrit10 ? 22f : (isRefracted ? 15f : 14f),
            darkOutlineColor: pitchBlack,
            primaryGlowColor: mainGlow,
            coreGlowColor: coreCol,
            opacity: isCrit10 ? 0.92f : 0.78f,
            darkAlpha: 0.76f,
            widthTaperPower: 1.55f,
            alphaFadePower: 1.75f,
            coreWidthRatio: 0.32f,
            headOverlapPx: 6f,
            transformMatrix: view
        );

        // 2. Скульптурная оккультная игла-кристалл с боковыми гранями-оперением и руническим бликом!
        Vector2 fwd = angle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        Vector2 headScreen = headWorld - Main.screenPosition;

        Texture2D diamond = SoftSharpDiamond;
        Texture2D shard = SoftDiamondShard;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shardOrig = new(shard.Width * 0.14f, shard.Height * 0.5f);

        float needleLen = isCrit10 ? 64f : 48f;
        float needleW = isCrit10 ? 11.5f : 8.2f;

        // Мягкое свечение и кольцо сжатия вокруг наконечника
        sb.Draw(bloom, headScreen, null, Surface(pitchBlack, 0.78f), 0f, bloom.Size() * 0.5f, (isCrit10 ? 48f : 32f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(mainGlow, isCrit10 ? 0.68f : 0.44f), 0f, bloom.Size() * 0.5f, (isCrit10 ? 52f : 34f) / bloom.Width, SpriteEffects.None, 0f);

        // Два загнутых назад обсидианово-фиолетовых крыла-гарды (дают чёткий силуэт оккультной стрелы!)
        Vector2 guardAnchor = headScreen - fwd * (needleLen * 0.16f);
        float wingLen = isCrit10 ? 28f : 20f;
        float wingW = isCrit10 ? 6.2f : 4.6f;
        for (int s = -1; s <= 1; s += 2)
        {
            float wAng = angle + MathHelper.Pi - s * 0.42f;
            Vector2 wPos = guardAnchor + perp * (s * 2.2f);
            sb.Draw(shard, wPos, null, Surface(pitchBlack, 0.96f), wAng, shardOrig, new Vector2((wingLen * 1.18f) / shard.Width, (wingW * 1.48f) / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, wPos, null, Emission(deepViolet, 0.92f), wAng, shardOrig, new Vector2(wingLen / shard.Width, wingW / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, wPos, null, Emission(coreCol, 0.85f), wAng, shardOrig, new Vector2((wingLen * 0.65f) / shard.Width, (wingW * 0.34f) / shard.Height), SpriteEffects.None, 0f);
        }

        // Главное гранёное лезвие-игла
        sb.Draw(diamond, headScreen + fwd * 4f, null, Surface(pitchBlack, 0.98f), angle, diamOrig, new Vector2((needleLen * 1.16f) / diamond.Width, (needleW * 1.52f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 4f, null, Emission(mainGlow, 0.96f), angle, diamOrig, new Vector2(needleLen / diamond.Width, needleW / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 6f, null, Emission(coreCol, 0.98f), angle, star.Size() * 0.5f, new Vector2((needleLen * 0.86f) / star.Width, (needleW * 0.38f) / star.Height), SpriteEffects.None, 0f);

        // Тонкий поперечный рунический блик на сердце кристалла (и 2.5D кольцо на 10-м крит-выстреле!)
        sb.Draw(star, guardAnchor, null, Emission(coreCol, isCrit10 ? 0.95f : 0.72f), angle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((isCrit10 ? 28f : 18f) / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
        if (isCrit10)
        {
            Vector2 s25 = new((34f * 0.34f) / shock.Width, 34f / shock.Height);
            sb.Draw(shock, guardAnchor, null, Emission(mainGlow, 0.90f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 2. ГЛАВНЫЙ ОККУЛЬТНЫЙ ПОРТАЛ РЕФРАКЦИИ НА КУРСОРЕ (ПКМ NULLWEAVER, 8 СЕК!)
    // =========================================================================

    public static void DrawNullweaverMainPortal(
        SpriteBatch sb,
        Vector2 portalWorld,
        float open01,
        float remainingRatio,
        float absorbPulse,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || open01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 centerScreen = portalWorld - Main.screenPosition;

        Color pitchBlack = new(5, 0, 10);
        Color deepViolet = new(96, 20, 186);
        Color electricViolet = new(176, 56, 255);
        Color crimsonRim = new(242, 26, 78);
        Color paleCore = new(255, 224, 248);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;

        float breath = 0.95f + 0.05f * MathF.Sin(time * 7.5f + seed);
        float radius = (68f + 16f * absorbPulse) * open01 * breath;

        // 1. Тёмная бездна + пространственный разлом AbyssWindow.fx + AccretionVortex.fx
        sb.Draw(bloom, centerScreen, null, Surface(pitchBlack, 0.92f * open01), 0f, bloom.Size() * 0.5f, (radius * 2.55f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, centerScreen, null, Emission(deepViolet, (0.52f + 0.35f * absorbPulse) * open01), 0f, bloom.Size() * 0.5f, (radius * 2.35f) / bloom.Width, SpriteEffects.None, 0f);

        DrawDimensionalTear(
            worldCenter: portalWorld,
            rotation: MathHelper.PiOver2 + MathF.Sin(time * 1.4f + seed) * 0.14f,
            lengthPx: radius * 2.55f,
            widthPx: radius * 1.55f,
            openProgress: open01,
            seed: seed,
            abyssColor: pitchBlack,
            nebulaColor: electricViolet,
            rimColor: Color.Lerp(electricViolet, crimsonRim, 0.45f + 0.55f * absorbPulse),
            intensity: (1.25f + 0.55f * absorbPulse) * open01,
            transformMatrix: view
        );

        DrawAccretionVortex(
            worldCenter: portalWorld,
            diameterPx: radius * 2.15f,
            intensity: (1.10f + 0.45f * absorbPulse) * open01,
            suctionSpeed: 2.2f + 2.4f * absorbPulse,
            darkColor: pitchBlack,
            primaryColor: electricViolet,
            coreColor: paleCore,
            transformMatrix: view
        );

        // 2. Два наклонных 3D-гироскопа DemonicRuneRing + терновый венец-таймер!
        Draw3DGyroscopeQuad(sb, DemonicRuneRing, portalWorld, radius * 1.18f, time * 2.6f + seed, 0.72f, 0.35f, 0.15f, electricViolet * (0.90f * open01), true, view, passes: 2);
        Draw3DGyroscopeQuad(sb, DemonicRuneRing, portalWorld, radius * 0.92f, -time * 3.8f - seed, -0.64f, 0.48f, -0.22f, crimsonRim * ((0.72f + 0.28f * absorbPulse) * open01), true, view, passes: 1);

        sb.Draw(hex, centerScreen, null, Emission(Color.Lerp(crimsonRim, electricViolet, remainingRatio), 0.78f * open01), -time * 1.2f, hex.Size() * 0.5f, (radius * 2.18f) / hex.Width, SpriteEffects.None, 0f);

        // 3. Вспышка поглощения каждой влетевшей ЛКМ-стрелы!
        if (absorbPulse > 0.04f)
        {
            float ringD = MathHelper.Lerp(radius * 0.7f, radius * 2.8f, 1f - absorbPulse);
            sb.Draw(shock, centerScreen, null, Emission(paleCore, 0.92f * absorbPulse), 0f, shock.Size() * 0.5f, ringD / shock.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(centerScreen, time * 2f, 1f - absorbPulse, radius * 2.4f, 14f, pitchBlack, crimsonRim, paleCore, absorbPulse, 0.78f);
        }
    }

    // =========================================================================
    // 3. МИРОВОЙ РЕНДЕР МИНИ-ПОРТАЛОВ У ВРАГОВ + КРИТ-ВЗРЫВОВ 10-ГО ВЫСТРЕЛА!
    // =========================================================================

    internal static void DrawAllNullweaverWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        Color pitchBlack = new(5, 0, 10);
        Color violet = new(176, 56, 255);
        Color crimson = new(245, 24, 68);
        Color paleCore = new(255, 224, 248);
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;

        for (int i = 0; i < MaxNullweaverVfx; i++)
        {
            ref readonly NullweaverTransientVfx v = ref _nullweaverVfxPool[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.25f);
            if (fade <= 0.01f) continue;

            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                // Мини-портал рядом с врагом, выстреливающий рефрактированную иглу!
                float open = MathHelper.SmoothStep(0f, 1f, Math.Clamp(p / 0.25f, 0f, 1f)) * fade;
                Color rimCol = v.IsCrit ? crimson : violet;
                DrawDimensionalTear(
                    worldCenter: v.WorldPos,
                    rotation: v.Angle + MathHelper.PiOver2,
                    lengthPx: v.RadiusPx * 2.4f * open,
                    widthPx: v.RadiusPx * 1.1f * open,
                    openProgress: open,
                    seed: v.Seed,
                    abyssColor: pitchBlack,
                    nebulaColor: rimCol,
                    rimColor: paleCore,
                    intensity: 1.35f * open,
                    transformMatrix: view
                );
                Vector2 s25 = new((v.RadiusPx * 0.72f) / shock.Width, (v.RadiusPx * 2.0f) / shock.Height);
                sb.Draw(shock, sc, null, Emission(rimCol, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.2f, 8.5f, pitchBlack, rimCol, paleCore, fade, 0.55f);
            }
            else if (v.Kind == 2)
            {
                // Взрыв 10-го КРИТ-выстрела (BurningShockwave + Чёрные языки пламени + RadialRays + 3D DemonicRuneRing!)
                float ease = 1f - MathF.Pow(1f - p, 2.35f);
                BurningShockwaveProfile wave = NullweaverCritBlastWave with { MaxRadiusPx = v.RadiusPx * 1.38f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.28f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.92f * ease, p, v.Seed, 8, pitchBlack, crimson, violet, fade);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(80f, v.RadiusPx * 2.1f, ease), time * 2.6f + v.Seed, pitchBlack, crimson, paleCore, 1.35f * fade, 1.65f, 0.14f, view);
                sb.Draw(hex, sc, null, Emission(violet, 0.88f * fade), -time * 2.5f + v.Seed, hex.Size() * 0.5f, (MathHelper.Lerp(40f, v.RadiusPx * 1.55f, ease)) / hex.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.85f, 20f, pitchBlack, crimson, paleCore, fade, 0.85f);
            }
            else if (v.Kind == 3)
            {
                // Схлопывание главного портала при закрытии (запускает 11с КД!)
                float inv = 1f - p;
                DrawUniverseCollapse(v.WorldPos, MathHelper.Lerp(210f, 32f, p), MathHelper.Lerp(0.25f, 0.95f, p), 0.85f, Color.White * fade, view);
                sb.Draw(shock, sc, null, Emission(violet, 0.90f * fade), 0f, shock.Size() * 0.5f, (v.RadiusPx * 2.2f * inv) / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, 0f, p, 220f, 14f, pitchBlack, crimson, paleCore, fade, 0.78f);
            }
            else if (v.Kind == 4)
            {
                // Скромный, но выразительный эффект выстрела на луке Nullweaver (2.5D кольцо + мини-крест!)
                float ease = 1f - MathF.Pow(1f - p, 2.2f);
                Color col = v.IsCrit ? crimson : violet;
                float d = MathHelper.Lerp(10f, v.RadiusPx * 2.1f, ease);
                Vector2 s25 = new((d * 0.36f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(col, 0.86f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.4f, v.IsCrit ? 8.5f : 5.5f, pitchBlack, col, paleCore, fade * 0.90f, 0.65f);
            }
        }

        sb.End();
    }
}

public sealed class NullweaverVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawNullweaverEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawNullweaverEffectsAfterProjectiles;
        EffectDrawing.ClearNullweaverVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearNullweaverVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateNullweaverVfx();

    private static void DrawNullweaverEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllNullweaverWorldVfx(Main.spriteBatch);
    }
}
