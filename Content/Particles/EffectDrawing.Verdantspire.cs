#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle VerdantLeafParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(10, 42, 18),
        MainColor = new Color(54, 224, 108),
        CoreColor = new Color(224, 255, 198),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle VerdantGoldPollenParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(56, 44, 8),
        MainColor = new Color(248, 224, 92),
        CoreColor = Color.White,
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.94f
    };

    private static readonly BurningShockwaveProfile VerdantBloomWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(246, 255, 224),
        MidColor = new Color(56, 232, 114),
        TrailColor = new Color(18, 92, 34),
        StartRadiusPx = 18f,
        MaxRadiusPx = 245f,
        EdgeThicknessPx = 22f,
        TrailLengthPx = 105f,
        EdgeJaggednessPx = 18f,
        NoiseFrequency = 8.4f,
        TrailTurbulence = 0.66f,
        FlowSpeed = 4.0f,
        ExpandEasePower = 2.30f
    };

    private struct VerdantTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = LmbMuzzle, 2 = PowershotMuzzle, 3 = PowershotBlast220
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxVerdantVfx = 40;
    private static readonly VerdantTransientVfx[] _verdantVfx = new VerdantTransientVfx[MaxVerdantVfx];
    private static int _verdantVfxCursor;

    public static void SpawnVerdantLmbShot(Vector2 muzzleWorld, float angle)
    {
        if (Main.dedServ)
            return;

        _verdantVfx[_verdantVfxCursor] = new VerdantTransientVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = angle,
            RadiusPx = 34f, Age = 0, MaxAge = 10, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _verdantVfxCursor = (_verdantVfxCursor + 1) % MaxVerdantVfx;
        ParticleSystem.SpawnBurst(VerdantLeafParticle, muzzleWorld, 4, 2.5f, 8.5f, 0.50f, 0.95f);
    }

    public static void SpawnVerdantPowershotRelease(Vector2 muzzleWorld, float angle)
    {
        if (Main.dedServ)
            return;

        _verdantVfx[_verdantVfxCursor] = new VerdantTransientVfx
        {
            Active = true, Kind = 2, WorldPos = muzzleWorld, Angle = angle,
            RadiusPx = 112f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _verdantVfxCursor = (_verdantVfxCursor + 1) % MaxVerdantVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 22, 10f, 36f, new Color(56, 232, 114), new Color(255, 238, 138), 0.90f, 9, 18, 1.32f, coneAngle: angle, coneSpread: 0.92f);
        ParticleSystem.SpawnBurst(VerdantLeafParticle, muzzleWorld, 14, 3.5f, 14f, 0.80f, 1.55f);
        ParticleSystem.SpawnBurst(VerdantGoldPollenParticle, muzzleWorld, 10, 3f, 12f, 0.70f, 1.35f);
    }

    public static void SpawnVerdantPowershotBlast(Vector2 epicenterWorld, float radiusPx = 220f)
    {
        if (Main.dedServ)
            return;

        _verdantVfx[_verdantVfxCursor] = new VerdantTransientVfx
        {
            Active = true, Kind = 3, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _verdantVfxCursor = (_verdantVfxCursor + 1) % MaxVerdantVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 24, 10f, 38f, new Color(56, 232, 114), Color.White, 0.90f, 10, 20, 1.38f);
        ParticleSystem.SpawnBurst(VerdantLeafParticle, epicenterWorld, 18, 4f, 15f, 0.90f, 1.70f);
        ParticleSystem.SpawnBurst(VerdantGoldPollenParticle, epicenterWorld, 12, 3.5f, 13f, 0.80f, 1.45f);
    }

    internal static void ClearVerdantVfx() => Array.Clear(_verdantVfx, 0, _verdantVfx.Length);

    internal static void UpdateVerdantVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxVerdantVfx; i++)
        {
            if (!_verdantVfx[i].Active) continue;
            _verdantVfx[i].Age++;
            if (_verdantVfx[i].Age >= _verdantVfx[i].MaxAge)
                _verdantVfx[i].Active = false;
        }
    }

    public static void DrawVerdantRmbChargeVfx(SpriteBatch sb, Vector2 bowWorld, float aimAngle, float charge01, bool isFiringLoaded, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = bowWorld + fwd * 24f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color darkForest = new(10, 38, 16);
        Color emerald = new(56, 232, 114);
        Color sunGold = new(248, 224, 96);
        Color col = isFiringLoaded ? Color.Lerp(emerald, sunGold, t) : emerald;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        sb.Draw(bloom, muzzle, null, Surface(darkForest, 0.65f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(20f, isFiringLoaded ? 72f : 56f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzle, null, Emission(col, (isFiringLoaded ? 0.80f : 0.55f) * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(22f, isFiringLoaded ? 82f : 60f, ease) / bloom.Width, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(82f, 22f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(col, 0.90f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (isFiringLoaded)
        {
            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, muzzleWorld, MathHelper.Lerp(26f, 64f, ease), time * 5.2f + seed, 0.84f, 0.32f, aimAngle, sunGold * (0.85f * t), true, view, passes: 1);
            float sightLen = MathHelper.Lerp(180f, 880f, ease);
            sb.Draw(ribbon, muzzle, null, Emission(emerald, 0.45f + 0.45f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(8f, 2.2f, t) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzle, null, Emission(Color.White, 0.55f + 0.42f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(3f, 0.9f, t) / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 barPos = bowWorld - Main.screenPosition + new Vector2(-20f, 34f);
        sb.Draw(ribbon, barPos, null, Surface(darkForest, 0.88f), 0f, ribOrig, new Vector2(40f / ribbon.Width, 5.5f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(col, 0.96f), 0f, ribOrig, new Vector2((40f * t) / ribbon.Width, 2.6f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawVerdantArrow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isPowershot,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color darkForest = new(8, 36, 16);
        Color emerald = new(56, 232, 114);
        Color sunGold = new(248, 224, 96);
        Color coreWhite = new(244, 255, 226);

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: isPowershot ? 17.5f : 9.0f,
            darkOutlineColor: darkForest,
            primaryGlowColor: emerald,
            coreGlowColor: isPowershot ? sunGold : coreWhite,
            opacity: isPowershot ? 0.95f : 0.82f,
            darkAlpha: 0.65f,
            widthTaperPower: 1.48f,
            alphaFadePower: 1.72f,
            coreWidthRatio: 0.36f,
            headOverlapPx: isPowershot ? 5f : 3f,
            transformMatrix: view
        );

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        float len = isPowershot ? 64f : 44f;
        float w = isPowershot ? 11.2f : 6.0f;

        sb.Draw(bloom, headScreen, null, Emission(emerald, isPowershot ? 0.72f : 0.42f), 0f, bloom.Size() * 0.5f, (isPowershot ? 48f : 24f) / bloom.Width, SpriteEffects.None, 0f);
        if (isPowershot)
        {
            Vector2 s25 = new((34f * 0.32f) / shock.Width, 34f / shock.Height);
            sb.Draw(shock, headScreen - fwd * 12f, null, Emission(sunGold, 0.90f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, headScreen + fwd * 3f, null, Surface(darkForest, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 3f, null, Emission(emerald, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 5f, null, Emission(isPowershot ? sunGold : coreWhite, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.84f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllVerdantWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxVerdantVfx; i++)
            if (_verdantVfx[i].Active) { any = true; break; }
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

        Color darkForest = new(10, 38, 16);
        Color emerald = new(56, 232, 114);
        Color sunGold = new(248, 224, 96);
        Color coreWhite = new(244, 255, 226);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxVerdantVfx; i++)
        {
            ref readonly VerdantTransientVfx v = ref _verdantVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.26f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(10f, v.RadiusPx * 1.8f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(emerald, 0.82f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.0f, 5.5f, darkForest, emerald, coreWhite, fade, 0.65f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(24f, v.RadiusPx * 2.0f, ease);
                Vector2 s25 = new((d * 0.32f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(emerald, 0.94f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(sunGold, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.72f, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.2f, 16f, darkForest, sunGold, coreWhite, fade, 0.80f);
            }
            else if (v.Kind == 3)
            {
                BurningShockwaveProfile w = VerdantBloomWave with { MaxRadiusPx = v.RadiusPx * 1.15f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.25f, transformMatrix: view);
                sb.Draw(bloom, sc, null, Emission(emerald, 0.65f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.45f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(85f, v.RadiusPx * 2.1f, ease), time * 2.0f + v.Seed, darkForest, emerald, sunGold, 1.32f * fade, 1.65f, 0.14f, view);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.75f, 18f, darkForest, emerald, coreWhite, fade, 0.86f);
            }
        }

        sb.End();
    }
}

public sealed class VerdantspireVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawVerdantAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawVerdantAfterProjectiles;
        EffectDrawing.ClearVerdantVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearVerdantVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateVerdantVfx();

    private static void DrawVerdantAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllVerdantWorldVfx(Main.spriteBatch);
    }
}
