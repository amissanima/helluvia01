#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle HecatombShadowInkParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(2, 0, 5),
        MainColor = new Color(18, 4, 34),
        CoreColor = new Color(138, 28, 224),
        AlignToVelocity = false,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle HecatombCrimsonAshParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(6, 0, 8),
        MainColor = new Color(238, 18, 56),
        CoreColor = new Color(255, 220, 232),
        AlignToVelocity = false,
        AngularVelocity = 0.18f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    private static readonly BurningShockwaveProfile HecatombShadowBurstWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 212, 228),
        MidColor = new Color(235, 18, 56),
        TrailColor = new Color(10, 2, 18),
        StartRadiusPx = 18f,
        MaxRadiusPx = 220f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 108f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.86f,
        FlowSpeed = 4.8f,
        ExpandEasePower = 2.32f
    };

    private static bool _checkedHecatombFx;
    private static Effect? _hecatombFx;

    private static Effect? GetHecatombShadowEffect()
    {
        if (!_checkedHecatombFx)
        {
            _checkedHecatombFx = true;
            const string path = "helluvia01/Content/Effects/HecatombShadow";
            if (ModContent.FileExists(path + ".fxb"))
                _hecatombFx = GetShader(path);
            else if (ModContent.HasAsset(path))
                _hecatombFx = ModContent.Request<Effect>(path, AssetRequestMode.ImmediateLoad).Value;
        }
        return _hecatombFx is { IsDisposed: false } fx ? fx : null;
    }

    private static bool TryDrawHecatombShaderQuad(
        SpriteBatch sb,
        Vector2 screenCenter,
        float rotation,
        float widthPx,
        float heightPx,
        float mode,
        float opacity,
        float intensity,
        float seed,
        Matrix view,
        SpriteEffects fxFlip = SpriteEffects.None,
        float progress = 1.0f)
    {
        if (Main.dedServ || opacity <= 0.005f || widthPx < 4f || heightPx < 4f)
            return false;

        Effect? fx = GetHecatombShadowEffect();
        if (fx == null)
            return false;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float aspect = Math.Clamp(widthPx / MathF.Max(4f, heightPx), 0.08f, 12.0f);

        string techName = mode < 0.5f ? "Wall" : (mode < 1.5f ? "Spear" : (mode < 2.5f ? "Vortex" : "Mantle"));
        EffectTechnique? tech = fx.Techniques[techName];
        if (tech == null)
            return false;

        sb.End();
        fx.CurrentTechnique = tech;
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
        fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity, 0f, 1.5f));
        fx.Parameters["uSeed"]?.SetValue(seed);
        fx.Parameters["uAspect"]?.SetValue(aspect);
        fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress, 0f, 1f));

        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            fx,
            view
        );
        sb.Draw(
            pixel,
            screenCenter,
            null,
            Color.White,
            rotation,
            pixel.Size() * 0.5f,
            new Vector2(widthPx / pixel.Width, heightPx / pixel.Height),
            fxFlip,
            0f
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
        return true;
    }

    private struct HecatombTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = SpearMuzzle, 2 = SpearAccelSnap, 3 = SpearExplosion, 4 = CloneMuzzle, 5 = BoltHit, 6 = LegionUnleash
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxHecatombVfx = 96;
    private static readonly HecatombTransientVfx[] _hecatombVfx = new HecatombTransientVfx[MaxHecatombVfx];
    private static int _hecatombVfxCursor;

    public static void SpawnHecatombSpearMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _hecatombVfx[_hecatombVfxCursor] = new HecatombTransientVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 76f, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hecatombVfxCursor = (_hecatombVfxCursor + 1) % MaxHecatombVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 16, 10f, 34f, new Color(18, 4, 34), new Color(238, 18, 56), 0.90f, 8, 16, 1.20f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.0f);
        ParticleSystem.SpawnBurst(HecatombShadowInkParticle, muzzleWorld, 12, 3f, 12f, 0.85f, 1.55f);
        ParticleSystem.SpawnBurst(HecatombCrimsonAshParticle, muzzleWorld, 8, 3f, 13f, 0.65f, 1.25f);
    }

    public static void SpawnHecatombSpearSnap(Vector2 worldPos, float aimAngle)
    {
        if (Main.dedServ) return;
        _hecatombVfx[_hecatombVfxCursor] = new HecatombTransientVfx
        {
            Active = true, Kind = 2, WorldPos = worldPos, Angle = aimAngle,
            RadiusPx = 112f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hecatombVfxCursor = (_hecatombVfxCursor + 1) % MaxHecatombVfx;

        float back = aimAngle + MathHelper.Pi;
        SpawnParallaxNeedleWave(worldPos, 22, 14f, 44f, new Color(238, 18, 56), Color.White, 0.90f, 9, 18, 1.40f, coneAngle: back, coneSpread: 0.95f);
        SpawnParallaxNeedleWave(worldPos, 18, 12f, 38f, new Color(8, 2, 16), new Color(156, 36, 240), 0.90f, 9, 18, 1.32f, coneAngle: back, coneSpread: 1.15f);
    }

    public static void SpawnHecatombSpearExplosion(Vector2 epicenterWorld, float impactAngle, float radiusPx)
    {
        if (Main.dedServ) return;
        _hecatombVfx[_hecatombVfxCursor] = new HecatombTransientVfx
        {
            Active = true, Kind = 3, WorldPos = epicenterWorld, Angle = impactAngle,
            RadiusPx = radiusPx, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hecatombVfxCursor = (_hecatombVfxCursor + 1) % MaxHecatombVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 28, 12f, 44f, new Color(10, 2, 18), new Color(238, 18, 56), 0.90f, 10, 22, 1.48f);
        SpawnParallaxNeedleWave(epicenterWorld, 18, 10f, 38f, new Color(148, 32, 236), Color.White, 0.90f, 9, 19, 1.32f);
        ParticleSystem.SpawnBurst(HecatombShadowInkParticle, epicenterWorld, 24, 4f, 18f, 1.0f, 2.1f);
        ParticleSystem.SpawnBurst(HecatombCrimsonAshParticle, epicenterWorld, 16, 4f, 16f, 0.85f, 1.75f);
    }

    public static void SpawnHecatombCloneMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _hecatombVfx[_hecatombVfxCursor] = new HecatombTransientVfx
        {
            Active = true, Kind = 4, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 46f, Age = 0, MaxAge = 10, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hecatombVfxCursor = (_hecatombVfxCursor + 1) % MaxHecatombVfx;
    }

    public static void SpawnHecatombBoltHit(Vector2 hitWorld, float angle)
    {
        if (Main.dedServ) return;
        _hecatombVfx[_hecatombVfxCursor] = new HecatombTransientVfx
        {
            Active = true, Kind = 5, WorldPos = hitWorld, Angle = angle,
            RadiusPx = 68f, Age = 0, MaxAge = 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hecatombVfxCursor = (_hecatombVfxCursor + 1) % MaxHecatombVfx;
        SpawnParallaxNeedleWave(hitWorld, 8, 8f, 24f, new Color(238, 18, 56), new Color(10, 2, 18), 0.89f, 6, 12, 0.95f);
    }

    public static void SpawnHecatombCloneEmerge(Vector2 cloneWorld, int facing)
    {
        if (Main.dedServ) return;
        float fwdAng = facing > 0 ? 0f : MathHelper.Pi;
        _hecatombVfx[_hecatombVfxCursor] = new HecatombTransientVfx
        {
            Active = true, Kind = 4, WorldPos = cloneWorld, Angle = fwdAng,
            RadiusPx = 86f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hecatombVfxCursor = (_hecatombVfxCursor + 1) % MaxHecatombVfx;

        SpawnParallaxNeedleWave(cloneWorld, 10, 10f, 34f, new Color(10, 2, 18), new Color(242, 18, 56), 0.90f, 7, 15, 1.20f, coneAngle: fwdAng, coneSpread: 0.95f);
        ParticleSystem.SpawnBurst(HecatombShadowInkParticle, cloneWorld, 8, 3f, 14f, 0.90f, 1.75f);
    }

    public static void SpawnHecatombLegionUnleash(Vector2 wallCenterWorld, int facing)
    {
        if (Main.dedServ) return;
        float fwdAng = facing > 0 ? 0f : MathHelper.Pi;
        float spanH = MathF.Max(Main.screenHeight, 1000f);

        // Тройной прорыв по всей высоте стены (верх, центр, низ) для мощного разрыва экрана!
        for (int k = -1; k <= 1; k++)
        {
            Vector2 pt = wallCenterWorld + new Vector2(0f, k * spanH * 0.34f);
            _hecatombVfx[_hecatombVfxCursor] = new HecatombTransientVfx
            {
                Active = true, Kind = 6, WorldPos = pt, Angle = fwdAng,
                RadiusPx = k == 0 ? 440f : 310f, Age = 0, MaxAge = k == 0 ? 36 : 30, Seed = Main.rand.NextFloat(1f, 999f)
            };
            _hecatombVfxCursor = (_hecatombVfxCursor + 1) % MaxHecatombVfx;

            SpawnParallaxNeedleWave(pt, k == 0 ? 36 : 22, 16f, 64f, new Color(8, 2, 16), new Color(242, 18, 56), 0.91f, 12, 26, 1.95f, coneAngle: fwdAng, coneSpread: 1.25f);
            ParticleSystem.SpawnBurst(HecatombShadowInkParticle, pt, k == 0 ? 28 : 16, 5f, 24f, 1.25f, 2.6f);
            ParticleSystem.SpawnBurst(HecatombCrimsonAshParticle, pt, k == 0 ? 18 : 10, 5f, 20f, 1.0f, 2.0f);
        }
    }

    internal static void ClearHecatombVfx() => Array.Clear(_hecatombVfx, 0, _hecatombVfx.Length);

    internal static void UpdateHecatombVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxHecatombVfx; i++)
        {
            if (!_hecatombVfx[i].Active) continue;
            _hecatombVfx[i].Age++;
            if (_hecatombVfx[i].Age >= _hecatombVfx[i].MaxAge)
                _hecatombVfx[i].Active = false;
        }
    }

    /// <summary>
    /// Рисует мощное ускоряющееся тёмное крест-копьё (ЛКМ Hecatomb) с кастомным шейдером плавающей тени (Mode 1).
    /// </summary>
    public static void DrawHecatombCrossSpear(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float speed01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(4, 1, 8);
        Color voidViolet = new(134, 26, 218);
        Color crimson = new(242, 18, 56);
        Color hotCore = new(255, 228, 236);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: MathHelper.Lerp(15f, 24f, speed01),
                darkOutlineColor: pitchBlack,
                primaryGlowColor: Color.Lerp(voidViolet, crimson, speed01),
                coreGlowColor: hotCore,
                opacity: 0.94f,
                darkAlpha: 0.92f,
                widthTaperPower: 1.38f,
                alphaFadePower: 1.55f,
                coreWidthRatio: 0.30f,
                headOverlapPx: 6f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);

        // 1. Плотная плавающая тень вокруг копья (HecatombShadow.fx Mode 1!)
        float shaderLen = MathHelper.Lerp(74f, 114f, speed01);
        float shaderWid = MathHelper.Lerp(46f, 58f, speed01);
        TryDrawHecatombShaderQuad(
            sb, sc - fwd * 8f, angle, shaderLen, shaderWid,
            mode: 1f, opacity: 0.95f, intensity: speed01, seed: seed, view: view
        );

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D shock = SoftShockwaveRing;

        // 2. Тёмная подложка поглощения света + острый готический крест-копьё
        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.85f), 0f, bloom.Size() * 0.5f, 62f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(crimson, 0.45f + 0.35f * speed01), 0f, bloom.Size() * 0.5f, (48f + 16f * speed01) / bloom.Width, SpriteEffects.None, 0f);

        float spearLen = MathHelper.Lerp(54f, 68f, speed01);
        float spearW = MathHelper.Lerp(13f, 15f, speed01);
        float guardLen = 34f;
        Vector2 guardCenter = sc - fwd * 8f;

        // Чёрный силуэт креста + раскалённая багрово-фиолетовая кромка
        sb.Draw(diamond, sc + fwd * 4f, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2((spearLen + 8f) / diamond.Width, (spearW + 5f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, guardCenter, null, Surface(pitchBlack, 0.98f), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((guardLen + 8f) / diamond.Width, 12.5f / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc + fwd * 4f, null, Emission(crimson, 0.95f), angle, diamond.Size() * 0.5f, new Vector2(spearLen / diamond.Width, (spearW * 0.62f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, guardCenter, null, Emission(Color.Lerp(voidViolet, crimson, 0.65f), 0.94f), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(guardLen / diamond.Width, 6.8f / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(star, sc + fwd * 6f, null, Emission(hotCore, 0.98f), angle, star.Size() * 0.5f, new Vector2((spearLen * 0.78f) / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, guardCenter, null, Emission(hotCore, 0.92f), angle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((guardLen * 0.74f) / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);

        // При гиперзвуковом разгоне — 2.5D-кольцо сжатия тьмы
        if (speed01 > 0.35f)
        {
            float d = 42f * speed01;
            Vector2 s25 = new((d * 0.30f) / shock.Width, d / shock.Height);
            sb.Draw(shock, guardCenter - fwd * 6f, null, Emission(crimson, 0.86f * speed01), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }
    }

    public static void DrawHecatombSpearFragment(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float lifeFade,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeFade <= 0.01f) return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(4, 1, 8);
        Color voidViolet = new(138, 28, 224);
        Color crimson = new(242, 18, 56);
        Color hotCore = new(255, 224, 232);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: 11f,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: crimson,
                coreGlowColor: hotCore,
                opacity: 0.88f * lifeFade,
                darkAlpha: 0.88f,
                widthTaperPower: 1.42f,
                alphaFadePower: 1.60f,
                coreWidthRatio: 0.28f,
                headOverlapPx: 4f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        Vector2 guard = sc - fwd * 5f;
        sb.Draw(diamond, sc + fwd * 2f, null, Surface(pitchBlack, 0.96f * lifeFade), angle, diamond.Size() * 0.5f, new Vector2(36f / diamond.Width, 9.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, guard, null, Surface(pitchBlack, 0.96f * lifeFade), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(20f / diamond.Width, 7.5f / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc + fwd * 2f, null, Emission(crimson, 0.94f * lifeFade), angle, diamond.Size() * 0.5f, new Vector2(30f / diamond.Width, 5.2f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, guard, null, Emission(voidViolet, 0.90f * lifeFade), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(16f / diamond.Width, 4.0f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 3f, null, Emission(hotCore, 0.96f * lifeFade), angle, star.Size() * 0.5f, new Vector2(24f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawHecatombLegionBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(4, 1, 8);
        Color voidViolet = new(134, 24, 220);
        Color crimson = new(242, 18, 56);
        Color hotCore = new(255, 224, 232);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: 13.5f,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: crimson,
                coreGlowColor: hotCore,
                opacity: 0.90f,
                darkAlpha: 0.92f,
                widthTaperPower: 1.40f,
                alphaFadePower: 1.62f,
                coreWidthRatio: 0.30f,
                headOverlapPx: 5f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        Vector2 guard = sc - fwd * 6f;
        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.72f), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(44f / diamond.Width, 11.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, guard, null, Surface(pitchBlack, 0.98f), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(24f / diamond.Width, 8.2f / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, sc + fwd * 3f, null, Emission(crimson, 0.95f), angle, diamond.Size() * 0.5f, new Vector2(38f / diamond.Width, 6.2f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, guard, null, Emission(voidViolet, 0.92f), angle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(20f / diamond.Width, 4.4f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 4f, null, Emission(hotCore, 0.96f), angle, star.Size() * 0.5f, new Vector2(30f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует кинематографичную 1.5с зарядку ПКМ «ТЁМНЫЙ ЛЕГИОН»:
    /// - За спиной игрока пространство буквально РАЗРЫВАЕТСЯ вертикальной багрово-чёрной трещиной от центра к краям экрана (uProgress 0 -> 0.72);
    /// - Вдоль разлома вспыхивают 3 вращающиеся 3D-печати бездны и вертикальные молнии;
    /// - Вокруг самого игрока закручивается плотный вихрь жидкой тени.
    /// </summary>
    public static void DrawHecatombLegionChargeVfx(
        SpriteBatch sb,
        Vector2 playerWorld,
        Vector2 wallCenterWorld,
        int facing,
        float charge01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f) return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.2f);
        Vector2 pSc = playerWorld - Main.screenPosition;
        Vector2 wSc = wallCenterWorld - Main.screenPosition;

        Color pitchBlack = new(4, 1, 8);
        Color voidViolet = new(134, 26, 218);
        Color crimson = new(242, 18, 56);
        Color hotCore = new(255, 224, 236);

        // 1. ПРОСТРАНСТВЕННЫЙ РАЗЛОМ ПОЛНОГО РАЗМЕРА — рвётся от центра вверх и вниз по uProgress (никакого растяжения прямоугольника!)
        float fullH = MathF.Max(Main.screenHeight + 380f, 1380f);
        float fullW = 540f;
        float riftProg = MathHelper.Lerp(0.06f, 0.74f, t);
        SpriteEffects flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        if (!TryDrawHecatombShaderQuad(sb, wSc, 0f, fullW, fullH, mode: 0f, opacity: Math.Clamp(t * 2.4f, 0f, 0.96f), intensity: 0.75f + 0.55f * t, seed: seed, view: view, fxFlip: flip, progress: riftProg))
        {
            Texture2D bloom = SoftBloomCircle;
            sb.Draw(bloom, wSc, null, Surface(pitchBlack, 0.75f * t), 0f, bloom.Size() * 0.5f, new Vector2(180f / bloom.Width, (fullH * ease) / bloom.Height), SpriteEffects.None, 0f);
        }

        // 2. Вертикальный разряд-трещина по линии разрыва + 3D-печати бездны на разломе!
        float tearHalfH = (fullH * 0.44f) * MathHelper.SmoothStep(0f, 1f, Math.Clamp(riftProg / 0.68f, 0f, 1f));
        float snap = MathF.Floor(time * 24f);
        Vector2 tearTop = wSc + new Vector2(0f, -tearHalfH);
        Vector2 tearBot = wSc + new Vector2(0f, tearHalfH);
        DrawUltraHDLightning(sb, tearTop, tearBot, snap * 8.1f + seed, (2.4f + 2.6f * t), 22f + 18f * t, 0.88f * Math.Clamp(t * 2f, 0f, 1f), pitchBlack, crimson, hotCore, spawnBranches: t > 0.45f);

        // 3D-печати бездны вдоль разлома (центр, верх, низ)
        if (t > 0.25f)
        {
            float sealT = Math.Clamp((t - 0.25f) / 0.75f, 0f, 1f);
            float fwdAng = facing > 0 ? 0f : MathHelper.Pi;
            for (int k = -1; k <= 1; k++)
            {
                Vector2 sealWorld = wallCenterWorld + new Vector2(0f, k * tearHalfH * 0.72f);
                float sealR = (k == 0 ? 74f : 52f) * sealT;
                Draw3DGyroscopeQuad(sb, k == 0 ? DemonicRuneRing : CursedHexSeal, sealWorld, sealR, (k == 0 ? 1f : -1f) * time * 4.8f + seed + k * 5f, 0.34f, 1.15f, fwdAng, Color.Lerp(voidViolet, crimson, sealT) * (0.88f * sealT), true, view, passes: k == 0 ? 2 : 1);
            }
        }

        // Критическая вспышка-линия в последние 15% зарядки прямо перед прорывом Легиона!
        if (t > 0.82f)
        {
            float fin = (t - 0.82f) / 0.18f;
            Texture2D rib = SoftBeamRibbon;
            sb.Draw(rib, tearTop, null, Emission(crimson, 0.75f * fin), MathHelper.PiOver2, new Vector2(0f, rib.Height * 0.5f), new Vector2((tearHalfH * 2f) / rib.Width, (34f * fin) / rib.Height), SpriteEffects.None, 0f);
            sb.Draw(rib, tearTop, null, Emission(hotCore, 0.92f * fin), MathHelper.PiOver2, new Vector2(0f, rib.Height * 0.5f), new Vector2((tearHalfH * 2f) / rib.Width, (10f * fin) / rib.Height), SpriteEffects.None, 0f);
        }

        // 3. Плотнейший вихрь плавающей тени вокруг самого игрока (Mode 2!)
        float vortexD = MathHelper.Lerp(88f, 248f, ease);
        TryDrawHecatombShaderQuad(sb, pSc, 0f, vortexD, vortexD, mode: 2f, opacity: 0.90f * t, intensity: t, seed: seed + 13.7f, view: view);

        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        float ringD = MathHelper.Lerp(170f, 44f, ease);
        sb.Draw(shock, pSc, null, Emission(crimson, 0.85f * t), time * 2.6f, shock.Size() * 0.5f, ringD / shock.Width, SpriteEffects.None, 0f);

        // 4. Полоска зарядки под персонажем
        Vector2 barPos = pSc + new Vector2(-28f, 38f);
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        sb.Draw(ribbon, barPos - new Vector2(2f, 0f), null, Surface(pitchBlack, 0.92f), 0f, ribOrig, new Vector2(60f / ribbon.Width, 7.5f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(Color.Lerp(voidViolet, crimson, t), 0.98f), 0f, ribOrig, new Vector2((56f * t) / ribbon.Width, 3.6f / ribbon.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует гигантскую бесшовную стену плавающей тени во всю высоту экрана (HecatombShadow.fx Wall + uProgress):
    /// - Широкий бесшовный квад с мягким затуханием всех краёв (0 рваных границ!);
    /// - При открытии (eruptionPulse) выбрасывает мощную волну плавающей тьмы вперёд!
    /// - При закрытии эффектно схлопывается обратно в тонкий пространственный разрез.
    /// </summary>
    public static void DrawHecatombShadowWall(
        SpriteBatch sb,
        Vector2 wallCenterWorld,
        float wallHeightPx,
        int facing,
        float wallProgress01,
        float eruptionPulse01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || wallProgress01 <= 0.01f) return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 sc = wallCenterWorld - Main.screenPosition;
        SpriteEffects flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        Color pitchBlack = new(3, 0, 6);
        Color voidViolet = new(134, 24, 222);
        Color crimson = new(242, 18, 56);
        Color hotCore = new(255, 224, 236);

        float quadH = wallHeightPx + 300f;
        float opacity = Math.Clamp(wallProgress01 * 2.2f, 0f, 1f);
        float intensity = 0.95f + 0.55f * eruptionPulse01;

        // 1. Основной широкий бесшовный занавес плавающей тени (580px ширины — огромный запас для мягких перьев дыма!)
        bool drewShader = TryDrawHecatombShaderQuad(
            sb, sc - new Vector2(facing * 18f, 0f), 0f, 580f + 120f * eruptionPulse01, quadH,
            mode: 0f, opacity: 0.97f * opacity, intensity: intensity, seed: seed, view: view, fxFlip: flip, progress: wallProgress01
        );

        // 2. Второй смещённый передний поток кипящей тени (создаёт объёмный параллакс плавающей бездны!)
        if (drewShader)
        {
            TryDrawHecatombShaderQuad(
                sb, sc + new Vector2(facing * (34f + 46f * eruptionPulse01), 0f), 0f, 420f + 90f * eruptionPulse01, quadH * 0.96f,
                mode: 0f, opacity: 0.78f * opacity, intensity: 1.18f + 0.30f * eruptionPulse01, seed: seed + 41.9f, view: view, fxFlip: flip, progress: wallProgress01
            );
        }
        else
        {
            Texture2D bloom = SoftBloomCircle;
            sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.90f * opacity), 0f, bloom.Size() * 0.5f, new Vector2(360f / bloom.Width, quadH / bloom.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(voidViolet, 0.45f * opacity), 0f, bloom.Size() * 0.5f, new Vector2(220f / bloom.Width, wallHeightPx / bloom.Height), SpriteEffects.None, 0f);
        }

        // 3. В момент прорыва (eruptionPulse01) — ослепительный разрез пространства по всей высоте экрана + 3D-печати!
        if (eruptionPulse01 > 0.02f)
        {
            float fwdAng = facing > 0 ? 0f : MathHelper.Pi;
            Texture2D rib = SoftBeamRibbon;
            float slashH = wallHeightPx * 1.10f;
            Vector2 topSc = sc + new Vector2(facing * 24f * (1f - eruptionPulse01), -slashH * 0.5f);
            sb.Draw(rib, topSc, null, Emission(crimson, 0.78f * eruptionPulse01), MathHelper.PiOver2, new Vector2(0f, rib.Height * 0.5f), new Vector2(slashH / rib.Width, (76f * eruptionPulse01) / rib.Height), SpriteEffects.None, 0f);
            sb.Draw(rib, topSc, null, Emission(hotCore, 0.92f * eruptionPulse01), MathHelper.PiOver2, new Vector2(0f, rib.Height * 0.5f), new Vector2(slashH / rib.Width, (22f * eruptionPulse01) / rib.Height), SpriteEffects.None, 0f);

            for (int k = -1; k <= 1; k++)
            {
                Vector2 sWorld = wallCenterWorld + new Vector2(facing * 18f, k * wallHeightPx * 0.34f);
                Draw3DGyroscopeQuad(sb, DemonicRuneRing, sWorld, MathHelper.Lerp(155f, 70f, eruptionPulse01), time * 6.5f + seed + k * 7f, 0.32f, 1.15f, fwdAng, crimson * (0.95f * eruptionPulse01), true, view, passes: 2);
            }
        }

        // 4. Живые трещины багрово-фиолетовой молнии вдоль оси разлома
        float snap = MathF.Floor(time * 20f);
        float boltHalfH = wallHeightPx * 0.48f * MathHelper.SmoothStep(0f, 1f, wallProgress01);
        Vector2 topPt = sc + new Vector2(facing * 8f, -boltHalfH);
        Vector2 botPt = sc + new Vector2(facing * 8f, boltHalfH);
        DrawUltraHDLightning(sb, topPt, botPt, snap * 7.3f + seed, (2.6f + 2.2f * eruptionPulse01) * opacity, 28f, (0.62f + 0.34f * eruptionPulse01) * opacity, pitchBlack, crimson, hotCore, spawnBranches: true);
    }

    public static void DrawHecatombCloneShadowMantle(
        SpriteBatch sb,
        Vector2 cloneWorld,
        float alpha,
        float firePulse,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || alpha <= 0.01f) return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = cloneWorld - Main.screenPosition;

        if (!TryDrawHecatombShaderQuad(sb, sc, 0f, 94f + 22f * firePulse, 134f + 24f * firePulse, mode: 3f, opacity: 0.94f * alpha, intensity: 0.55f + 0.65f * firePulse, seed: seed, view: view))
        {
            Texture2D bloom = SoftBloomCircle;
            sb.Draw(bloom, sc, null, Surface(new Color(4, 1, 8), 0.88f * alpha), 0f, bloom.Size() * 0.5f, new Vector2(78f / bloom.Width, 112f / bloom.Height), SpriteEffects.None, 0f);
        }
    }

    internal static void DrawAllHecatombWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

        bool any = false;
        for (int i = 0; i < MaxHecatombVfx; i++)
            if (_hecatombVfx[i].Active) { any = true; break; }
        if (!any) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);

        Color pitchBlack = new(4, 1, 8);
        Color voidViolet = new(138, 28, 224);
        Color crimson = new(242, 18, 56);
        Color hotCore = new(255, 224, 232);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxHecatombVfx; i++)
        {
            ref readonly HecatombTransientVfx v = ref _hecatombVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(20f, v.RadiusPx * 1.9f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Surface(pitchBlack, 0.85f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.15f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(crimson, 0.94f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.8f, 12f, pitchBlack, crimson, hotCore, fade, 0.82f);
            }
            else if (v.Kind == 2)
            {
                // Гиперзвуковой срыв ускорения копья — двойное 2.5D-кольцо тьмы и крови!
                float d = MathHelper.Lerp(26f, v.RadiusPx * 2.2f, ease);
                Vector2 s25 = new((d * 0.28f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Surface(pitchBlack, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.18f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(crimson, 0.98f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sc - v.Angle.ToRotationVector2() * (26f * ease), null, Emission(voidViolet, 0.86f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.72f, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.1f, 15f, pitchBlack, crimson, hotCore, fade, 0.85f);
            }
            else if (v.Kind == 3)
            {
                // Взрыв тёмного крест-копья: кипящий шейдер плавающей тени (Mode 2) + волна!
                float vortexD = MathHelper.Lerp(v.RadiusPx * 0.75f, v.RadiusPx * 2.45f, ease);
                TryDrawHecatombShaderQuad(sb, sc, 0f, vortexD, vortexD, mode: 2f, opacity: 0.95f * fade, intensity: 1.0f - p * 0.4f, seed: v.Seed, view: view);

                BurningShockwaveProfile w = HecatombShadowBurstWave with { MaxRadiusPx = v.RadiusPx * 1.38f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.28f, transformMatrix: view);

                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.15f, 20f, pitchBlack, crimson, hotCore, fade, 0.90f);
            }
            else if (v.Kind == 4)
            {
                float d = MathHelper.Lerp(16f, v.RadiusPx * 1.55f, ease);
                Vector2 s25 = new((d * 0.32f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Surface(pitchBlack, 0.82f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.14f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(crimson, 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                if (v.RadiusPx > 60f)
                    DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.85f, 12f, pitchBlack, crimson, hotCore, fade, 0.84f);
            }
            else if (v.Kind == 5)
            {
                sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.78f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 0.9f) / bloom.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.45f, 9f, pitchBlack, crimson, hotCore, fade, 0.75f);
            }
            else if (v.Kind == 6)
            {
                // Катаклизмический прорыв Тёмного Легиона: горящая теневая ударная волна + 2.5D-кольца + разлом бездны!
                BurningShockwaveProfile w = HecatombShadowBurstWave with { MaxRadiusPx = v.RadiusPx * 0.85f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.35f, transformMatrix: view);

                float d = MathHelper.Lerp(64f, v.RadiusPx * 2.35f, ease);
                Vector2 s25 = new((d * 0.30f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Surface(pitchBlack, 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.16f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(crimson, 0.98f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sc + v.Angle.ToRotationVector2() * (115f * ease), null, Emission(voidViolet, 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.80f, SpriteEffects.None, 0f);
                DrawSeraphicRiftSlash(sc, MathHelper.PiOver2, p, MathHelper.Lerp(140f, v.RadiusPx * 1.9f, ease), MathHelper.Lerp(46f, 8f, p), pitchBlack, crimson, voidViolet, hotCore, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.85f, 22f, pitchBlack, crimson, hotCore, fade, 0.92f);
            }
        }

        sb.End();
    }
}

public sealed class HecatombVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawHecatombAfterProjectiles;

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawHecatombAfterProjectiles;
        EffectDrawing.ClearHecatombVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearHecatombVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateHecatombVfx();

    private static void DrawHecatombAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllHecatombWorldVfx(Main.spriteBatch);
    }
}
