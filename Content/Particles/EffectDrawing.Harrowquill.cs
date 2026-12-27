#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle HarrowquillBloodSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(8, 0, 6),
        MainColor = new Color(245, 22, 68),
        CoreColor = new Color(255, 224, 232),
        AlignToVelocity = false,
        AngularVelocity = 0.18f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.92f
    };

    private static readonly BurningShockwaveProfile HarrowquillPopWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 230, 238),
        MidColor = new Color(245, 24, 72),
        TrailColor = new Color(18, 2, 10),
        StartRadiusPx = 14f,
        MaxRadiusPx = 162f,
        EdgeThicknessPx = 16f,
        TrailLengthPx = 68f,
        EdgeJaggednessPx = 16f,
        NoiseFrequency = 9.0f,
        TrailTurbulence = 0.72f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.35f
    };

    private struct HarrowquillVfx
    {
        public bool Active;
        public byte Kind; // 1 = FanMuzzle, 2 = QuillDetonation150
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxHarrowVfx = 64;
    private static readonly HarrowquillVfx[] _harrowVfx = new HarrowquillVfx[MaxHarrowVfx];
    private static int _harrowVfxCursor;

    public static void SpawnHarrowquillFanMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ)
            return;

        _harrowVfx[_harrowVfxCursor] = new HarrowquillVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 48f, Age = 0, MaxAge = 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _harrowVfxCursor = (_harrowVfxCursor + 1) % MaxHarrowVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 10, 8f, 24f, new Color(245, 22, 68), Color.White, 0.89f, 7, 13, 0.95f, coneAngle: aimAngle, coneSpread: 0.75f);
    }

    public static void SpawnHarrowquillDetonation(Vector2 epicenterWorld, float radiusPx = 150f)
    {
        if (Main.dedServ)
            return;

        _harrowVfx[_harrowVfxCursor] = new HarrowquillVfx
        {
            Active = true, Kind = 2, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _harrowVfxCursor = (_harrowVfxCursor + 1) % MaxHarrowVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 14, 9f, 28f, new Color(245, 22, 68), new Color(255, 224, 232), 0.89f, 7, 15, 1.10f);
        ParticleSystem.SpawnBurst(HarrowquillBloodSparkParticle, epicenterWorld, 10, 3f, 12f, 0.75f, 1.40f);
    }

    internal static void ClearHarrowquillVfx() => Array.Clear(_harrowVfx, 0, _harrowVfx.Length);

    internal static void UpdateHarrowquillVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxHarrowVfx; i++)
        {
            if (!_harrowVfx[i].Active) continue;
            _harrowVfx[i].Age++;
            if (_harrowVfx[i].Age >= _harrowVfx[i].MaxAge)
                _harrowVfx[i].Active = false;
        }
    }

    public static void DrawHarrowquillChargeVfx(SpriteBatch sb, Vector2 bowWorld, float aimAngle, float charge01)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzle = bowWorld - Main.screenPosition + fwd * 24f;

        Color pitchBlack = new(8, 0, 6);
        Color crimson = new(245, 22, 68);
        Color core = new(255, 226, 236);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        sb.Draw(bloom, muzzle, null, Emission(crimson, 0.56f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 48f, ease) / bloom.Width, SpriteEffects.None, 0f);
        float ringD = MathHelper.Lerp(64f, 18f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(crimson, 0.90f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        // Тонкий веерный превью-телеграф из 5 линий (сразу показывает разлёт веера!)
        for (int k = -2; k <= 2; k++)
        {
            float a = aimAngle + k * 0.105f;
            sb.Draw(ribbon, muzzle, null, Emission(k == 0 ? core : crimson, 0.30f * t), a, ribOrig, new Vector2((140f + 120f * t) / ribbon.Width, 2.0f / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 barPos = bowWorld - Main.screenPosition + new Vector2(-16f, 30f);
        sb.Draw(ribbon, barPos, null, Surface(pitchBlack, 0.86f), 0f, ribOrig, new Vector2(32f / ribbon.Width, 4.8f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(crimson, 0.96f), 0f, ribOrig, new Vector2((32f * t) / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawHarrowquillArrow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isStuck,
        float pulse01,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(6, 0, 5);
        Color crimson = new(245, 22, 68);
        Color core = new(255, 228, 236);

        if (!isStuck && trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: headWorld,
                trailWorld: trailWorld,
                maxWidthPx: 13f,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: crimson,
                coreGlowColor: core,
                opacity: 0.80f,
                darkAlpha: 0.72f,
                widthTaperPower: 1.50f,
                alphaFadePower: 1.80f,
                coreWidthRatio: 0.32f,
                headOverlapPx: 5f,
                transformMatrix: view
            );
        }

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;

        float len = isStuck ? 42f : 48f;
        float w = isStuck ? 7.8f : 8.2f;

        if (isStuck)
        {
            float p = 0.65f + 0.35f * pulse01;
            sb.Draw(bloom, headScreen, null, Surface(pitchBlack, 0.72f), 0f, bloom.Size() * 0.5f, (30f * p) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, headScreen, null, Emission(crimson, 0.55f * p), 0f, bloom.Size() * 0.5f, (34f * p) / bloom.Width, SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, headScreen + fwd * 3f, null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.15f) / diamond.Width, (w * 1.52f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 3f, null, Emission(crimson, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 5f, null, Emission(core, 0.96f), angle, star.Size() * 0.5f, new Vector2((len * 0.78f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllHarrowquillWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxHarrowVfx; i++)
            if (_harrowVfx[i].Active) { any = true; break; }
        if (!any) return;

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

        Color pitchBlack = new(6, 0, 5);
        Color crimson = new(245, 22, 68);
        Color core = new(255, 228, 236);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxHarrowVfx; i++)
        {
            ref readonly HarrowquillVfx v = ref _harrowVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(14f, v.RadiusPx * 1.9f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(crimson, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.1f, 8.5f, pitchBlack, crimson, core, fade, 0.70f);
            }
            else if (v.Kind == 2)
            {
                BurningShockwaveProfile w = HarrowquillPopWave with { MaxRadiusPx = v.RadiusPx * 1.10f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.15f, transformMatrix: view);
                sb.Draw(bloom, sc, null, Emission(crimson, 0.56f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.25f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.45f, 14f, pitchBlack, crimson, core, fade, 0.84f);
            }
        }

        sb.End();
    }
}

public sealed class HarrowquillVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawHarrowAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawHarrowAfterProjectiles;
        EffectDrawing.ClearHarrowquillVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearHarrowquillVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateHarrowquillVfx();

    private static void DrawHarrowAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllHarrowquillWorldVfx(Main.spriteBatch);
    }
}
