#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle ExsanguineBloodSparkParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(10, 0, 4),
        MainColor = new Color(238, 16, 46),
        CoreColor = new Color(255, 214, 222),
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle ExsanguineArterialNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(8, 0, 4),
        MainColor = new Color(245, 22, 54),
        CoreColor = Color.White,
        Lifetime = 17,
        Drag = 0.90f,
        StretchBySpeed = 5.6f
    };

    private static readonly BurningShockwaveProfile ExsanguineLethalWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = Color.White,
        MidColor = new Color(245, 20, 52),
        TrailColor = new Color(118, 4, 24),
        StartRadiusPx = 18f,
        MaxRadiusPx = 285f,
        EdgeThicknessPx = 26f,
        TrailLengthPx = 128f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 9.0f,
        TrailTurbulence = 0.78f,
        FlowSpeed = 5.0f,
        ExpandEasePower = 2.25f
    };

    private struct ExsanguineVfx
    {
        public bool Active;
        public byte Kind; // 1 = MuzzleFire, 2 = BoltImpact, 3 = IFrameShatter, 4 = BloodDrain
        public Vector2 WorldPos;
        public float Angle;
        public float Intensity01; // 0..1 от потерянного HP!
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxExVfx = 56;
    private static readonly ExsanguineVfx[] _exVfx = new ExsanguineVfx[MaxExVfx];
    private static int _exVfxCursor;

    public static void SpawnExsanguineMuzzle(Vector2 muzzleWorld, float aimAngle, float missingHp01)
    {
        if (Main.dedServ) return;
        _exVfx[_exVfxCursor] = new ExsanguineVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            Intensity01 = missingHp01, Age = 0, MaxAge = 14 + (int)(10f * missingHp01), Seed = Main.rand.NextFloat(1f, 999f)
        };
        _exVfxCursor = (_exVfxCursor + 1) % MaxExVfx;

        int needles = 12 + (int)(22f * missingHp01);
        SpawnParallaxNeedleWave(muzzleWorld, needles, 10f, 32f + 18f * missingHp01, new Color(242, 18, 48), Color.White, 0.89f, 7, 16, 1.08f + 0.45f * missingHp01, coneAngle: aimAngle, coneSpread: 0.82f);
        ParticleSystem.SpawnBurst(ExsanguineBloodSparkParticle, muzzleWorld, 8 + (int)(14f * missingHp01), 3.2f, 13f + 5f * missingHp01, 0.70f, 1.35f + 0.40f * missingHp01);
    }

    public static void SpawnExsanguineHit(Vector2 hitWorld, float angle, float missingHp01)
    {
        if (Main.dedServ) return;
        _exVfx[_exVfxCursor] = new ExsanguineVfx
        {
            Active = true, Kind = 2, WorldPos = hitWorld, Angle = angle,
            Intensity01 = missingHp01, Age = 0, MaxAge = 15 + (int)(15f * missingHp01), Seed = Main.rand.NextFloat(1f, 999f)
        };
        _exVfxCursor = (_exVfxCursor + 1) % MaxExVfx;

        SpawnParallaxNeedleWave(hitWorld, 10 + (int)(26f * missingHp01), 9f, 28f + 22f * missingHp01, new Color(245, 20, 52), Color.White, 0.90f, 7, 18, 1.05f + 0.55f * missingHp01);
        ParticleSystem.SpawnBurst(ExsanguineBloodSparkParticle, hitWorld, 8 + (int)(16f * missingHp01), 3.5f, 15f, 0.75f, 1.55f);
    }

    public static void SpawnExsanguineIFrameShatter(Vector2 playerWorld)
    {
        if (Main.dedServ) return;
        _exVfx[_exVfxCursor] = new ExsanguineVfx
        {
            Active = true, Kind = 3, WorldPos = playerWorld, Angle = 0f,
            Intensity01 = 1.0f, Age = 0, MaxAge = 22, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _exVfxCursor = (_exVfxCursor + 1) % MaxExVfx;
        SpawnParallaxNeedleWave(playerWorld, 22, 11f, 38f, Color.White, new Color(245, 24, 58), 0.89f, 8, 16, 1.25f);
    }

    public static void SpawnExsanguineBloodDrain(Vector2 playerWorld)
    {
        if (Main.dedServ) return;
        _exVfx[_exVfxCursor] = new ExsanguineVfx
        {
            Active = true, Kind = 4, WorldPos = playerWorld, Angle = 0f,
            Intensity01 = 0.8f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _exVfxCursor = (_exVfxCursor + 1) % MaxExVfx;
        ParticleSystem.SpawnBurst(ExsanguineBloodSparkParticle, playerWorld, 16, 3.5f, 14f, 0.75f, 1.55f);
    }

    internal static void ClearExsanguineVfx() => Array.Clear(_exVfx, 0, _exVfx.Length);

    internal static void UpdateExsanguineVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxExVfx; i++)
        {
            if (!_exVfx[i].Active) continue;
            _exVfx[i].Age++;
            if (_exVfx[i].Age >= _exVfx[i].MaxAge)
                _exVfx[i].Active = false;
        }
    }

    public static void DrawExsanguineChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float missingHp01, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f) return;
        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 30f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color pitchBlack = new(6, 0, 4);
        Color arterial = new(242, 16, 46);
        Color core = missingHp01 > 0.82f ? Color.White : new Color(255, 198, 206);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float scaleBoost = 1f + 0.75f * missingHp01;
        Lighting.AddLight(muzzleWorld, new Vector3(1.18f, 0.14f, 0.24f) * (0.45f + 0.85f * t * scaleBoost));

        sb.Draw(bloom, muzzle, null, Surface(pitchBlack, 0.82f * ease), 0f, bloom.Size() * 0.5f, (MathHelper.Lerp(18f, 58f, ease) * scaleBoost) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzle, null, Emission(arterial, (0.62f + 0.35f * missingHp01) * ease), 0f, bloom.Size() * 0.5f, (MathHelper.Lerp(22f, 72f, ease) * scaleBoost) / bloom.Width, SpriteEffects.None, 0f);

        Draw3DGyroscopeQuad(sb, DemonicRuneRing, muzzleWorld, MathHelper.Lerp(18f, 52f * scaleBoost, ease), time * (4.5f + 4.5f * missingHp01) + seed, 0.36f, 1.12f, aimAngle, arterial * (0.90f * t), true, view, passes: missingHp01 > 0.6f ? 2 : 1);

        if (missingHp01 > 0.45f)
            DrawSapphireRays(sb, muzzle, MathHelper.Lerp(44f, 155f * scaleBoost, ease), aimAngle + time * 1.6f, pitchBlack, arterial, core, (0.75f + 0.65f * missingHp01) * t, 1.60f, 0.16f, view);

        float rd = MathHelper.Lerp(78f * scaleBoost, 16f, ease);
        Vector2 s25 = new((rd * 0.34f) / shock.Width, rd / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(arterial, 0.94f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        sb.Draw(shock, muzzle, null, Emission(core, 0.86f * t), aimAngle, shock.Size() * 0.5f, s25 * 0.80f, SpriteEffects.None, 0f);

        // Кровавая шкала зарядки под арбалетом (при <=10% HP пульсирует ослепительно-белым!)
        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-20f, 30f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(pitchBlack, 0.90f), 0f, ribOrig, new Vector2(43f / ribbon.Width, 6.2f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(missingHp01 > 0.88f ? Color.White : arterial, 0.96f), 0f, ribOrig, new Vector2((40f * t) / ribbon.Width, 2.8f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawExsanguineBloodBolt(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, float missingHp01, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color pitchBlack = new(6, 0, 4);
        Color arterial = new(245, 16, 46);
        Color core = missingHp01 > 0.80f ? Color.White : new Color(255, 206, 214);
        float s = 1f + 0.45f * missingHp01;

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: 10.5f * s,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: arterial,
                coreGlowColor: core,
                opacity: 0.95f,
                darkAlpha: 0.86f,
                widthTaperPower: 1.46f,
                alphaFadePower: 1.68f,
                coreWidthRatio: 0.36f,
                headOverlapPx: 4f * s,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float len = 44f * s;
        float w = 7.8f * s;

        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.84f), 0f, bloom.Size() * 0.5f, (28f * s) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(arterial, 0.74f), 0f, bloom.Size() * 0.5f, (36f * s) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.48f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Emission(arterial, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 5f, null, Emission(core, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.84f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);

        if (missingHp01 > 0.50f && trailWorld.Length >= 4)
        {
            Vector2 tailSc = trailWorld[Math.Min(trailWorld.Length - 1, 6)] - Main.screenPosition;
            DrawUltraHDLightning(sb, tailSc, sc, MathF.Floor(Main.GlobalTimeWrappedHourly * 28f) + seed, 2.2f * s, 14f * s, 0.90f, pitchBlack, arterial, core, spawnBranches: missingHp01 > 0.82f);
        }
    }

    internal static void DrawAllExsanguineWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

        bool any = false;
        for (int i = 0; i < MaxExVfx; i++)
            if (_exVfx[i].Active) { any = true; break; }
        if (!any) return;

        float time = Main.GlobalTimeWrappedHourly;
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

        Color pitchBlack = new(6, 0, 4);
        Color arterial = new(245, 16, 46);
        Color pureWhite = Color.White;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxExVfx; i++)
        {
            ref readonly ExsanguineVfx v = ref _exVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;
            float s = 1f + 0.90f * v.Intensity01;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(18f, 112f * s, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                Lighting.AddLight(v.WorldPos, new Vector3(1.25f, 0.14f, 0.24f) * fade);
                sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.82f * fade), 0f, bloom.Size() * 0.5f, (d * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sc, null, Emission(arterial, 0.84f * fade), 0f, bloom.Size() * 0.5f, (d * 1.12f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(arterial, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                if (v.Intensity01 > 0.60f)
                    DrawSapphireRays(sb, sc, MathHelper.Lerp(56f, 195f * s, ease), v.Angle + p * 1.8f + v.Seed, pitchBlack, arterial, pureWhite, 1.22f * fade, 1.65f, 0.16f, view);
                DrawSharpCrossFlare(sc, v.Angle, p, 165f * s, 14f * s, pitchBlack, arterial, pureWhite, fade, 0.84f);
            }
            else if (v.Kind == 2)
            {
                if (v.Intensity01 > 0.65f)
                {
                    BurningShockwaveProfile w = ExsanguineLethalWave with { MaxRadiusPx = 155f * s, Seed = v.Seed };
                    DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.32f, transformMatrix: view);
                }
                DrawSeraphicRiftSlash(sc, v.Angle, p, MathHelper.Lerp(54f, 185f * s, ease), MathHelper.Lerp(32f * s, 5f, p), pitchBlack, arterial, arterial, pureWhite, fade);
                if (v.Intensity01 > 0.80f)
                    DrawSeraphicRiftSlash(sc, v.Angle + MathHelper.PiOver2, p, MathHelper.Lerp(48f, 165f * s, ease), MathHelper.Lerp(28f * s, 5f, p), pitchBlack, arterial, arterial, pureWhite, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, 165f * s, 15f * s, pitchBlack, arterial, pureWhite, fade, 0.88f);
            }
            else if (v.Kind == 3)
            {
                // Разлом отменённых i-frames (резкая бело-багровая вспышка и крест!)
                float d = MathHelper.Lerp(24f, 165f, ease);
                sb.Draw(shock, sc, null, Emission(pureWhite, 0.96f * fade), p * 2.5f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSeraphicRiftSlash(sc, MathHelper.PiOver4, p, MathHelper.Lerp(56f, 175f, ease), MathHelper.Lerp(28f, 5f, p), pitchBlack, arterial, pureWhite, pureWhite, fade);
                DrawSeraphicRiftSlash(sc, -MathHelper.PiOver4, p, MathHelper.Lerp(56f, 175f, ease), MathHelper.Lerp(28f, 5f, p), pitchBlack, arterial, pureWhite, pureWhite, fade);
            }
            else if (v.Kind == 4)
            {
                float d = MathHelper.Lerp(18f, 96f, ease);
                sb.Draw(shock, sc, null, Emission(arterial, 0.88f * fade), p * 2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
            }
        }

        sb.End();
    }
}

public sealed class ExsanguineVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawExAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawExAfterProjectiles;
        EffectDrawing.ClearExsanguineVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearExsanguineVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateExsanguineVfx();

    private static void DrawExAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllExsanguineWorldVfx(Main.spriteBatch);
    }
}
