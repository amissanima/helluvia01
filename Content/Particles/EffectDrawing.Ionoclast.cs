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
    public static readonly ParticleSystemStyle IonoclastCyanPlasmaParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(8, 22, 54),
        MainColor = new Color(62, 236, 255),
        CoreColor = new Color(242, 252, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle IonoclastVioletArcParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 6, 44),
        MainColor = new Color(182, 72, 255),
        CoreColor = new Color(234, 246, 255),
        Lifetime = 18,
        Drag = 0.90f,
        StretchBySpeed = 5.2f
    };

    private static readonly BurningShockwaveProfile IonoclastSupernovaWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(242, 252, 255),
        MidColor = new Color(62, 236, 255),
        TrailColor = new Color(142, 34, 245),
        StartRadiusPx = 22f,
        MaxRadiusPx = 460f,
        EdgeThicknessPx = 32f,
        TrailLengthPx = 180f,
        EdgeJaggednessPx = 24f,
        NoiseFrequency = 9.2f,
        TrailTurbulence = 0.80f,
        FlowSpeed = 5.6f,
        ExpandEasePower = 2.30f
    };

    private static bool _checkedIonoclastFx;
    private static Effect? _ionoclastFx;

    private static Effect? GetIonoclastPlasmaEffect()
    {
        if (!_checkedIonoclastFx)
        {
            _checkedIonoclastFx = true;
            const string path = "helluvia01/Content/Effects/IonoclastPlasma";
            if (ModContent.FileExists(path + ".fxb"))
                _ionoclastFx = GetShader(path);
            else if (ModContent.HasAsset(path))
                _ionoclastFx = ModContent.Request<Effect>(path, AssetRequestMode.ImmediateLoad).Value;
        }
        return _ionoclastFx is { IsDisposed: false } fx ? fx : null;
    }

    private struct IonoclastTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = Muzzle, 2 = BoltHit, 3 = SupernovaDetonation
        public bool IsGrenade;
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxIonoclastVfx = 48;
    private static readonly IonoclastTransientVfx[] _ionoclastVfx = new IonoclastTransientVfx[MaxIonoclastVfx];
    private static int _ionoclastVfxCursor;

    public static void SpawnIonoclastMuzzle(Vector2 muzzleWorld, float aimAngle, bool isGrenade)
    {
        if (Main.dedServ) return;
        _ionoclastVfx[_ionoclastVfxCursor] = new IonoclastTransientVfx
        {
            Active = true, Kind = 1, IsGrenade = isGrenade, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = isGrenade ? 72f : 96f, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _ionoclastVfxCursor = (_ionoclastVfxCursor + 1) % MaxIonoclastVfx;

        SpawnParallaxNeedleWave(muzzleWorld, isGrenade ? 12 : 18, 10f, 34f, new Color(62, 236, 255), Color.White, 0.89f, 7, 15, 1.15f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.0f);
        ParticleSystem.SpawnBurst(isGrenade ? IonoclastVioletArcParticle : IonoclastCyanPlasmaParticle, muzzleWorld, 10, 3f, 12f, 0.70f, 1.35f);
    }

    public static void SpawnIonoclastBoltHit(Vector2 hitWorld, float angle)
    {
        if (Main.dedServ) return;
        _ionoclastVfx[_ionoclastVfxCursor] = new IonoclastTransientVfx
        {
            Active = true, Kind = 2, WorldPos = hitWorld, Angle = angle,
            RadiusPx = 115f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _ionoclastVfxCursor = (_ionoclastVfxCursor + 1) % MaxIonoclastVfx;

        SpawnParallaxNeedleWave(hitWorld, 14, 10f, 32f, new Color(62, 236, 255), new Color(182, 72, 255), 0.89f, 8, 15, 1.15f);
        ParticleSystem.SpawnBurst(IonoclastCyanPlasmaParticle, hitWorld, 10, 3f, 13f, 0.75f, 1.40f);
    }

    public static void SpawnIonoclastSupernovaBlast(Vector2 epicenterWorld, float radiusPx, float boltAngle)
    {
        if (Main.dedServ) return;
        _ionoclastVfx[_ionoclastVfxCursor] = new IonoclastTransientVfx
        {
            Active = true, Kind = 3, WorldPos = epicenterWorld, Angle = boltAngle,
            RadiusPx = radiusPx, Age = 0, MaxAge = 36, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _ionoclastVfxCursor = (_ionoclastVfxCursor + 1) % MaxIonoclastVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 46, 16f, 64f, new Color(62, 236, 255), Color.White, 0.90f, 12, 26, 1.85f);
        SpawnParallaxNeedleWave(epicenterWorld, 32, 14f, 52f, new Color(172, 56, 255), new Color(128, 246, 255), 0.90f, 12, 24, 1.65f);
        ParticleSystem.SpawnBurst(IonoclastCyanPlasmaParticle, epicenterWorld, 34, 5f, 22f, 1.10f, 2.30f);
        ParticleSystem.SpawnBurst(IonoclastVioletArcParticle, epicenterWorld, 24, 4.5f, 20f, 1.00f, 2.00f);
    }

    internal static void ClearIonoclastVfx() => Array.Clear(_ionoclastVfx, 0, _ionoclastVfx.Length);

    internal static void UpdateIonoclastVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxIonoclastVfx; i++)
        {
            if (!_ionoclastVfx[i].Active) continue;
            _ionoclastVfx[i].Age++;
            if (_ionoclastVfx[i].Age >= _ionoclastVfx[i].MaxAge)
                _ionoclastVfx[i].Active = false;
        }
    }

    public static void DrawIonoclastChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float seed)
    {
        if (Main.dedServ || charge01 <= 0.02f) return;

        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzle = crossbowWorld - Main.screenPosition + fwd * 30f;

        Color cyan = new(62, 236, 255);
        Color violet = new(176, 68, 255);
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        sb.Draw(bloom, muzzle, null, Emission(violet, 0.56f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(22f, 64f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzle, null, Emission(cyan, 0.72f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(16f, 44f, ease) / bloom.Width, SpriteEffects.None, 0f);

        float d = MathHelper.Lerp(74f, 18f, ease);
        Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(cyan, 0.94f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
    }

    public static void DrawIonoclastPlasmaBolt(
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

        Color voidIndigo = new(14, 8, 38);
        Color violet = new(172, 64, 255);
        Color cyan = new(62, 236, 255);

        // 1. Плотный плазменный GPU-шлейф
        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: 16f,
                darkOutlineColor: voidIndigo,
                primaryGlowColor: violet,
                coreGlowColor: cyan,
                opacity: 0.92f,
                darkAlpha: 0.78f,
                widthTaperPower: 1.44f,
                alphaFadePower: 1.64f,
                coreWidthRatio: 0.40f,
                headOverlapPx: 5f,
                transformMatrix: view
            );
        }

        Vector2 headSc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        // 2. Выровненный плазменный корпус болта (кастомный HLSL-шейдер IonoclastPlasma Mode 0!)
        Effect? fx = GetIonoclastPlasmaEffect();
        const float boltLen = 78f;
        const float boltVisualW = 24f;
        if (fx != null)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 tailStartSc = headSc - fwd * (boltLen * 0.76f);

            sb.End();
            fx.CurrentTechnique = fx.Techniques["IonoclastPlasma"];
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(1.0f);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uMode"]?.SetValue(0f);
            fx.Parameters["uProgress"]?.SetValue(0f);
            fx.Parameters["uAspect"]?.SetValue(boltLen / boltVisualW);

            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, fx, view);
            sb.Draw(pixel, tailStartSc, null, Color.White, angle, new Vector2(0f, pixel.Height * 0.5f), new Vector2(boltLen / pixel.Width, boltVisualW / pixel.Height), SpriteEffects.None, 0f);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);
        }
        else
        {
            sb.Draw(diamond, headSc - fwd * 8f, null, Surface(voidIndigo, 0.94f), angle, diamond.Size() * 0.5f, new Vector2(74f / diamond.Width, 15f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc - fwd * 8f, null, Emission(violet, 0.94f), angle, diamond.Size() * 0.5f, new Vector2(66f / diamond.Width, 11f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, headSc - fwd * 6f, null, Emission(cyan, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(58f / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
        }

        // 3. Ослепительный наконечник + 2.5D-кольцо сжатия + бегущая плазменная молния
        sb.Draw(bloom, headSc, null, Emission(cyan, 0.68f), 0f, bloom.Size() * 0.5f, 38f / bloom.Width, SpriteEffects.None, 0f);
        Vector2 s25 = new((28f * 0.32f) / shock.Width, 28f / shock.Height);
        sb.Draw(shock, headSc - fwd * 10f, null, Emission(cyan, 0.88f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        sb.Draw(star, headSc + fwd * 5f, null, Emission(Color.White, 0.98f), angle, star.Size() * 0.5f, new Vector2(46f / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);

        if (trailWorld.Length >= 3)
        {
            Vector2 tailSc = trailWorld[Math.Min(trailWorld.Length - 1, 5)] - Main.screenPosition;
            DrawPureWhiteStormLightning(sb, tailSc, headSc + fwd * 6f, 4, 9f, 1.7f, cyan, MathF.Floor(time * 30f) + seed, withFork: false, opacity: 0.82f);
        }
    }

    public static void DrawIonoclastPlasmaGrenade(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 centerWorld,
        float rotation,
        float skillshotRadiusPx,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sc = centerWorld - Main.screenPosition;

        Color voidIndigo = new(14, 8, 38);
        Color violet = new(182, 72, 255);
        Color cyan = new(62, 236, 255);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, centerWorld, trailWorld, 12f, voidIndigo, violet, cyan,
                opacity: 0.78f, darkAlpha: 0.72f, widthTaperPower: 1.50f, alphaFadePower: 1.75f, coreWidthRatio: 0.38f, headOverlapPx: 4f, transformMatrix: view
            );
        }

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;
        float pulse = 0.90f + 0.10f * MathF.Sin(time * 18f + seed);

        // Кипящее плазменное ядро гранаты (кастомный HLSL-шейдер IonoclastPlasma Mode 1!)
        Effect? fx = GetIonoclastPlasmaEffect();
        float orbD = 42f * pulse;
        if (fx != null)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.End();
            fx.CurrentTechnique = fx.Techniques["IonoclastPlasma"];
            fx.Parameters["uTime"]?.SetValue(time * 1.4f);
            fx.Parameters["uOpacity"]?.SetValue(1.0f);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uMode"]?.SetValue(1f);
            fx.Parameters["uProgress"]?.SetValue(0.18f + 0.08f * MathF.Sin(time * 14f));
            fx.Parameters["uAspect"]?.SetValue(1f);

            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, fx, view);
            sb.Draw(pixel, sc, null, Color.White, 0f, pixel.Size() * 0.5f, new Vector2(orbD / pixel.Width, orbD / pixel.Height), SpriteEffects.None, 0f);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);
        }
        else
        {
            sb.Draw(bloom, sc, null, Surface(voidIndigo, 0.92f), 0f, bloom.Size() * 0.5f, 36f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(violet, 0.92f), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(cyan, 0.98f), 0f, bloom.Size() * 0.5f, 20f / bloom.Width, SpriteEffects.None, 0f);
        }

        // Чёткое кольцо маленького скиллшот-хитбокса (чтобы игрок видел точную цель для подрыва ЛКМ!)
        float targetD = skillshotRadiusPx * 2f;
        sb.Draw(shock, sc, null, Emission(cyan, 0.88f * pulse), rotation, shock.Size() * 0.5f, targetD / shock.Width, SpriteEffects.None, 0f);
        Draw3DGyroscopeQuad(sb, SeraphicRuneRing, centerWorld, skillshotRadiusPx * 1.15f, time * 5.2f + seed, 0.85f, 0.42f, rotation, violet * 0.85f, true, view, passes: 1);
        sb.Draw(star, sc, null, Emission(Color.White, 0.96f), rotation, star.Size() * 0.5f, new Vector2(28f / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc, null, Emission(cyan, 0.94f), rotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(28f / star.Width, 3.2f / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllIonoclastWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

        bool any = false;
        for (int i = 0; i < MaxIonoclastVfx; i++)
            if (_ionoclastVfx[i].Active) { any = true; break; }
        if (!any) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);

        Color voidIndigo = new(12, 8, 36);
        Color violet = new(178, 66, 255);
        Color cyan = new(62, 236, 255);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxIonoclastVfx; i++)
        {
            ref readonly IonoclastTransientVfx v = ref _ionoclastVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                Color c = v.IsGrenade ? violet : cyan;
                float d = MathHelper.Lerp(18f, v.RadiusPx * 1.85f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(c, 0.94f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.1f, 12f, voidIndigo, c, Color.White, fade, 0.78f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(20f, v.RadiusPx * 1.9f, ease);
                sb.Draw(shock, sc, null, Emission(cyan, 0.90f * fade), p * 2.5f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSeraphicRiftSlash(sc, v.Angle + MathHelper.PiOver4, p, v.RadiusPx * 1.6f, MathHelper.Lerp(26f, 5f, p), voidIndigo, violet, cyan, Color.White, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.65f, 12f, voidIndigo, cyan, Color.White, fade, 0.85f);
            }
            else if (v.Kind == 3)
            {
                // КОЛОССАЛЬНЫЙ ПЛАЗМЕННЫЙ ВЗРЫВ (440px): кастомный HLSL плазменный шар + двойные ударные волны + плазменные молнии!
                float blastDiam = MathHelper.Lerp(110f, v.RadiusPx * 2.25f, ease);
                Effect? fx = GetIonoclastPlasmaEffect();
                if (fx != null)
                {
                    Texture2D pixel = TextureAssets.MagicPixel.Value;
                    sb.End();
                    fx.CurrentTechnique = fx.Techniques["IonoclastPlasma"];
                    fx.Parameters["uTime"]?.SetValue(time);
                    fx.Parameters["uOpacity"]?.SetValue(fade);
                    fx.Parameters["uSeed"]?.SetValue(v.Seed);
                    fx.Parameters["uMode"]?.SetValue(1f);
                    fx.Parameters["uProgress"]?.SetValue(p);
                    fx.Parameters["uAspect"]?.SetValue(1f);

                    sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, fx, view);
                    sb.Draw(pixel, sc, null, Color.White, 0f, pixel.Size() * 0.5f, new Vector2(blastDiam / pixel.Width, blastDiam / pixel.Height), SpriteEffects.None, 0f);
                    sb.End();
                    sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, view);
                }

                BurningShockwaveProfile w1 = IonoclastSupernovaWave with { MaxRadiusPx = v.RadiusPx * 1.15f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w1, opacity: 1.40f, transformMatrix: view);

                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, v.WorldPos, MathHelper.Lerp(64f, v.RadiusPx * 1.05f, ease), time * 6.2f + v.Seed, 1.08f, 0.28f, v.Angle, cyan * (0.92f * fade), true, view, passes: 2);
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, v.WorldPos, MathHelper.Lerp(54f, v.RadiusPx * 0.92f, ease), -time * 5.8f - v.Seed, 0.28f, 1.08f, -v.Angle, violet * (0.88f * fade), true, view, passes: 2);

                float snap = MathF.Floor(time * 30f);
                for (int b = 0; b < 6; b++)
                {
                    float a = v.Seed + b * (MathHelper.TwoPi / 6f) + p * 0.4f;
                    Vector2 tipSc = sc + a.ToRotationVector2() * (v.RadiusPx * 1.05f * ease);
                    DrawUltraHDLightning(sb, sc, tipSc, snap * 7.3f + b * 21f + v.Seed, 4.2f * fade, 34f, 0.96f * fade, voidIndigo, b % 2 == 0 ? cyan : violet, Color.White, spawnBranches: true);
                }

                sb.Draw(bloom, sc, null, Emission(cyan, 0.78f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(140f, v.RadiusPx * 2.15f, ease), time * 2.2f + v.Seed, voidIndigo, violet, cyan, 1.48f * fade, 1.85f, 0.15f, view);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.05f, 26f, voidIndigo, cyan, Color.White, fade, 0.92f);
            }
        }

        sb.End();
    }
}

public sealed class IonoclastVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawIonoclastAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawIonoclastAfterProjectiles;
        EffectDrawing.ClearIonoclastVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearIonoclastVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateIonoclastVfx();

    private static void DrawIonoclastAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllIonoclastWorldVfx(Main.spriteBatch);
    }
}
