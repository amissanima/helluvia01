#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static readonly BurningShockwaveProfile SightbreakerBlastWave = BurningShockwaveProfile.SeraphicGold with
    {
        CoreColor = new Color(255, 246, 212),
        MidColor = new Color(255, 134, 32),
        TrailColor = new Color(186, 24, 18),
        StartRadiusPx = 14f,
        MaxRadiusPx = 165f,
        EdgeThicknessPx = 16f,
        TrailLengthPx = 68f,
        EdgeJaggednessPx = 14f,
        NoiseFrequency = 8.8f,
        TrailTurbulence = 0.65f,
        FlowSpeed = 4.4f,
        ExpandEasePower = 2.35f
    };

    private struct SightbreakerTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = TargetShatter, 2 = Ricochet150Blast, 3 = LmbMuzzleShot
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxSightbreakerVfx = 48;
    private static readonly SightbreakerTransientVfx[] _sightbreakerVfx = new SightbreakerTransientVfx[MaxSightbreakerVfx];
    private static int _sightbreakerVfxCursor;

    public static void SpawnSightbreakerTargetShatter(Vector2 targetWorld, float ricochetAngle)
    {
        if (Main.dedServ)
            return;

        _sightbreakerVfx[_sightbreakerVfxCursor] = new SightbreakerTransientVfx
        {
            Active = true, Kind = 1, WorldPos = targetWorld, Angle = ricochetAngle,
            RadiusPx = 64f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _sightbreakerVfxCursor = (_sightbreakerVfxCursor + 1) % MaxSightbreakerVfx;
    }

    public static void SpawnSightbreakerExplosion(Vector2 epicenterWorld, float radiusPx = 150f)
    {
        if (Main.dedServ)
            return;

        _sightbreakerVfx[_sightbreakerVfxCursor] = new SightbreakerTransientVfx
        {
            Active = true, Kind = 2, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 22, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _sightbreakerVfxCursor = (_sightbreakerVfxCursor + 1) % MaxSightbreakerVfx;
    }

    public static void SpawnSightbreakerLmbShot(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ)
            return;

        _sightbreakerVfx[_sightbreakerVfxCursor] = new SightbreakerTransientVfx
        {
            Active = true, Kind = 3, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 30f, Age = 0, MaxAge = 10, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _sightbreakerVfxCursor = (_sightbreakerVfxCursor + 1) % MaxSightbreakerVfx;

        Vector2 dir = aimAngle.ToRotationVector2();
        for (int i = 0; i < 4; i++)
        {
            Vector2 v = dir.RotatedBy(Main.rand.NextFloat(-0.55f, 0.55f)) * Main.rand.NextFloat(4.5f, 10f);
            ParticleSystem.Spawn(
                TartarusEmberParticle,
                muzzleWorld + dir * 4f,
                v,
                scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                lifetimeOverride: Main.rand.Next(8, 14)
            );
        }
    }

    internal static void ClearSightbreakerVfx() => Array.Clear(_sightbreakerVfx, 0, _sightbreakerVfx.Length);

    internal static void UpdateSightbreakerVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxSightbreakerVfx; i++)
        {
            if (!_sightbreakerVfx[i].Active) continue;
            _sightbreakerVfx[i].Age++;
            if (_sightbreakerVfx[i].Age >= _sightbreakerVfx[i].MaxAge)
                _sightbreakerVfx[i].Active = false;
        }
    }

    public static void DrawSightbreakerArrow(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isEmpowered,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color darkBg = new(24, 8, 6);
        Color crimson = new(238, 42, 28);
        Color amberGold = new(255, 192, 68);
        Color hotCore = new(255, 248, 220);

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: isEmpowered ? 13.5f : 9.0f,
            darkOutlineColor: darkBg,
            primaryGlowColor: isEmpowered ? amberGold : crimson,
            coreGlowColor: hotCore,
            opacity: isEmpowered ? 0.90f : 0.76f,
            darkAlpha: 0.62f,
            widthTaperPower: 1.50f,
            alphaFadePower: 1.80f,
            coreWidthRatio: 0.34f,
            headOverlapPx: 3.5f,
            transformMatrix: view
        );

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;

        float len = isEmpowered ? 46f : 36f;
        float w = isEmpowered ? 7.8f : 5.8f;

        sb.Draw(bloom, headScreen, null, Emission(isEmpowered ? amberGold : crimson, isEmpowered ? 0.64f : 0.40f), 0f, bloom.Size() * 0.5f, (isEmpowered ? 34f : 22f) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(diamond, headScreen + fwd * 3f, null, Surface(darkBg, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.46f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 3f, null, Emission(isEmpowered ? amberGold : crimson, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 4f, null, Emission(hotCore, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.80f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawSightbreakerRmbLockLines(
        SpriteBatch sb,
        Vector2 muzzleWorld,
        ReadOnlySpan<(int id, Vector2 worldPos)> lockedTargets,
        float prep01)
    {
        if (Main.dedServ || lockedTargets.Length == 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(prep01, 0f, 1f);
        float tension = t * t;
        Vector2 muzzleScreen = muzzleWorld - Main.screenPosition;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Color darkBg = new(24, 6, 4);
        Color crimson = new(242, 46, 32);
        Color amberGold = new(255, 198, 72);
        Color whiteCore = new(255, 248, 224);

        float nodeD = MathHelper.Lerp(20f, 68f, t);
        float convergeRingD = MathHelper.Lerp(84f, 22f, t);
        sb.Draw(bloom, muzzleScreen, null, Surface(darkBg, 0.65f * t), 0f, bloom.Size() * 0.5f, (nodeD * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzleScreen, null, Emission(crimson, 0.45f + 0.45f * tension), 0f, bloom.Size() * 0.5f, (nodeD * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzleScreen, null, Emission(amberGold, 0.35f + 0.58f * tension), 0f, bloom.Size() * 0.5f, (nodeD * 0.68f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, muzzleScreen, null, Emission(Color.Lerp(crimson, amberGold, t), 0.72f + 0.28f * t), time * (4f + 8f * t), shock.Size() * 0.5f, convergeRingD / shock.Width, SpriteEffects.None, 0f);
        if (t > 0.45f)
        {
            float glint = (t - 0.45f) / 0.55f;
            DrawSymmetricStar(sb, muzzleScreen, MathHelper.Lerp(24f, 76f, glint), MathHelper.Lerp(3f, 8.5f, glint), amberGold, 0.95f * glint);
        }

        for (int i = 0; i < lockedTargets.Length; i++)
        {
            Vector2 tScreen = lockedTargets[i].worldPos - Main.screenPosition;
            Vector2 d = tScreen - muzzleScreen;
            float len = d.Length();
            if (len < 8f) continue;

            float rot = d.ToRotation();
            Vector2 dir = d / len;
            Vector2 perp = new(-dir.Y, dir.X);

            float jitterAmp = tension * 2.4f * MathF.Sin(time * 95f + i * 2.3f);
            Vector2 startPt = muzzleScreen + perp * (jitterAmp * 0.35f);

            float outerW = MathHelper.Lerp(2.8f, 11.5f, tension);
            float coreW = MathHelper.Lerp(1.0f, 3.8f, tension);
            float alpha = MathHelper.Lerp(0.24f, 0.96f, t);

            Color beamCol = Color.Lerp(crimson, amberGold, tension);
            sb.Draw(ribbon, startPt, null, Emission(beamCol, alpha * 0.72f), rot, ribOrig, new Vector2(len / ribbon.Width, outerW / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, startPt, null, Emission(whiteCore, alpha * (0.45f + 0.55f * tension)), rot, ribOrig, new Vector2(len / ribbon.Width, coreW / ribbon.Height), SpriteEffects.None, 0f);

            float pulsePhase = (time * (2.2f + 2.4f * t) + i * 0.27f) % 1f;
            Vector2 pulsePos = Vector2.Lerp(muzzleScreen, tScreen, pulsePhase);
            sb.Draw(diamond, pulsePos, null, Emission(whiteCore, 0.88f * alpha), rot, diamond.Size() * 0.5f, new Vector2(MathHelper.Lerp(16f, 34f, t) / diamond.Width, MathHelper.Lerp(3.5f, 7.5f, t) / diamond.Height), SpriteEffects.None, 0f);

            float lockD = MathHelper.Lerp(128f, 44f, t);
            sb.Draw(shock, tScreen, null, Emission(Color.Lerp(crimson, amberGold, t), 0.45f + 0.55f * t), time * (4f + 6f * t) + i, shock.Size() * 0.5f, lockD / shock.Width, SpriteEffects.None, 0f);
            if (t > 0.72f)
            {
                float fin = (t - 0.72f) / 0.28f;
                sb.Draw(star, tScreen, null, Emission(whiteCore, 0.92f * fin), rot, star.Size() * 0.5f, new Vector2((64f * fin) / star.Width, 3.8f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, tScreen, null, Emission(amberGold, 0.90f * fin), rot + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((64f * fin) / star.Width, 3.8f / star.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawCombatTargetReticle(SpriteBatch sb, in SightbreakerTargetPlayer.ActiveCombatTarget t, float time)
    {
        float open = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t.Age / 10f, 0f, 1f));
        float remFade = Math.Clamp((t.MaxAge - t.Age) / 24f, 0f, 1f);
        float alpha = open * remFade;
        if (alpha <= 0.02f) return;

        Vector2 c = t.WorldPos - Main.screenPosition;
        float pulse = 0.94f + 0.06f * MathF.Sin(time * 9f + t.Seed);
        float r = 34f * MathHelper.Lerp(1.45f, 1.0f, open) * pulse;

        Color darkBg = new(18, 6, 6);
        Color crimson = new(242, 44, 34);
        Color amberGold = new(255, 198, 72);
        Color hotCore = new(255, 246, 218);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        sb.Draw(bloom, c, null, Surface(darkBg, 0.58f * alpha), 0f, bloom.Size() * 0.5f, (r * 2.4f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, c, null, Emission(crimson, 0.34f * alpha), 0f, bloom.Size() * 0.5f, (r * 2.5f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, c, null, Emission(crimson, 0.92f * alpha), time * 1.6f + t.Seed, shock.Size() * 0.5f, (r * 2.10f) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, c, null, Emission(amberGold, 0.88f * alpha), -time * 2.2f - t.Seed, shock.Size() * 0.5f, (r * 1.25f) / shock.Width, SpriteEffects.None, 0f);

        for (int k = 0; k < 4; k++)
        {
            float a = k * MathHelper.PiOver2 + MathF.Sin(time * 1.4f + t.Seed) * 0.08f;
            Vector2 tickPos = c + a.ToRotationVector2() * (r * 0.98f);
            sb.Draw(diamond, tickPos, null, Surface(darkBg, 0.95f * alpha), a, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 6.2f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, tickPos, null, Emission(amberGold, 0.96f * alpha), a, diamond.Size() * 0.5f, new Vector2(14f / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(star, c, null, Emission(hotCore, 0.95f * alpha), 0f, star.Size() * 0.5f, new Vector2(26f / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, c, null, Emission(hotCore, 0.95f * alpha), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(26f / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllSightbreakerWorldVfx(SpriteBatch sb)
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

        if (Main.LocalPlayer.active && Main.LocalPlayer.TryGetModPlayer(out SightbreakerTargetPlayer stp))
        {
            var targets = stp.Targets;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i].Active)
                    DrawCombatTargetReticle(sb, in targets[i], time);
            }
        }

        Color darkBg = new(18, 5, 4);
        Color crimson = new(242, 44, 34);
        Color amberGold = new(255, 198, 72);
        Color hotCore = new(255, 246, 218);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxSightbreakerVfx; i++)
        {
            ref readonly SightbreakerTransientVfx v = ref _sightbreakerVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(28f, v.RadiusPx * 2.2f, ease);
                sb.Draw(shock, sc, null, Emission(amberGold, 0.94f * fade), 0f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.4f, 12f, darkBg, amberGold, hotCore, fade, 0.82f);
            }
            else if (v.Kind == 2)
            {
                BurningShockwaveProfile wave = SightbreakerBlastWave with { MaxRadiusPx = v.RadiusPx * 1.12f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.15f, transformMatrix: view);
                sb.Draw(bloom, sc, null, Emission(crimson, 0.58f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.35f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.78f * ease, p, v.Seed, 10, darkBg, crimson, amberGold, 0.90f * fade);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.45f, 14f, darkBg, amberGold, hotCore, fade, 0.78f);
            }
            else if (v.Kind == 3)
            {
                float d = MathHelper.Lerp(12f, v.RadiusPx * 1.75f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Emission(amberGold, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.2f, 6.2f, darkBg, crimson, hotCore, fade * 0.92f, 0.65f);
            }
        }

        sb.End();
    }
}

public sealed class SightbreakerVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawSightbreakerAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawSightbreakerAfterProjectiles;
        EffectDrawing.ClearSightbreakerVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearSightbreakerVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateSightbreakerVfx();

    private static void DrawSightbreakerAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllSightbreakerWorldVfx(Main.spriteBatch);
    }
}
