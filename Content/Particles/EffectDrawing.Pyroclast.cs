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
    private static readonly BurningShockwaveProfile PyroclastBlastCrimson = BurningShockwaveProfile.SolarCrimson with
    {
        StartRadiusPx = 22f,
        MaxRadiusPx = 420f,
        EdgeThicknessPx = 28f,
        TrailLengthPx = 165f,
        EdgeJaggednessPx = 28f,
        FlowSpeed = 4.2f,
        ExpandEasePower = 2.30f
    };

    private static readonly BurningShockwaveProfile PyroclastBlastGold = BurningShockwaveProfile.SeraphicGold with
    {
        StartRadiusPx = 18f,
        MaxRadiusPx = 330f,
        EdgeThicknessPx = 20f,
        TrailLengthPx = 135f,
        EdgeJaggednessPx = 18f,
        FlowSpeed = 3.6f,
        ExpandEasePower = 2.15f
    };

    private struct PyroclastBlastVfx
    {
        public bool Active;
        public byte Kind; // 0 = Explosion, 1 = MuzzleLaunchShockwave
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxPyroclastBlasts = 32;
    private static readonly PyroclastBlastVfx[] _pyroclastBlasts = new PyroclastBlastVfx[MaxPyroclastBlasts];
    private static int _pyroclastBlastCursor;

    public static void SpawnPyroclastExplosionVfx(Vector2 epicenterWorld, float radiusPx)
    {
        if (Main.dedServ)
            return;

        _pyroclastBlasts[_pyroclastBlastCursor] = new PyroclastBlastVfx
        {
            Active = true,
            Kind = 0,
            WorldPos = epicenterWorld,
            Angle = 0f,
            RadiusPx = Math.Clamp(radiusPx, 80f, 520f),
            Age = 0,
            MaxAge = radiusPx >= 300f ? 40 : 30,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _pyroclastBlastCursor = (_pyroclastBlastCursor + 1) % MaxPyroclastBlasts;
    }

    public static void SpawnPyroclastMuzzleShockwave(Vector2 muzzleWorld, float aimAngle, bool isRmbReduced)
    {
        if (Main.dedServ)
            return;

        _pyroclastBlasts[_pyroclastBlastCursor] = new PyroclastBlastVfx
        {
            Active = true,
            Kind = 1,
            WorldPos = muzzleWorld,
            Angle = aimAngle,
            RadiusPx = isRmbReduced ? 74f : 104f,
            Age = 0,
            MaxAge = isRmbReduced ? 14 : 18,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _pyroclastBlastCursor = (_pyroclastBlastCursor + 1) % MaxPyroclastBlasts;
    }

    internal static void ClearPyroclastVfx() => Array.Clear(_pyroclastBlasts, 0, _pyroclastBlasts.Length);

    internal static void UpdatePyroclastVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxPyroclastBlasts; i++)
        {
            if (!_pyroclastBlasts[i].Active) continue;
            _pyroclastBlasts[i].Age++;
            if (_pyroclastBlasts[i].Age >= _pyroclastBlasts[i].MaxAge)
                _pyroclastBlasts[i].Active = false;
        }
    }

    public static void DrawPyroclastMagmaPlanet(
        SpriteBatch sb,
        Vector2 worldCenter,
        float visualDiameterPx,
        float seed,
        float opacity = 1f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || visualDiameterPx <= 4f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 screenPos = worldCenter - Main.screenPosition;

        Texture2D bloom = SoftBloomCircle;
        Color deepRed = new(215, 24, 14);
        Color moltenOrange = new(255, 118, 22);
        Color whiteGold = new(255, 242, 186);

        sb.Draw(bloom, screenPos, null, Emission(deepRed, 0.58f * opacity), 0f, bloom.Size() * 0.5f, (visualDiameterPx * 1.65f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, Emission(moltenOrange, 0.45f * opacity), 0f, bloom.Size() * 0.5f, (visualDiameterPx * 1.15f) / bloom.Width, SpriteEffects.None, 0f);

        Effect? fx = ModContent.FileExists("helluvia01/Content/Effects/MinaCosmicPlanet.fxb")
            ? GetShader("helluvia01/Content/Effects/MinaCosmicPlanet")
            : null;

        if (fx != null)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            fx.CurrentTechnique = fx.Techniques["CosmicPlanet"];
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uColorDark"]?.SetValue(new Vector4(0.11f, 0.018f, 0.012f, 1f));
            fx.Parameters["uColorMid"]?.SetValue(new Vector4(0.98f, 0.24f, 0.04f, 1f));
            fx.Parameters["uColorHot"]?.SetValue(new Vector4(1.00f, 0.90f, 0.45f, 1f));
            fx.Parameters["uAtmoColor"]?.SetValue(new Vector4(1.00f, 0.36f, 0.08f, 1f));
            fx.Parameters["uStyleA"]?.SetValue(new Vector4(0f, 0.88f, 0f, 0f));
            fx.Parameters["uStyleB"]?.SetValue(new Vector4(0.35f, seed, 0f, 2.85f));

            sb.End();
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
                screenPos,
                null,
                Color.White,
                0f,
                pixel.Size() * 0.5f,
                new Vector2(visualDiameterPx / pixel.Width, visualDiameterPx / pixel.Height),
                SpriteEffects.None,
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
            return;
        }

        sb.Draw(bloom, screenPos, null, Surface(new Color(28, 6, 4), 0.95f * opacity), 0f, bloom.Size() * 0.5f, (visualDiameterPx * 0.62f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, Emission(moltenOrange, 0.95f * opacity), 0f, bloom.Size() * 0.5f, (visualDiameterPx * 0.52f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, Emission(whiteGold, 0.92f * opacity), 0f, bloom.Size() * 0.5f, (visualDiameterPx * 0.26f) / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawPyroclastFireballTrailAndBody(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float diameterPx,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: diameterPx * 0.46f,
            darkOutlineColor: new Color(42, 6, 4),
            primaryGlowColor: new Color(245, 76, 16),
            coreGlowColor: new Color(255, 214, 118),
            opacity: 0.56f,
            darkAlpha: 0.36f,
            widthTaperPower: 1.75f,
            alphaFadePower: 2.15f,
            coreWidthRatio: 0.30f,
            headOverlapPx: 2f,
            transformMatrix: view
        );

        DrawPyroclastMagmaPlanet(sb, headWorld, diameterPx, seed, 1f, view);
    }

    public static void DrawPyroclastChargeVfx(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        bool isRmbSalvo,
        int volleyShotsRemaining,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 30f;
        Vector2 muzzleScreen = muzzleWorld - Main.screenPosition;

        Color pitchBlack = new(14, 3, 2);
        Color magma = new(255, 96, 18);
        Color moltenGold = new(255, 224, 118);

        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float orbD = MathHelper.Lerp(18f, isRmbSalvo ? 56f : 48f, ease);
        DrawPyroclastMagmaPlanet(sb, muzzleWorld, orbD, seed, 0.45f + 0.55f * ease, view);

        float ringD = MathHelper.Lerp(78f, 22f, ease);
        Vector2 s25 = new((ringD * 0.36f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzleScreen, null, Emission(magma, 0.80f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (isRmbSalvo)
        {
            int orbs = Math.Max(1, volleyShotsRemaining);
            for (int k = 0; k < orbs; k++)
            {
                float segT = Math.Clamp((t - k * 0.28f) / 0.35f, 0f, 1f);
                if (segT <= 0.02f) continue;
                float a = time * 4.2f + k * (MathHelper.TwoPi / orbs);
                float orbitR = MathHelper.Lerp(56f, 28f, t);
                Vector2 orbWorld = muzzleWorld + a.ToRotationVector2() * orbitR;
                DrawPyroclastMagmaPlanet(sb, orbWorld, MathHelper.Lerp(12f, 26f, segT), seed + k * 7.1f, segT, view);
            }
        }

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-18f, 32f);
        sb.Draw(ribbon, barPos, null, Surface(pitchBlack, 0.85f), 0f, ribOrig, new Vector2(36f / ribbon.Width, 5.5f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(isRmbSalvo ? moltenGold : magma, 0.95f), 0f, ribOrig, new Vector2((36f * t) / ribbon.Width, 2.8f / ribbon.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует 2-секундную остаточную раскалённую магмовую зону взрыва Pyroclast с чёткой границей и жаром!
    /// </summary>
    public static void DrawPyroclastLingeringZone(
        SpriteBatch sb,
        Vector2 centerWorld,
        float radiusPx,
        float lifeProgress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeProgress >= 1f)
            return;

        float envIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeProgress / 0.10f, 0f, 1f));
        float envOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeProgress) / 0.24f, 0f, 1f));
        float alpha = envIn * envOut;
        if (alpha <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 sc = centerWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D swirl = SoftVortexSwirl;

        Color darkLava = new(24, 3, 2);
        Color deepScarlet = new(235, 36, 14);
        Color moltenOrange = new(255, 118, 22);
        Color moltenGold = new(255, 224, 118);

        float pulse = 0.92f + 0.08f * MathF.Sin(time * 10f + seed);
        float diam = radiusPx * 2f;

        // 1. Тёмная дымчатая подложка + раскалённое марево внутри всей области
        sb.Draw(bloom, sc, null, Surface(darkLava, 0.28f * alpha), 0f, bloom.Size() * 0.5f, (diam * 1.04f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(deepScarlet, 0.28f * alpha * pulse), 0f, bloom.Size() * 0.5f, (diam * 1.02f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, sc, null, Emission(moltenOrange, 0.34f * alpha * pulse), time * 0.95f + seed, swirl.Size() * 0.5f, (diam * 0.94f) / swirl.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, sc, null, Emission(deepScarlet, 0.26f * alpha), -time * 1.35f - seed, swirl.Size() * 0.5f, (diam * 0.72f) / swirl.Width, SpriteEffects.None, 0f);

        // 2. Чёткая огненная кромка радиуса зоны (чтобы идеально считывалась зона урона)
        sb.Draw(shock, sc, null, Emission(deepScarlet, 0.72f * alpha * pulse), time * 0.6f, shock.Size() * 0.5f, diam / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(moltenGold, 0.44f * alpha * pulse), -time * 0.8f, shock.Size() * 0.5f, (diam * 0.96f) / shock.Width, SpriteEffects.None, 0f);

        // 3. Пульсирующие внутренние кольца жара
        float innerWave = (time * 1.15f + seed * 0.2f) % 1f;
        float iwFade = MathF.Sin(innerWave * MathHelper.Pi) * 0.48f * alpha;
        sb.Draw(shock, sc, null, Emission(moltenOrange, iwFade), innerWave, shock.Size() * 0.5f, (diam * MathHelper.Lerp(0.18f, 0.98f, innerWave)) / shock.Width, SpriteEffects.None, 0f);
    }

    internal static void DrawAllPyroclastWorldVfx(SpriteBatch sb)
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

        Color pitchBlack = new(14, 2, 3);
        Color scarlet = new(245, 36, 18);
        Color moltenGold = new(255, 222, 118);
        Texture2D bloom = SoftBloomCircle;

        Texture2D shockTex = SoftShockwaveRing;
        Vector2 parallaxAnchor = (!Main.dedServ && Main.LocalPlayer.active)
            ? Main.LocalPlayer.Center
            : (Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f);

        for (int i = 0; i < MaxPyroclastBlasts; i++)
        {
            ref readonly PyroclastBlastVfx v = ref _pyroclastBlasts[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.22f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(18f, v.RadiusPx * 1.85f, ease);
                Vector2 s25 = new((d * 0.34f) / shockTex.Width, d / shockTex.Height);
                Vector2 inner25 = s25 * 0.72f;
                sb.Draw(bloom, sc, null, Emission(scarlet, 0.52f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.15f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shockTex, sc, null, Emission(new Color(255, 108, 24), 0.92f * fade), v.Angle, shockTex.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shockTex, sc, null, Emission(moltenGold, 0.85f * fade), v.Angle, shockTex.Size() * 0.5f, inner25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.65f, 11f, pitchBlack, scarlet, moltenGold, fade * 0.92f, 0.65f);
                continue;
            }

            if (p > 0.04f)
            {
                float p2 = (p - 0.04f) / 0.96f;
                Vector2 deepScreen = ProjectAbyssDepthPoint(v.WorldPos, depthZ: 2.45f, parallaxAnchor, parallaxStrength: 0.55f);
                Vector2 deepWorld = deepScreen + Main.screenPosition;
                BurningShockwaveProfile deepWave = PyroclastBlastGold with
                {
                    MaxRadiusPx = v.RadiusPx * 1.32f,
                    EdgeThicknessPx = 36f,
                    TrailLengthPx = 220f,
                    AspectRatio = 0.84f,
                    RotationRad = (v.Seed % 1f - 0.5f) * 0.45f,
                    Seed = v.Seed + 7.7f
                };
                DrawBurningShockwave(sb, deepWorld, p2, in deepWave, opacity: 0.46f, transformMatrix: view);
            }

            BurningShockwaveProfile w1 = PyroclastBlastCrimson with { MaxRadiusPx = v.RadiusPx * 1.08f, Seed = v.Seed };
            DrawBurningShockwave(sb, v.WorldPos, p, in w1, opacity: 1.28f, transformMatrix: view);

            int outerTongues = v.RadiusPx >= 300f ? 16 : 12;
            DrawRadialBlackFlameTongues(
                sb,
                sc,
                radiusPx: v.RadiusPx * 0.88f * ease,
                progress: p,
                seed: v.Seed,
                tongueCount: outerTongues,
                darkColor: new Color(28, 4, 3),
                crimsonColor: new Color(255, 68, 14),
                coreColor: new Color(255, 224, 118),
                opacity: 0.96f * fade
            );
            DrawRadialBlackFlameTongues(
                sb,
                sc,
                radiusPx: v.RadiusPx * 0.58f * ease,
                progress: MathF.Min(1f, p * 1.25f),
                seed: v.Seed + 19.7f,
                tongueCount: Math.Max(8, outerTongues - 4),
                darkColor: new Color(148, 22, 6),
                crimsonColor: new Color(255, 138, 24),
                coreColor: new Color(255, 248, 206),
                opacity: 0.92f * fade * fade
            );

            sb.Draw(bloom, sc, null, Emission(scarlet, 0.65f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.25f * (0.45f + 0.55f * ease)) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(moltenGold, 0.80f * fade * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 0.62f * (0.45f + 0.55f * ease)) / bloom.Width, SpriteEffects.None, 0f);

            DrawSapphireRays(sb, sc, MathHelper.Lerp(70f, v.RadiusPx * 1.55f, ease), time * 2.0f + v.Seed, pitchBlack, scarlet, moltenGold, 1.05f * fade, 1.45f, 0.14f, view);
            DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.25f, 18f, pitchBlack, scarlet, moltenGold, fade * 0.90f, 0.78f);
        }

        sb.End();
    }
}

public sealed class PyroclastVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawPyroclastEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawPyroclastEffectsAfterProjectiles;
        EffectDrawing.ClearPyroclastVfx();
    }

    public override void ClearWorld() => EffectDrawing.ClearPyroclastVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdatePyroclastVfx();

    private static void DrawPyroclastEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllPyroclastWorldVfx(Main.spriteBatch);
    }
}
