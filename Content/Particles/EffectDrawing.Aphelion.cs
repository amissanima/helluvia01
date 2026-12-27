#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle AphelionCyanStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(12, 34, 78),
        MainColor = new Color(78, 234, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle AphelionMagentaParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(48, 8, 72),
        MainColor = new Color(228, 74, 255),
        CoreColor = new Color(255, 236, 255),
        AlignToVelocity = false,
        AngularVelocity = -0.18f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    private static readonly BurningShockwaveProfile AphelionStarWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = Color.White,
        MidColor = new Color(82, 234, 255),
        TrailColor = new Color(214, 56, 255),
        StartRadiusPx = 20f,
        MaxRadiusPx = 440f,
        EdgeThicknessPx = 26f,
        TrailLengthPx = 175f,
        EdgeJaggednessPx = 24f,
        NoiseFrequency = 9.2f,
        TrailTurbulence = 0.76f,
        FlowSpeed = 4.8f,
        ExpandEasePower = 2.35f
    };

    private struct AphelionTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = OrbitSlice, 2 = MuzzleShot, 3 = GammaStarCollapse
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxAphelionVfx = 56;
    private static readonly AphelionTransientVfx[] _aphelionVfx = new AphelionTransientVfx[MaxAphelionVfx];
    private static int _aphelionVfxCursor;

    public static void SpawnAphelionOrbitSlash(Vector2 hitWorld, float slashAngle)
    {
        if (Main.dedServ)
            return;

        _aphelionVfx[_aphelionVfxCursor] = new AphelionTransientVfx
        {
            Active = true, Kind = 1, WorldPos = hitWorld, Angle = slashAngle,
            RadiusPx = 108f, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _aphelionVfxCursor = (_aphelionVfxCursor + 1) % MaxAphelionVfx;

        SpawnParallaxNeedleWave(hitWorld, 10, 9f, 26f, new Color(82, 234, 255), new Color(234, 88, 255), 0.89f, 7, 14, 1.05f);
    }

    public static void SpawnAphelionMuzzleShot(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ)
            return;

        _aphelionVfx[_aphelionVfxCursor] = new AphelionTransientVfx
        {
            Active = true, Kind = 2, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 56f, Age = 0, MaxAge = 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _aphelionVfxCursor = (_aphelionVfxCursor + 1) % MaxAphelionVfx;
        ParticleSystem.SpawnBurst(AphelionCyanStarParticle, muzzleWorld, 6, 3f, 10f, 0.65f, 1.20f);
    }

    public static void SpawnAphelionStarCollapse(Vector2 epicenterWorld, float radiusPx = 420f)
    {
        if (Main.dedServ)
            return;

        _aphelionVfx[_aphelionVfxCursor] = new AphelionTransientVfx
        {
            Active = true, Kind = 3, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 40, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _aphelionVfxCursor = (_aphelionVfxCursor + 1) % MaxAphelionVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 36, 14f, 52f, new Color(82, 234, 255), Color.White, 0.90f, 12, 24, 1.55f);
        SpawnParallaxNeedleWave(epicenterWorld, 20, 12f, 44f, new Color(228, 74, 255), new Color(255, 232, 168), 0.90f, 10, 20, 1.35f);
        ParticleSystem.SpawnBurst(AphelionCyanStarParticle, epicenterWorld, 20, 4f, 18f, 1.0f, 1.85f);
        ParticleSystem.SpawnBurst(AphelionMagentaParticle, epicenterWorld, 18, 4f, 16f, 0.95f, 1.75f);
    }

    internal static void ClearAphelionVfx() => Array.Clear(_aphelionVfx, 0, _aphelionVfx.Length);

    internal static void UpdateAphelionVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxAphelionVfx; i++)
        {
            if (!_aphelionVfx[i].Active) continue;
            _aphelionVfx[i].Age++;
            if (_aphelionVfx[i].Age >= _aphelionVfx[i].MaxAge)
                _aphelionVfx[i].Active = false;
        }
    }

    public static void DrawAphelionChargeVfx(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        bool isGammaCharge,
        float spin01,
        int absorbedSatellites,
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

        Color pitchBlack = new(6, 4, 16);
        Color cyan = new(82, 234, 255);
        Color magenta = new(228, 74, 255);
        Color starGold = new(255, 224, 134);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        if (isGammaCharge)
        {
            // ПКМ 1.2с зарядка Gamma-Ray Burst: AccretionVortex + 2 встречных 3D-гироскопа + телеграф джета!
            float vDiam = MathHelper.Lerp(42f, 148f + absorbedSatellites * 14f, ease);
            DrawAccretionVortex(muzzleWorld, vDiam, 0.85f + 0.65f * t, 2.5f + 3.0f * t, pitchBlack, magenta, cyan, view);
            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, muzzleWorld, vDiam * 0.64f, time * (4f + 6f * t) + seed, 0.88f, 0.36f, aimAngle, cyan * (0.85f * t), true, view, passes: 2);
            Draw3DGyroscopeQuad(sb, DemonicRuneRing, muzzleWorld, vDiam * 0.50f, -time * (5f + 7f * t) - seed, -0.74f, 0.48f, -aimAngle, magenta * (0.78f * t), true, view, passes: 1);

            float teleLen = MathHelper.Lerp(260f, 1600f, ease);
            float teleW = MathHelper.Lerp(14f, 3.2f, t);
            sb.Draw(ribbon, muzzleScreen, null, Emission(magenta, 0.42f + 0.48f * t), aimAngle, ribOrig, new Vector2(teleLen / ribbon.Width, (teleW * 2.1f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzleScreen, null, Emission(Color.White, 0.50f + 0.48f * t), aimAngle, ribOrig, new Vector2(teleLen / ribbon.Width, teleW / ribbon.Height), SpriteEffects.None, 0f);

            if (t > 0.55f)
                DrawSymmetricStar(sb, muzzleScreen, MathHelper.Lerp(38f, 118f, (t - 0.55f) / 0.45f), 9.5f, cyan, 0.96f);
        }
        else
        {
            sb.Draw(bloom, muzzleScreen, null, Emission(cyan, 0.58f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 48f, ease) / bloom.Width, SpriteEffects.None, 0f);
            float ringD = MathHelper.Lerp(64f, 18f, ease);
            Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
            sb.Draw(shock, muzzleScreen, null, Emission(Color.Lerp(cyan, magenta, spin01), 0.90f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }

        // Шкала Спина Пульсара под арбалетом
        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-20f, 32f);
        sb.Draw(ribbon, barPos, null, Surface(pitchBlack, 0.88f), 0f, ribOrig, new Vector2(40f / ribbon.Width, 5.2f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(spin01 >= 0.99f ? starGold : Color.Lerp(cyan, magenta, spin01), 0.96f), 0f, ribOrig, new Vector2((40f * MathF.Max(t, spin01)) / ribbon.Width, 2.4f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawAphelionOrbitalBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isOrbiting,
        bool isRecalling,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color deepVoid = new(10, 6, 26);
        Color cyan = new(82, 234, 255);
        Color magenta = new(228, 74, 255);
        Color starGold = new(255, 226, 138);

        Color mainCol = isRecalling ? starGold : (isOrbiting ? magenta : cyan);
        Color coreCol = isOrbiting ? cyan : Color.White;

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: isOrbiting ? 18f : 16f,
            darkOutlineColor: deepVoid,
            primaryGlowColor: mainCol,
            coreGlowColor: coreCol,
            opacity: 0.90f,
            darkAlpha: 0.65f,
            widthTaperPower: 1.45f,
            alphaFadePower: 1.72f,
            coreWidthRatio: 0.36f,
            headOverlapPx: 5f,
            transformMatrix: view
        );

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;

        float len = isOrbiting ? 54f : 62f;
        float w = isOrbiting ? 10f : 11f;

        sb.Draw(bloom, headScreen, null, Emission(mainCol, 0.65f), 0f, bloom.Size() * 0.5f, 46f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 4f, null, Surface(deepVoid, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.15f) / diamond.Width, (w * 1.50f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 4f, null, Emission(mainCol, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 6f, null, Emission(Color.White, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.84f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Управляемый 2200px релятивистский Гамма-Джет пульсара (ПКМ APHELION)!
    /// </summary>
    public static void DrawAphelionGammaJet(
        SpriteBatch sb,
        Vector2 muzzleWorld,
        Vector2 endWorld,
        float beamAngle,
        float lifeProgress,
        float powerScale,
        bool isFullSpinCrit,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeProgress >= 1f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        // Мгновенный взрывной вход + плотное плато + плавное затухание в последние 18%
        float envIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeProgress / 0.08f, 0f, 1f));
        float envOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeProgress) / 0.20f, 0f, 1f));
        float fade = envIn * envOut;
        if (fade <= 0.01f)
            return;

        Vector2 startScreen = muzzleWorld - Main.screenPosition;
        Vector2 endScreen = endWorld - Main.screenPosition;
        Vector2 delta = endScreen - startScreen;
        float len = delta.Length();
        if (len < 12f)
            return;

        Color pitchBlack = new(6, 3, 18);
        Color cosmicMagenta = new(226, 62, 255);
        Color pulsarCyan = new(78, 234, 255);
        Color starGold = new(255, 226, 134);
        Color pureWhite = Color.White;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float pulse = 0.92f + 0.08f * MathF.Sin(time * 38f + seed);
        float w = (64f + 36f * powerScale) * fade * pulse;

        // 1. Многослойный релятивистский луч (тёмный космический контур -> маджента -> циан -> золото/белое ядро!)
        sb.Draw(ribbon, startScreen, null, Surface(pitchBlack, 0.72f * fade), beamAngle, ribOrig, new Vector2(len / ribbon.Width, (w * 1.85f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, startScreen, null, Emission(cosmicMagenta, 0.78f * fade), beamAngle, ribOrig, new Vector2(len / ribbon.Width, (w * 1.48f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, startScreen, null, Emission(pulsarCyan, 0.92f * fade), beamAngle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.88f) / ribbon.Height), SpriteEffects.None, 0f);
        if (isFullSpinCrit)
            sb.Draw(ribbon, startScreen, null, Emission(starGold, 0.72f * fade), beamAngle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.52f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, startScreen, null, Emission(pureWhite, 0.98f * fade), beamAngle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.30f) / ribbon.Height), SpriteEffects.None, 0f);

        // 2. Двойные спиральные релятивистские молнии вдоль всего джета!
        float boltStep = MathF.Floor(time * 28f);
        DrawPureWhiteStormLightning(sb, startScreen, endScreen, 16, 26f + 12f * powerScale, 3.6f * fade, pulsarCyan, boltStep * 7.3f + seed, withFork: false, opacity: 0.92f * fade);
        DrawUltraHDLightning(sb, startScreen, endScreen, boltStep * 9.1f + seed + 33f, 2.8f * fade, 34f, 0.82f * fade, pitchBlack, cosmicMagenta, starGold, spawnBranches: false);

        // 3. Бегущие вдоль джета 2.5D ударные кольца ускорения!
        Vector2 shockOrig = shock.Size() * 0.5f;
        const int ringCount = 6;
        for (int r = 0; r < ringCount; r++)
        {
            float frac = ((time * 2.8f + r / (float)ringCount) % 1f);
            Vector2 rPos = Vector2.Lerp(startScreen, endScreen, frac);
            float rAlpha = MathF.Sin(frac * MathHelper.Pi) * 0.86f * fade;
            float d = MathHelper.Lerp(62f, 155f + 48f * powerScale, frac);
            Vector2 s25 = new((d * 0.28f) / shock.Width, d / shock.Height);
            sb.Draw(shock, rPos, null, Emission(r % 2 == 0 ? pulsarCyan : cosmicMagenta, rAlpha), beamAngle, shockOrig, s25, SpriteEffects.None, 0f);
        }

        // 4. Портал-ускоритель и два 3D-гироскопа на дуле арбалета!
        DrawDimensionalTear(muzzleWorld, beamAngle + MathHelper.PiOver2, (118f + 36f * powerScale) * fade, (48f + 16f * powerScale) * fade, fade, seed, pitchBlack, cosmicMagenta, pulsarCyan, 1.35f * fade, view);
        Draw3DGyroscopeQuad(sb, SeraphicRuneRing, muzzleWorld, (74f + 26f * powerScale) * fade, time * 7.5f + seed, 0.92f, 0.35f, beamAngle, pulsarCyan * (0.90f * fade), true, view, passes: 2);
        Draw3DGyroscopeQuad(sb, DemonicRuneRing, muzzleWorld, (56f + 18f * powerScale) * fade, -time * 9.0f - seed, -0.78f, 0.45f, -beamAngle, cosmicMagenta * (0.82f * fade), true, view, passes: 1);

        // 5. Яростная звёздная корона на точке попадания/конце луча!
        sb.Draw(bloom, endScreen, null, Emission(cosmicMagenta, 0.72f * fade), 0f, bloom.Size() * 0.5f, (190f + 80f * powerScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, endScreen, null, Emission(pulsarCyan, 0.85f * fade), 0f, bloom.Size() * 0.5f, (120f + 50f * powerScale) / bloom.Width, SpriteEffects.None, 0f);
        DrawSymmetricStar(sb, endScreen, (160f + 70f * powerScale) * fade, 14f * fade, isFullSpinCrit ? starGold : pulsarCyan, 0.95f * fade);
    }

    internal static void DrawAllAphelionWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxAphelionVfx; i++)
            if (_aphelionVfx[i].Active) { any = true; break; }
        if (!any) return;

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

        Color pitchBlack = new(6, 3, 18);
        Color cyan = new(82, 234, 255);
        Color magenta = new(228, 74, 255);
        Color starGold = new(255, 226, 134);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxAphelionVfx; i++)
        {
            ref readonly AphelionTransientVfx v = ref _aphelionVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                // Орбитальный разрез спутника!
                DrawSeraphicRiftSlash(sc, v.Angle, p, MathHelper.Lerp(55f, v.RadiusPx * 1.65f, ease), MathHelper.Lerp(28f, 6f, p), pitchBlack, magenta, cyan, Color.White, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.45f, 11f, pitchBlack, cyan, Color.White, fade, 0.78f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(14f, v.RadiusPx * 1.85f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(cyan, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.1f, 8.5f, pitchBlack, magenta, Color.White, fade, 0.68f);
            }
            else if (v.Kind == 3)
            {
                // Финальный Звёздный Коллапс при 100% Спине!
                DrawUniverseCollapse(v.WorldPos, MathHelper.Lerp(v.RadiusPx * 1.25f, 48f, p), MathHelper.Lerp(0.15f, 0.95f, p), 0.92f, Color.White * fade, view);
                BurningShockwaveProfile w1 = AphelionStarWave with { MaxRadiusPx = v.RadiusPx * 1.18f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w1, opacity: 1.32f, transformMatrix: view);

                sb.Draw(bloom, sc, null, Emission(magenta, 0.72f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.55f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(120f, v.RadiusPx * 2.3f, ease), time * 2.5f + v.Seed, pitchBlack, cyan, starGold, 1.55f * fade, 1.85f, 0.15f, view);
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, v.WorldPos, MathHelper.Lerp(64f, v.RadiusPx * 0.85f, ease), time * 5.2f + v.Seed, 0.90f, 0.38f, 0.22f, cyan * (0.90f * fade), true, view, passes: 2);
                DrawSymmetricStar(sb, sc, MathHelper.Lerp(160f, v.RadiusPx * 1.45f, ease), 18f * fade, starGold, 0.98f * fade);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.85f, 24f, pitchBlack, magenta, Color.White, fade, 0.90f);
            }
        }

        sb.End();
    }
}

public sealed class AphelionVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawAphelionAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawAphelionAfterProjectiles;
        EffectDrawing.ClearAphelionVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearAphelionVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateAphelionVfx();

    private static void DrawAphelionAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllAphelionWorldVfx(Main.spriteBatch);
    }
}
