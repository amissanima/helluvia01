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
    public static readonly ParticleSystemStyle AetherionAzureParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(6, 20, 62),
        MainColor = new Color(48, 188, 255),
        CoreColor = new Color(236, 252, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle AetherionWhiteSparkParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 32, 88),
        MainColor = new Color(116, 242, 255),
        CoreColor = Color.White,
        Lifetime = 18,
        Drag = 0.91f,
        StretchBySpeed = 6.0f
    };

    private static bool _checkedAetherionFx;
    private static Effect? _aetherionFx;

    private static Effect? GetAetherionEnergyBowEffect()
    {
        if (!_checkedAetherionFx)
        {
            _checkedAetherionFx = true;
            const string path = "helluvia01/Content/Effects/AetherionEnergyBow";
            if (ModContent.FileExists(path + ".fxb"))
                _aetherionFx = GetShader(path);
            else if (ModContent.HasAsset(path))
                _aetherionFx = ModContent.Request<Effect>(path, AssetRequestMode.ImmediateLoad).Value;
        }
        return _aetherionFx is { IsDisposed: false } fx ? fx : null;
    }

    private struct AetherionTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = BowRelease, 2 = DirectionalBlowbackBlast, 3 = CrossManifest
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public float ForwardLenPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxAetherVfx = 40;
    private static readonly AetherionTransientVfx[] _aetherVfx = new AetherionTransientVfx[MaxAetherVfx];
    private static int _aetherVfxCursor;

    public static void SpawnAetherionBowRelease(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _aetherVfx[_aetherVfxCursor] = new AetherionTransientVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 128f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _aetherVfxCursor = (_aetherVfxCursor + 1) % MaxAetherVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 26, 14f, 48f, new Color(48, 198, 255), Color.White, 0.90f, 10, 20, 1.50f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.05f);
        ParticleSystem.SpawnBurst(AetherionAzureParticle, muzzleWorld, 16, 4f, 16f, 0.85f, 1.65f);
    }

    /// <summary>
    /// Взрыв с визуальным уходом НАЗАД ОТ МЕСТА ВЗРЫВА:
    /// энергия пробивает копьём вперёд (+angle), а вся ударная волна, кольца, иглы и шлейфы сносятся НАЗАД (angle + Pi)!
    /// </summary>
    public static void SpawnAetherionDirectionalBlowbackBlast(Vector2 epicenterWorld, float impactAngle, float radiusPx, float forwardLenPx)
    {
        if (Main.dedServ) return;
        _aetherVfx[_aetherVfxCursor] = new AetherionTransientVfx
        {
            Active = true, Kind = 2, WorldPos = epicenterWorld, Angle = impactAngle,
            RadiusPx = radiusPx, ForwardLenPx = forwardLenPx, Age = 0, MaxAge = 34, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _aetherVfxCursor = (_aetherVfxCursor + 1) % MaxAetherVfx;

        float backAngle = impactAngle + MathHelper.Pi;
        // 64 высокоскоростных игл и осколков сносит МОЩНОЙ ВОЛНОЙ СТРОГО НАЗАД от места взрыва!
        SpawnParallaxNeedleWave(epicenterWorld, 42, 18f, 68f, new Color(42, 186, 255), Color.White, 0.91f, 12, 26, 2.05f, coneAngle: backAngle, coneSpread: 1.48f);
        SpawnParallaxNeedleWave(epicenterWorld, 24, 16f, 56f, new Color(18, 92, 245), new Color(128, 246, 255), 0.91f, 12, 24, 1.85f, coneAngle: backAngle, coneSpread: 0.82f);
        // Узкий пучок вперёд (направленная энергия удара!)
        SpawnParallaxNeedleWave(epicenterWorld, 16, 20f, 58f, new Color(118, 244, 255), Color.White, 0.90f, 10, 18, 1.65f, coneAngle: impactAngle, coneSpread: 0.34f);

        Vector2 backDir = backAngle.ToRotationVector2();
        for (int k = 0; k < 28; k++)
        {
            float spread = Main.rand.NextFloat(-0.85f, 0.85f);
            Vector2 vel = backDir.RotatedBy(spread) * Main.rand.NextFloat(9f, 26f);
            ParticleSystem.Spawn(
                k % 3 == 0 ? AetherionWhiteSparkParticle : AetherionAzureParticle,
                epicenterWorld + Main.rand.NextVector2Circular(24f, 24f),
                vel,
                scaleMult: Main.rand.NextFloat(0.95f, 2.05f),
                lifetimeOverride: Main.rand.Next(16, 28)
            );
        }
    }

    public static void SpawnAetherionCrossManifest(Vector2 centerWorld, float auraRadiusPx)
    {
        if (Main.dedServ) return;
        _aetherVfx[_aetherVfxCursor] = new AetherionTransientVfx
        {
            Active = true, Kind = 3, WorldPos = centerWorld, Angle = 0f,
            RadiusPx = auraRadiusPx, Age = 0, MaxAge = 26, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _aetherVfxCursor = (_aetherVfxCursor + 1) % MaxAetherVfx;

        SpawnParallaxNeedleWave(centerWorld, 28, 12f, 40f, new Color(48, 188, 255), Color.White, 0.90f, 10, 22, 1.45f);
        ParticleSystem.SpawnBurst(AetherionAzureParticle, centerWorld, 20, 4f, 16f, 0.90f, 1.80f);
    }

    internal static void ClearAetherionVfx() => Array.Clear(_aetherVfx, 0, _aetherVfx.Length);

    internal static void UpdateAetherionVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxAetherVfx; i++)
        {
            if (!_aetherVfx[i].Active) continue;
            _aetherVfx[i].Age++;
            if (_aetherVfx[i].Age >= _aetherVfx[i].MaxAge)
                _aetherVfx[i].Active = false;
        }
    }

    /// <summary>
    /// Рисует процедурный нестабильный дрожащий энергетический лук Aetherion (кастомный HLSL-шейдер Mode 0 + дуговые разряды)!
    /// </summary>
    public static void DrawAetherionProceduralBow(
        SpriteBatch sb,
        Vector2 bowCenterWorld,
        float aimAngle,
        float summon01,
        float draw01,
        bool isAfterRelease,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || summon01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = bowCenterWorld - Main.screenPosition;
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);

        Color deepBlue = new(14, 62, 198);
        Color azure = new(48, 192, 255);
        Color brightCyan = new(122, 246, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;

        const float quadW = 216f;
        const float quadH = 236f;
        float halfW = quadW * 0.5f;
        float halfH = quadH * 0.5f;
        Vector2 bellyPt = sc + fwd * (0.44f * halfW);
        Vector2 arrowTipPt = sc + fwd * (MathHelper.Lerp(0.50f, 0.82f, draw01) * halfW);

        // 1. Деликатная глубокая синяя аура позади лука (не забивает чёткий изогнутый силуэт лука!)
        float haloD = MathHelper.Lerp(82f, 168f, summon01);
        sb.Draw(bloom, bellyPt, null, Emission(deepBlue, 0.28f * summon01), 0f, bloom.Size() * 0.5f, (haloD * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, arrowTipPt, null, Emission(azure, 0.34f * draw01 * summon01), 0f, bloom.Size() * 0.5f, (56f + 24f * draw01) / bloom.Width, SpriteEffects.None, 0f);

        if (!isAfterRelease && draw01 > 0.04f)
        {
            float ringD = MathHelper.Lerp(88f, 22f, draw01);
            Vector2 s25 = new((ringD * 0.32f) / shock.Width, ringD / shock.Height);
            sb.Draw(shock, arrowTipPt, null, Emission(brightCyan, 0.78f * draw01), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

            // Тонкая лазерная линия прицела от наконечника энергетической стрелы
            float teleLen = MathHelper.Lerp(140f, 540f, draw01);
            sb.Draw(ribbon, arrowTipPt, null, Emission(azure, 0.22f + 0.32f * draw01), aimAngle, new Vector2(0f, ribbon.Height * 0.5f), new Vector2(teleLen / ribbon.Width, MathHelper.Lerp(3.8f, 1.5f, draw01) / ribbon.Height), SpriteEffects.None, 0f);
        }

        // 2. КАСТОМНЫЙ ШЕЙДЕР ПРОЦЕДУРНОГО ДРОЖАЩЕГО ЭНЕРГЕТИЧЕСКОГО ЛУКА (настоящая глубокая дуга!)
        Effect? fx = GetAetherionEnergyBowEffect();
        if (fx != null)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.End();
            fx.CurrentTechnique = fx.Techniques["AetherionEnergyBow"];
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(summon01);
            fx.Parameters["uDraw"]?.SetValue(draw01);
            fx.Parameters["uSummon"]?.SetValue(summon01);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uMode"]?.SetValue(0f);

            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, fx, view);
            sb.Draw(pixel, sc, null, Color.White, aimAngle, pixel.Size() * 0.5f, new Vector2(quadW / pixel.Width, quadH / pixel.Height), SpriteEffects.None, 0f);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);
        }
        else
        {
            // Фоллбэк до компиляции .fxb: глубокая изогнутая дуга настоящего лука
            float limbH = MathHelper.Lerp(0.40f, 0.86f, summon01) * halfH;
            float tipX = (-0.30f - 0.14f * draw01) * halfW;
            Vector2 topTip = sc + fwd * tipX - perp * limbH;
            Vector2 botTip = sc + fwd * tipX + perp * limbH;
            Vector2 midTop = sc + fwd * (0.20f * halfW) - perp * (limbH * 0.55f);
            Vector2 midBot = sc + fwd * (0.20f * halfW) + perp * (limbH * 0.55f);
            Vector2 nock = sc + fwd * (MathHelper.Lerp(tipX - 4f, -0.78f * halfW, draw01));
            float snap = MathF.Floor(time * 32f);
            DrawPureWhiteStormLightning(sb, topTip, midTop, 4, 5f, 3.2f * summon01, azure, snap + seed, false, summon01);
            DrawPureWhiteStormLightning(sb, midTop, bellyPt, 4, 5f, 3.6f * summon01, brightCyan, snap + seed + 7f, false, summon01);
            DrawPureWhiteStormLightning(sb, bellyPt, midBot, 4, 5f, 3.6f * summon01, brightCyan, snap + seed + 13f, false, summon01);
            DrawPureWhiteStormLightning(sb, midBot, botTip, 4, 5f, 3.2f * summon01, azure, snap + seed + 19f, false, summon01);
            DrawBeamSegment(sb, topTip, nock, 2.0f, Emission(brightCyan, 0.88f * summon01));
            DrawBeamSegment(sb, botTip, nock, 2.0f, Emission(brightCyan, 0.88f * summon01));
        }

        // 3. Тонкие потрескивающие разряды СТРОГО ВДОЛЬ ИЗГИБА ПЛЕЧ (подчёркивают дугу, не превращая её в крест!)
        if (!isAfterRelease && summon01 > 0.35f)
        {
            float limbH = MathHelper.Lerp(0.40f, 0.86f, summon01) * halfH;
            float tipX = (-0.30f - 0.14f * draw01) * halfW;
            Vector2 topTip = sc + fwd * tipX - perp * limbH;
            Vector2 botTip = sc + fwd * tipX + perp * limbH;
            Vector2 midTop = sc + fwd * (0.22f * halfW) - perp * (limbH * 0.52f);
            Vector2 midBot = sc + fwd * (0.22f * halfW) + perp * (limbH * 0.52f);
            float snap = MathF.Floor(time * 28f);

            DrawPureWhiteStormLightning(sb, topTip, midTop, 3, 7f + 5f * draw01, 1.3f * summon01, brightCyan, snap * 7.3f + seed, withFork: false, opacity: 0.65f * summon01);
            DrawPureWhiteStormLightning(sb, midTop, bellyPt, 3, 6f + 4f * draw01, 1.4f * summon01, azure, snap * 8.1f + seed + 5f, withFork: false, opacity: 0.65f * summon01);
            DrawPureWhiteStormLightning(sb, botTip, midBot, 3, 7f + 5f * draw01, 1.3f * summon01, brightCyan, snap * 9.7f + seed + 17f, withFork: false, opacity: 0.65f * summon01);
            DrawPureWhiteStormLightning(sb, midBot, bellyPt, 3, 6f + 4f * draw01, 1.4f * summon01, azure, snap * 10.3f + seed + 23f, withFork: false, opacity: 0.65f * summon01);

            if (draw01 > 0.72f)
                DrawSymmetricStar(sb, arrowTipPt, MathHelper.Lerp(24f, 54f, (draw01 - 0.72f) / 0.28f), 4.0f, brightCyan, 0.92f);
        }
    }

    public static void DrawAetherionEnergyArrow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color deepBlue = new(10, 32, 118);
        Color azure = new(44, 184, 255);
        Color brightCyan = new(138, 248, 255);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: 17f,
                darkOutlineColor: deepBlue,
                primaryGlowColor: azure,
                coreGlowColor: Color.White,
                opacity: 0.95f,
                darkAlpha: 0.76f,
                widthTaperPower: 1.42f,
                alphaFadePower: 1.62f,
                coreWidthRatio: 0.40f,
                headOverlapPx: 5f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D shock = SoftShockwaveRing;

        sb.Draw(bloom, sc, null, Emission(azure, 0.72f), 0f, bloom.Size() * 0.5f, 42f / bloom.Width, SpriteEffects.None, 0f);
        Vector2 s25 = new((30f * 0.30f) / shock.Width, 30f / shock.Height);
        sb.Draw(shock, sc - fwd * 9f, null, Emission(brightCyan, 0.92f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        sb.Draw(diamond, sc + fwd * 4f, null, Surface(deepBlue, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(64f / diamond.Width, 13f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 4f, null, Emission(azure, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(56f / diamond.Width, 9f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 6f, null, Emission(Color.White, 1.0f), angle, star.Size() * 0.5f, new Vector2(48f / star.Width, 3.4f / star.Height), SpriteEffects.None, 0f);

        if (trailWorld.Length >= 3)
        {
            Vector2 tailSc = trailWorld[Math.Min(trailWorld.Length - 1, 5)] - Main.screenPosition;
            DrawPureWhiteStormLightning(sb, tailSc, sc + fwd * 6f, 5, 10f, 2.0f, brightCyan, MathF.Floor(time * 32f) + seed, withFork: false, opacity: 0.88f);
        }
    }

    /// <summary>
    /// Рисует дрожащий синий плазменный крест (ПКМ Aetherion) и компактную границу его бафф-области!
    /// </summary>
    public static void DrawAetherionPlasmaCrossZone(
        SpriteBatch sb,
        Vector2 centerWorld,
        float auraRadiusPx,
        float lifeProgress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeProgress >= 1f) return;

        float envIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeProgress / 0.06f, 0f, 1f));
        float envOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeProgress) / 0.14f, 0f, 1f));
        float alpha = envIn * envOut;
        if (alpha <= 0.01f) return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = centerWorld - Main.screenPosition;

        Color deepBlue = new(10, 42, 148);
        Color electricBlue = new(36, 168, 255);
        Color brightCyan = new(118, 244, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D swirl = SoftVortexSwirl;

        float pulse = 0.93f + 0.07f * MathF.Sin(time * 11f + seed);
        float zoneDiam = auraRadiusPx * 2f;

        // 1. Компактная светящаяся область баффа (чёткая синяя граница 235px!)
        sb.Draw(bloom, sc, null, Emission(deepBlue, 0.24f * alpha), 0f, bloom.Size() * 0.5f, (zoneDiam * 1.04f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, sc, null, Emission(electricBlue, 0.18f * alpha * pulse), time * 0.85f + seed, swirl.Size() * 0.5f, (zoneDiam * 0.94f) / swirl.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(electricBlue, 0.72f * alpha * pulse), time * 0.65f, shock.Size() * 0.5f, zoneDiam / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(brightCyan, 0.42f * alpha * pulse), -time * 0.95f, shock.Size() * 0.5f, (zoneDiam * 0.96f) / shock.Width, SpriteEffects.None, 0f);

        // Внутренняя пульсирующая волна регенерации маны
        float wave = (time * 0.90f + seed * 0.15f) % 1f;
        float waveAlpha = MathF.Sin(wave * MathHelper.Pi) * 0.46f * alpha;
        sb.Draw(shock, sc, null, Emission(brightCyan, waveAlpha), wave, shock.Size() * 0.5f, (zoneDiam * MathHelper.Lerp(0.14f, 0.98f, wave)) / shock.Width, SpriteEffects.None, 0f);

        // 2. ДРОЖАЩИЙ СИНИЙ ПЛАЗМЕННЫЙ КРЕСТ В ЦЕНТРЕ (кастомный шейдер AetherionEnergyBow Mode 1!)
        float crossSize = 152f * envIn;
        Effect? fx = GetAetherionEnergyBowEffect();
        if (fx != null)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.End();
            fx.CurrentTechnique = fx.Techniques["AetherionEnergyBow"];
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(alpha);
            fx.Parameters["uDraw"]?.SetValue(0f);
            fx.Parameters["uSummon"]?.SetValue(alpha);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uMode"]?.SetValue(1f);

            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, fx, view);
            sb.Draw(pixel, sc, null, Color.White, 0f, pixel.Size() * 0.5f, new Vector2(crossSize / pixel.Width, crossSize / pixel.Height), SpriteEffects.None, 0f);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);
        }
        else
        {
            Vector2 jSc = sc + Main.rand.NextVector2Circular(2.0f, 2.0f);
            DrawBeamSegment(sb, jSc + new Vector2(0f, -58f), jSc + new Vector2(0f, 58f), 11f, Emission(electricBlue, 0.95f * alpha));
            DrawBeamSegment(sb, jSc + new Vector2(-42f, -14f), jSc + new Vector2(42f, -14f), 10f, Emission(electricBlue, 0.95f * alpha));
            DrawBeamSegment(sb, jSc + new Vector2(0f, -52f), jSc + new Vector2(0f, 52f), 4f, Emission(Color.White, 0.98f * alpha));
            DrawBeamSegment(sb, jSc + new Vector2(-36f, -14f), jSc + new Vector2(36f, -14f), 3.6f, Emission(Color.White, 0.98f * alpha));
        }

        // 3. Потрескивающие синие плазменные дуги вокруг дрожащего креста!
        float snap = MathF.Floor(time * 24f);
        Vector2 crossHub = sc + new Vector2(0f, -14f);
        DrawPureWhiteStormLightning(sb, sc + new Vector2(0f, -56f), sc + new Vector2(0f, 56f), 5, 11f, 2.2f * alpha, brightCyan, snap * 7.1f + seed, false, 0.85f * alpha);
        DrawPureWhiteStormLightning(sb, crossHub + new Vector2(-42f, 0f), crossHub + new Vector2(42f, 0f), 4, 10f, 2.0f * alpha, electricBlue, snap * 9.3f + seed + 13f, false, 0.85f * alpha);
        DrawSymmetricStar(sb, crossHub, 48f * pulse * alpha, 4.4f, brightCyan, 0.90f * alpha);
    }

    internal static void DrawAllAetherionWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

        bool any = false;
        for (int i = 0; i < MaxAetherVfx; i++)
            if (_aetherVfx[i].Active) { any = true; break; }
        if (!any) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);

        Color deepBlue = new(8, 28, 108);
        Color azure = new(42, 184, 255);
        Color brightCyan = new(126, 246, 255);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        for (int i = 0; i < MaxAetherVfx; i++)
        {
            ref readonly AetherionTransientVfx v = ref _aetherVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(26f, v.RadiusPx * 2.0f, ease);
                Vector2 s25 = new((d * 0.32f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(brightCyan, 0.96f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.2f, 15f, deepBlue, azure, Color.White, fade, 0.80f);
            }
            else if (v.Kind == 2)
            {
                // НАПРАВЛЕННЫЙ ВПЕРЁД ВЗРЫВ С МОЩНЫМ ВИЗУАЛЬНЫМ УХОДОМ ВСЕГО НАЗАД ОТ МЕСТА ВЗРЫВА!
                Vector2 fwd = v.Angle.ToRotationVector2();
                Vector2 back = -fwd;
                float backAngle = v.Angle + MathHelper.Pi;
                float snap = MathF.Floor(time * 32f);

                // 1. Ослепительный направленный вперёд ударный конус-копьё (+fwd)
                float fwdLen = MathHelper.Lerp(120f, v.ForwardLenPx * 1.15f, ease);
                float fwdThick = MathHelper.Lerp(82f, 12f, p);
                sb.Draw(tapered, sc, null, Surface(deepBlue, 0.90f * fade), v.Angle, tapOrig, new Vector2((fwdLen * 1.05f) / tapered.Width, (fwdThick * 1.45f) / tapered.Height), SpriteEffects.None, 0f);
                sb.Draw(tapered, sc, null, Emission(azure, 0.98f * fade), v.Angle, tapOrig, new Vector2(fwdLen / tapered.Width, fwdThick / tapered.Height), SpriteEffects.None, 0f);
                sb.Draw(tapered, sc, null, Emission(brightCyan, 0.98f * fade), v.Angle, tapOrig, new Vector2((fwdLen * 0.90f) / tapered.Width, (fwdThick * 0.50f) / tapered.Height), SpriteEffects.None, 0f);
                sb.Draw(tapered, sc, null, Emission(Color.White, 1.0f * fade), v.Angle, tapOrig, new Vector2((fwdLen * 0.78f) / tapered.Width, (fwdThick * 0.18f) / tapered.Height), SpriteEffects.None, 0f);

                // 2. 5 СТУПЕНЧАТЫХ 2.5D-КОЛЕЦ УДАРНОЙ ВОЛНЫ, СТРЕМИТЕЛЬНО УЛЕТАЮЩИХ НАЗАД ОТ ВЗРЫВА!
                for (int r = 0; r < 5; r++)
                {
                    float lag = r * 0.08f;
                    float rp = Math.Clamp((p - lag) / (1f - lag), 0f, 1f);
                    if (rp <= 0.01f) continue;

                    float rEase = 1f - MathF.Pow(1f - rp, 2.25f);
                    float rFade = MathF.Pow(1f - rp, 1.25f);
                    // Кольцо срывается со взрыва и улетает далеко НАЗАД (-fwd), расширяясь на пути!
                    float backTravel = MathHelper.Lerp(10f, 380f + r * 55f, rEase);
                    Vector2 rSc = sc + back * backTravel;
                    float rDiam = MathHelper.Lerp(54f, (260f + r * 58f), rEase);
                    Vector2 r25 = new((rDiam * 0.28f) / shock.Width, rDiam / shock.Height);

                    sb.Draw(shock, rSc, null, Surface(deepBlue, 0.80f * rFade), v.Angle, shock.Size() * 0.5f, r25 * 1.12f, SpriteEffects.None, 0f);
                    sb.Draw(shock, rSc, null, Emission(r % 2 == 0 ? brightCyan : azure, 0.96f * rFade), v.Angle, shock.Size() * 0.5f, r25, SpriteEffects.None, 0f);
                    sb.Draw(shock, rSc, null, Emission(Color.White, 0.88f * rFade), v.Angle, shock.Size() * 0.5f, r25 * 0.88f, SpriteEffects.None, 0f);
                }

                // 3. 6 СДВИГОВЫХ ПОТОКОВ ЭНЕРГИИ, СРЫВАЮЩИХСЯ КОНИЧЕСКИМ ВЕЕРОМ НАЗАД ОТ УДАРНОЙ ВОЛНЫ!
                for (int s = 0; s < 6; s++)
                {
                    float side = (s % 2 == 0 ? 1f : -1f);
                    float tier = (s / 2) + 1f;
                    float fanAngle = backAngle + side * (0.16f * tier);
                    float sLen = MathHelper.Lerp(90f, 440f + tier * 75f, ease);
                    float sTh = MathHelper.Lerp(40f - tier * 5f, 5f, p);
                    Vector2 offsetStart = sc + back * (28f * ease * tier);

                    sb.Draw(tapered, offsetStart, null, Emission(azure, 0.86f * fade), fanAngle, tapOrig, new Vector2(sLen / tapered.Width, sTh / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, offsetStart, null, Emission(Color.White, 0.82f * fade), fanAngle, tapOrig, new Vector2((sLen * 0.82f) / tapered.Width, (sTh * 0.30f) / tapered.Height), SpriteEffects.None, 0f);

                    Vector2 boltTip = offsetStart + fanAngle.ToRotationVector2() * (sLen * 0.90f);
                    DrawPureWhiteStormLightning(sb, sc, boltTip, 6, 26f, 2.8f * fade, brightCyan, snap * 7.3f + s * 19f + v.Seed, withFork: s < 2, opacity: 0.88f * fade);
                }

                // 4. Эпицентр взрыва + прямая молния вперёд
                DrawUltraHDLightning(sb, sc, sc + fwd * (fwdLen * 0.92f), snap * 8.1f + v.Seed, 4.4f * fade, 28f, 0.96f * fade, deepBlue, azure, Color.White, spawnBranches: true);
                sb.Draw(bloom, sc, null, Emission(brightCyan, 0.90f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.95f, 24f, deepBlue, azure, Color.White, fade, 0.88f);
            }
            else if (v.Kind == 3)
            {
                float d = MathHelper.Lerp(28f, v.RadiusPx * 2.15f, ease);
                sb.Draw(shock, sc, null, Emission(brightCyan, 0.94f * fade), p * 2.2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.85f, 20f, deepBlue, azure, Color.White, fade, 0.92f);
            }
        }

        sb.End();
    }
}

public sealed class AetherionVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawAetherionAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawAetherionAfterProjectiles;
        EffectDrawing.ClearAetherionVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearAetherionVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateAetherionVfx();

    private static void DrawAetherionAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllAetherionWorldVfx(Main.spriteBatch);
    }
}
