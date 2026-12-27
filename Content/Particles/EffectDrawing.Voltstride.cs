#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static readonly BurningShockwaveProfile VoltstrideShockWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = Color.White,
        MidColor = new Color(82, 226, 255),
        TrailColor = new Color(24, 108, 235),
        StartRadiusPx = 14f,
        MaxRadiusPx = 158f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 74f,
        EdgeJaggednessPx = 18f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.72f,
        FlowSpeed = 5.0f,
        ExpandEasePower = 2.35f
    };

    private struct VoltstrideVfx
    {
        public bool Active;
        public byte Kind; // 1 = DashArc, 2 = StormBoltMuzzle, 3 = StormBoltImpact, 4 = LmbElectricMuzzle
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxVoltVfx = 44;
    private static readonly VoltstrideVfx[] _voltVfx = new VoltstrideVfx[MaxVoltVfx];
    private static int _voltVfxCursor;

    public static void SpawnVoltstrideLmbMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _voltVfx[_voltVfxCursor] = new VoltstrideVfx
        {
            Active = true, Kind = 4, StartWorld = muzzleWorld, Angle = aimAngle,
            RadiusPx = 64f, Age = 0, MaxAge = 13, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _voltVfxCursor = (_voltVfxCursor + 1) % MaxVoltVfx;
        SpawnParallaxNeedleWave(muzzleWorld, 14, 10f, 32f, new Color(78, 224, 255), Color.White, 0.89f, 7, 15, 1.15f, coneAngle: aimAngle, coneSpread: 0.78f);
        ParticleSystem.SpawnBurst(StormNeedleParticle, muzzleWorld, 9, 3.5f, 13f, 0.65f, 1.25f);
        ParticleSystem.SpawnBurst(StormStarParticle, muzzleWorld, 6, 2.5f, 10f, 0.60f, 1.15f);
    }

    public static void DrawVoltstrideChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float seed)
    {
        if (Main.dedServ || charge01 <= 0.01f) return;
        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        Vector2 muzzleWorld = crossbowWorld + fwd * 28f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color deepBlue = new(14, 48, 128);
        Color cyan = new(78, 224, 255);
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(0.32f, 0.95f, 1.28f) * (0.45f + 0.55f * t));

        sb.Draw(bloom, muzzle, null, Emission(cyan, 0.62f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 52f, ease) / bloom.Width, SpriteEffects.None, 0f);
        float ringD = MathHelper.Lerp(64f, 16f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(cyan, 0.92f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        float snap = MathF.Floor(time * 24f);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 prong = muzzle - fwd * 12f + perp * (s * 24f);
            DrawPureWhiteStormLightning(sb, prong, muzzle, 4, 8f, 1.7f * t, cyan, snap * 7.3f + s * 13f + seed, withFork: false, opacity: 0.90f * t);
        }

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-16f, 28f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(deepBlue, 0.88f), 0f, ribOrig, new Vector2(35f / ribbon.Width, 5.5f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(cyan, 0.96f), 0f, ribOrig, new Vector2((32f * t) / ribbon.Width, 2.5f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void SpawnVoltstrideDashArc(Vector2 startWorld, Vector2 endWorld)
    {
        if (Main.dedServ) return;
        _voltVfx[_voltVfxCursor] = new VoltstrideVfx
        {
            Active = true, Kind = 1, StartWorld = startWorld, EndWorld = endWorld,
            Angle = (endWorld - startWorld).ToRotation(), RadiusPx = 90f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _voltVfxCursor = (_voltVfxCursor + 1) % MaxVoltVfx;
        SpawnParallaxNeedleWave(startWorld, 16, 10f, 34f, new Color(78, 224, 255), Color.White, 0.89f, 7, 15, 1.15f);
    }

    public static void SpawnVoltstrideStormMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _voltVfx[_voltVfxCursor] = new VoltstrideVfx
        {
            Active = true, Kind = 2, StartWorld = muzzleWorld, Angle = aimAngle,
            RadiusPx = 88f, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _voltVfxCursor = (_voltVfxCursor + 1) % MaxVoltVfx;
        SpawnParallaxNeedleWave(muzzleWorld, 18, 12f, 38f, new Color(78, 224, 255), Color.White, 0.90f, 8, 16, 1.25f, coneAngle: aimAngle, coneSpread: 0.72f);
    }

    public static void SpawnVoltstrideStormImpact(Vector2 hitWorld, float radiusPx = 140f)
    {
        if (Main.dedServ) return;
        _voltVfx[_voltVfxCursor] = new VoltstrideVfx
        {
            Active = true, Kind = 3, StartWorld = hitWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _voltVfxCursor = (_voltVfxCursor + 1) % MaxVoltVfx;
        SpawnParallaxNeedleWave(hitWorld, 18, 10f, 34f, new Color(78, 224, 255), Color.White, 0.90f, 8, 16, 1.22f);
        ParticleSystem.SpawnBurst(StormStarParticle, hitWorld, 10, 3f, 13f, 0.70f, 1.40f);
    }

    internal static void ClearVoltstrideVfx() => Array.Clear(_voltVfx, 0, _voltVfx.Length);

    internal static void UpdateVoltstrideVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxVoltVfx; i++)
        {
            if (!_voltVfx[i].Active) continue;
            _voltVfx[i].Age++;
            if (_voltVfx[i].Age >= _voltVfx[i].MaxAge)
                _voltVfx[i].Active = false;
        }
    }

    public static void DrawVoltstrideBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isStormBolt,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color deepBlue = new(14, 48, 128);
        Color cyan = new(78, 224, 255);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: isStormBolt ? 16f : 8.5f,
                darkOutlineColor: deepBlue,
                primaryGlowColor: cyan,
                coreGlowColor: Color.White,
                opacity: isStormBolt ? 0.94f : 0.84f,
                darkAlpha: 0.65f,
                widthTaperPower: 1.48f,
                alphaFadePower: 1.72f,
                coreWidthRatio: 0.36f,
                headOverlapPx: isStormBolt ? 5f : 3f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;

        float len = isStormBolt ? 58f : 34f;
        float w = isStormBolt ? 10.0f : 5.6f;

        sb.Draw(bloom, sc, null, Emission(cyan, isStormBolt ? 0.68f : 0.40f), 0f, bloom.Size() * 0.5f, (isStormBolt ? 40f : 22f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Surface(deepBlue, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Emission(cyan, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 4f, null, Emission(Color.White, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.84f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);

        if (isStormBolt && trailWorld.Length >= 4)
        {
            Vector2 tailSc = trailWorld[Math.Min(trailWorld.Length - 1, 5)] - Main.screenPosition;
            DrawPureWhiteStormLightning(sb, tailSc, sc, 5, 10f, 2.1f, cyan, MathF.Floor(Main.GlobalTimeWrappedHourly * 30f) + seed, withFork: false, opacity: 0.90f);
        }
    }

    internal static void DrawAllVoltstrideWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;
        bool any = false;
        for (int i = 0; i < MaxVoltVfx; i++)
            if (_voltVfx[i].Active) { any = true; break; }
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

        Color deepBlue = new(14, 48, 128);
        Color cyan = new(78, 224, 255);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxVoltVfx; i++)
        {
            ref readonly VoltstrideVfx v = ref _voltVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sA = v.StartWorld - Main.screenPosition;

            if (v.Kind == 1)
            {
                Vector2 sB = v.EndWorld - Main.screenPosition;
                DrawPureWhiteStormLightning(sb, sA, sB, 8, 22f, 4.2f * fade, cyan, MathF.Floor(time * 28f) + v.Seed, withFork: true, opacity: fade);
                DrawPureWhiteStormLightning(sb, sA, sB, 6, 14f, 2.4f * fade, new Color(138, 240, 255), MathF.Floor(time * 28f) + v.Seed + 19f, withFork: false, opacity: 0.85f * fade);
                DrawSharpCrossFlare(sA, v.Angle, p, 130f, 11f, deepBlue, cyan, Color.White, fade, 0.72f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(18f, v.RadiusPx * 1.9f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sA, null, Emission(cyan, 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sA, v.Angle, p, v.RadiusPx * 2.1f, 14f, deepBlue, cyan, Color.White, fade, 0.78f);
            }
            else if (v.Kind == 3)
            {
                BurningShockwaveProfile w = VoltstrideShockWave with { MaxRadiusPx = v.RadiusPx * 1.12f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in w, opacity: 1.22f, transformMatrix: view);
                sb.Draw(bloom, sA, null, Emission(cyan, 0.65f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.35f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sA, 0f, p, v.RadiusPx * 1.65f, 16f, deepBlue, cyan, Color.White, fade, 0.88f);
            }
            else if (v.Kind == 4)
            {
                float d = MathHelper.Lerp(16f, v.RadiusPx * 1.9f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(bloom, sA, null, Emission(cyan, 0.72f * fade), 0f, bloom.Size() * 0.5f, (d * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(cyan, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(Color.White, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.78f, SpriteEffects.None, 0f);

                for (int k = 0; k < 3; k++)
                {
                    float a = v.Angle + (k - 1) * 0.48f;
                    DrawPureWhiteStormLightning(sb, sA, sA + a.ToRotationVector2() * MathHelper.Lerp(32f, 92f, ease), 5, 14f, 2.4f * fade, cyan, MathF.Floor(time * 28f) + v.Seed + k * 19f, withFork: k == 1, opacity: fade);
                }
                DrawSharpCrossFlare(sA, v.Angle, p, v.RadiusPx * 2.15f, 12f, deepBlue, cyan, Color.White, fade, 0.78f);
            }
        }

        sb.End();
    }
}

public sealed class VoltstrideVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawVoltAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawVoltAfterProjectiles;
        EffectDrawing.ClearVoltstrideVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearVoltstrideVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateVoltstrideVfx();

    private static void DrawVoltAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllVoltstrideWorldVfx(Main.spriteBatch);
    }
}
