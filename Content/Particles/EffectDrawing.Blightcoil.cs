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
    public static readonly ParticleSystemStyle BlightcoilBloodDropParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(14, 1, 5),
        MainColor = new Color(214, 14, 44),
        CoreColor = new Color(255, 178, 188),
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle BlightcoilBloodNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 0, 4),
        MainColor = new Color(228, 16, 48),
        CoreColor = new Color(255, 206, 214),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 5.4f
    };

    private static readonly BurningShockwaveProfile BlightcoilInjectionWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 206, 212),
        MidColor = new Color(208, 14, 42),
        TrailColor = new Color(14, 0, 6),
        StartRadiusPx = 16f,
        MaxRadiusPx = 215f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 104f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.82f,
        FlowSpeed = 4.8f,
        ExpandEasePower = 2.30f
    };

    private struct BlightcoilVfx
    {
        public bool Active;
        public byte Kind; // 1 = WeakspotPop, 2 = InjectionStart, 3 = InjectionHealEnd, 4 = LaserHit, 5 = LmbMuzzleShot, 6 = PinpointLaserBeam
        public bool HitTarget;
        public Vector2 WorldPos;
        public Vector2 EndWorldPos;
        public float Angle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxBlightVfx = 64;
    private static readonly BlightcoilVfx[] _blightVfx = new BlightcoilVfx[MaxBlightVfx];
    private static int _blightVfxCursor;

    public static void SpawnBlightcoilLmbMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ)
            return;

        _blightVfx[_blightVfxCursor] = new BlightcoilVfx
        {
            Active = true, Kind = 5, WorldPos = muzzleWorld, Angle = aimAngle, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _blightVfxCursor = (_blightVfxCursor + 1) % MaxBlightVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 16, 10f, 34f, new Color(224, 16, 48), new Color(255, 218, 224), 0.89f, 8, 16, 1.18f, coneAngle: aimAngle, coneSpread: 0.78f);
        SpawnParallaxNeedleWave(muzzleWorld, 10, 8f, 24f, new Color(14, 0, 6), new Color(214, 16, 44), 0.89f, 7, 14, 0.98f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.05f);
        ParticleSystem.SpawnBurst(BlightcoilBloodDropParticle, muzzleWorld, 12, 3.2f, 13f, 0.75f, 1.45f);
        ParticleSystem.SpawnBurst(BlightcoilBloodNeedleParticle, muzzleWorld, 8, 4.0f, 15f, 0.75f, 1.35f);
    }

    public static void SpawnBlightcoilWeakspotPop(Vector2 spotWorld)
    {
        if (Main.dedServ)
            return;
        _blightVfx[_blightVfxCursor] = new BlightcoilVfx
        {
            Active = true, Kind = 1, WorldPos = spotWorld, Angle = 0f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _blightVfxCursor = (_blightVfxCursor + 1) % MaxBlightVfx;
        SpawnParallaxNeedleWave(spotWorld, 18, 10f, 34f, new Color(230, 18, 52), new Color(255, 222, 228), 0.89f, 8, 16, 1.18f);
        ParticleSystem.SpawnBurst(BlightcoilBloodDropParticle, spotWorld, 14, 3.5f, 14f, 0.75f, 1.45f);
    }

    public static void SpawnBlightcoilInjectionBurst(Vector2 playerWorld, bool isFinishHeal)
    {
        if (Main.dedServ)
            return;
        _blightVfx[_blightVfxCursor] = new BlightcoilVfx
        {
            Active = true, Kind = isFinishHeal ? (byte)3 : (byte)2, WorldPos = playerWorld, Angle = 0f, Age = 0, MaxAge = 26, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _blightVfxCursor = (_blightVfxCursor + 1) % MaxBlightVfx;
        SpawnParallaxNeedleWave(playerWorld, 24, 11f, 40f, isFinishHeal ? new Color(98, 255, 164) : new Color(230, 16, 48), Color.White, 0.90f, 9, 18, 1.35f);
        ParticleSystem.SpawnBurst(BlightcoilBloodDropParticle, playerWorld, 20, 4f, 16f, 0.85f, 1.65f);
    }

    public static void SpawnBlightcoilLaserHit(Vector2 hitWorld, float angle)
    {
        if (Main.dedServ)
            return;
        _blightVfx[_blightVfxCursor] = new BlightcoilVfx
        {
            Active = true, Kind = 4, WorldPos = hitWorld, Angle = angle, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _blightVfxCursor = (_blightVfxCursor + 1) % MaxBlightVfx;
        SpawnParallaxNeedleWave(hitWorld, 16, 10f, 36f, new Color(228, 16, 48), new Color(255, 218, 226), 0.89f, 7, 15, 1.25f);
        ParticleSystem.SpawnBurst(BlightcoilBloodDropParticle, hitWorld, 12, 3.5f, 14f, 0.75f, 1.45f);
    }

    public static void SpawnBlightcoilPinpointBeam(Vector2 startWorld, Vector2 endWorld, float angle, bool hitTarget)
    {
        if (Main.dedServ)
            return;
        _blightVfx[_blightVfxCursor] = new BlightcoilVfx
        {
            Active = true, Kind = 6, HitTarget = hitTarget, WorldPos = startWorld, EndWorldPos = endWorld,
            Angle = angle, Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _blightVfxCursor = (_blightVfxCursor + 1) % MaxBlightVfx;

        SpawnParallaxNeedleWave(startWorld, 14, 10f, 32f, new Color(236, 18, 52), new Color(255, 224, 230), 0.89f, 7, 14, 1.12f, coneAngle: angle + MathHelper.Pi, coneSpread: 0.95f);
        Vector2 dir = angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        for (int k = 0; k < 10; k++)
        {
            float frac = Main.rand.NextFloat(0.05f, 0.95f);
            Vector2 pt = Vector2.Lerp(startWorld, endWorld, frac);
            float side = Main.rand.NextBool() ? 1f : -1f;
            ParticleSystem.Spawn(
                k % 2 == 0 ? BlightcoilBloodNeedleParticle : BlightcoilBloodDropParticle,
                pt + Main.rand.NextVector2Circular(8f, 8f),
                dir * Main.rand.NextFloat(3f, 10f) + perp * (side * Main.rand.NextFloat(2.5f, 8f)),
                scaleMult: Main.rand.NextFloat(0.65f, 1.35f),
                lifetimeOverride: Main.rand.Next(10, 17)
            );
        }
    }

    internal static void ClearBlightcoilVfx() => Array.Clear(_blightVfx, 0, _blightVfx.Length);

    internal static void UpdateBlightcoilVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxBlightVfx; i++)
        {
            if (!_blightVfx[i].Active) continue;
            _blightVfx[i].Age++;
            if (_blightVfx[i].Age >= _blightVfx[i].MaxAge)
                _blightVfx[i].Active = false;
        }
    }

    public static void DrawBlightcoilLmbChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 28f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color pitchClot = new(12, 0, 5);
        Color burgundy = new(215, 16, 46);
        Color paleSinew = new(255, 206, 214);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(0.95f, 0.10f, 0.22f) * (0.45f + 0.65f * t));

        sb.Draw(bloom, muzzle, null, Surface(pitchClot, 0.72f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 54f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzle, null, Emission(burgundy, 0.68f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(22f, 62f, ease) / bloom.Width, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(78f, 18f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Surface(pitchClot, 0.85f * t), aimAngle, shock.Size() * 0.5f, s25 * 1.12f, SpriteEffects.None, 0f);
        sb.Draw(shock, muzzle, null, Emission(burgundy, 0.94f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (t > 0.35f)
        {
            float st = (t - 0.35f) / 0.65f;
            float sightLen = MathHelper.Lerp(120f, 440f, st);
            sb.Draw(ribbon, muzzle, null, Emission(burgundy, 0.32f * st), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(5.5f, 1.5f, st) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzle, null, Emission(paleSinew, 0.45f * st), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(2.0f, 0.7f, st) / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-18f, 30f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(pitchClot, 0.90f), 0f, ribOrig, new Vector2(39f / ribbon.Width, 6.2f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(burgundy, 0.96f), 0f, ribOrig, new Vector2((36f * t) / ribbon.Width, 2.8f / ribbon.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Быстрая 0.2с фокусировка точечного лазера Blightcoil во время Blood Injection!
    /// </summary>
    public static void DrawBlightcoilLaserChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.1f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 28f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color arterialRed = new(242, 18, 52);
        Color paleSinew = new(255, 218, 226);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D hex = CursedHexSeal;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(1.15f, 0.12f, 0.26f) * (0.55f + 0.55f * t));

        float ringD = MathHelper.Lerp(64f, 16f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(bloom, muzzle, null, Emission(arterialRed, 0.76f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(26f, 56f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(hex, muzzle, null, Emission(arterialRed, 0.85f * t), aimAngle, hex.Size() * 0.5f, new Vector2((ringD * 0.52f) / hex.Width, (ringD * 1.45f) / hex.Height), SpriteEffects.None, 0f);
        sb.Draw(shock, muzzle, null, Emission(paleSinew, 0.95f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        float sightLen = MathHelper.Lerp(260f, 960f, ease);
        sb.Draw(ribbon, muzzle, null, Emission(arterialRed, 0.45f + 0.45f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(7.0f, 1.8f, ease) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, muzzle, null, Emission(paleSinew, 0.55f + 0.40f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(2.4f, 0.8f, ease) / ribbon.Height), SpriteEffects.None, 0f);
        Draw3DGyroscopeQuad(sb, DemonicRuneRing, muzzleWorld, MathHelper.Lerp(44f, 24f, ease), time * 9.5f + seed, 0.34f, 1.12f, aimAngle, arterialRed * (0.85f * t), true, view, passes: 1);
    }

    public static void DrawBlightcoilBolt(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color clotDark = new(14, 1, 5);
        Color burgundy = new(215, 16, 46);
        Color ichorCore = new(255, 206, 214);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld, 10.5f, clotDark, burgundy, ichorCore,
                opacity: 0.86f, darkAlpha: 0.80f, widthTaperPower: 1.48f, alphaFadePower: 1.72f, coreWidthRatio: 0.34f, headOverlapPx: 4f, transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        sb.Draw(bloom, sc, null, Emission(burgundy, 0.52f), 0f, bloom.Size() * 0.5f, 28f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Surface(clotDark, 0.98f), angle, diamond.Size() * 0.5f, new Vector2(38f / diamond.Width, 8.8f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(burgundy, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(32f / diamond.Width, 5.4f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc, null, Emission(ichorCore, 0.98f), angle, star.Size() * 0.5f, new Vector2(24f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawBlightcoilBloodLaser(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float angle,
        float lifeProgress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        float alpha = MathF.Pow(1f - Math.Clamp(lifeProgress, 0f, 1f), 1.32f);
        if (alpha <= 0.02f)
            return;

        Vector2 sStart = startWorld - Main.screenPosition;
        Vector2 sEnd = endWorld - Main.screenPosition;
        Vector2 delta = sEnd - sStart;
        float len = delta.Length();
        if (len < 10f)
            return;

        Color pitchClot = new(10, 0, 4);
        Color deepBurgundy = new(142, 6, 28);
        Color arterialRed = new(242, 18, 52);
        Color paleSinew = new(255, 222, 230);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;
        Texture2D star = PointedStarRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Vector2 fwd = angle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);

        int lightSteps = Math.Clamp((int)(len / 120f), 2, 10);
        for (int li = 0; li <= lightSteps; li++)
            Lighting.AddLight(Vector2.Lerp(startWorld, endWorld, li / (float)lightSteps), new Vector3(1.18f, 0.10f, 0.24f) * alpha);

        Vector2 pentWorld = startWorld - fwd * 2f;
        Vector2 pentSc = pentWorld - Main.screenPosition;
        float pentR = 48f * alpha;

        Draw3DGyroscopeQuad(sb, DemonicRuneRing, pentWorld, pentR * 1.15f, time * 8.0f + seed, 0.34f, 1.12f, angle, arterialRed * (0.95f * alpha), true, view, passes: 2);
        Vector2 hex25 = new((pentR * 0.68f) / hex.Width, (pentR * 1.95f) / hex.Height);
        sb.Draw(hex, pentSc, null, Surface(pitchClot, 0.88f * alpha), angle, hex.Size() * 0.5f, hex25 * 1.10f, SpriteEffects.None, 0f);
        sb.Draw(hex, pentSc, null, Emission(arterialRed, 0.96f * alpha), angle, hex.Size() * 0.5f, hex25, SpriteEffects.None, 0f);

        const int spinePts = 12;
        Span<Vector2> spineWorld = stackalloc Vector2[spinePts];
        for (int i = 0; i < spinePts; i++)
        {
            float u = i / (float)(spinePts - 1);
            float env = MathF.Sin(u * MathHelper.Pi);
            float wave = MathF.Sin(u * 18f - time * 38f + seed) * 3.5f * env;
            spineWorld[i] = Vector2.Lerp(startWorld, endWorld, u) + perp * wave;
        }

        float pulseW = MathHelper.Lerp(38f, 10f, lifeProgress);
        sb.Draw(ribbon, sStart, null, Emission(deepBurgundy, 0.48f * alpha), angle, ribOrig, new Vector2(len / ribbon.Width, (pulseW * 2.8f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, sStart, null, Surface(pitchClot, 0.90f * alpha), angle, ribOrig, new Vector2(len / ribbon.Width, (pulseW * 1.35f) / ribbon.Height), SpriteEffects.None, 0f);

        DrawCurvedRibbonMesh(
            worldPoints: spineWorld,
            maxWidthPx: pulseW * 1.15f,
            darkColor: pitchClot,
            primaryColor: deepBurgundy,
            coreColor: arterialRed,
            scrollSpeed: 9.5f,
            turbulence: 0.95f,
            opacity: 0.98f * alpha,
            taperStart: false,
            taperEnd: false,
            transformMatrix: view
        );
        DrawCurvedRibbonMesh(
            worldPoints: spineWorld,
            maxWidthPx: pulseW * 0.48f,
            darkColor: deepBurgundy,
            primaryColor: arterialRed,
            coreColor: paleSinew,
            scrollSpeed: 12.5f,
            turbulence: 0.65f,
            opacity: 0.98f * alpha,
            taperStart: false,
            taperEnd: false,
            transformMatrix: view
        );

        float snap = MathF.Floor(time * 32f);
        DrawUltraHDLightning(sb, sStart, sEnd, snap * 7.3f + seed, 3.0f * alpha, 18f, alpha, pitchClot, arterialRed, paleSinew, spawnBranches: false);

        for (int r = 0; r < 4; r++)
        {
            float frac = Math.Clamp((r / 4f) + lifeProgress * 0.25f, 0.05f, 0.92f);
            Vector2 rSc = Vector2.Lerp(sStart, sEnd, frac);
            float rd = MathHelper.Lerp(56f, 24f, frac) * alpha;
            Vector2 s25 = new((rd * 0.30f) / shock.Width, rd / shock.Height);
            sb.Draw(shock, rSc, null, Emission(r % 2 == 0 ? arterialRed : paleSinew, 0.92f * alpha), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }

        sb.Draw(bloom, sStart, null, Emission(arterialRed, 0.90f * alpha), 0f, bloom.Size() * 0.5f, 84f / bloom.Width, SpriteEffects.None, 0f);
        DrawSharpCrossFlare(sStart, angle, lifeProgress * 0.6f, 145f * alpha, 12f * alpha, pitchClot, arterialRed, paleSinew, alpha, 0.80f);

        sb.Draw(bloom, sEnd, null, Emission(arterialRed, 0.86f * alpha), 0f, bloom.Size() * 0.5f, 112f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(star, sEnd, null, Emission(paleSinew, 0.96f * alpha), angle, star.Size() * 0.5f, new Vector2(104f / star.Width, 6.5f / star.Height), SpriteEffects.None, 0f);
        DrawSharpCrossFlare(sEnd, angle, lifeProgress, 160f * alpha, 14f * alpha, pitchClot, arterialRed, Color.White, alpha, 0.88f);
    }

    internal static void DrawAllBlightcoilWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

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

        Color pitchClot = new(12, 0, 5);
        Color burgundy = new(224, 16, 48);
        Color paleCore = new(255, 214, 222);
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D star = PointedStarRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Player local = Main.LocalPlayer;
        if (local != null && local.active && !local.dead && local.TryGetModPlayer(out BlightcoilPlayer bp))
        {
            if (bp.IsHoldingBlightcoil && !bp.IsInjectionActive && bp.TryGetActiveWeakspot(out _, out Vector2 spotWorld))
            {
                Vector2 sc = spotWorld - Main.screenPosition;
                float beat = EvaluateHeartbeatPulse(time, 2.2f);
                float d = 46f + 14f * beat;
                Lighting.AddLight(spotWorld, new Vector3(0.85f, 0.08f, 0.20f));
                sb.Draw(bloom, sc, null, Surface(pitchClot, 0.72f), 0f, bloom.Size() * 0.5f, (d * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sc, null, Emission(burgundy, 0.64f + 0.30f * beat), 0f, bloom.Size() * 0.5f, (d * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(hex, sc, null, Emission(burgundy, 0.88f), time * 2.4f, hex.Size() * 0.5f, d / hex.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(paleCore, 0.90f), -time * 3.0f, shock.Size() * 0.5f, (d * 0.85f) / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(star, sc, null, Emission(paleCore, 0.95f), MathHelper.PiOver4, star.Size() * 0.5f, new Vector2((d * 0.75f) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, sc, null, Emission(burgundy, 0.95f), -MathHelper.PiOver4, star.Size() * 0.5f, new Vector2((d * 0.75f) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
            }

            if (bp.IsHoldingBlightcoil || bp.IsInjectionActive)
            {
                float fill = bp.IsInjectionActive ? bp.InjectionRemaining01 : bp.InjectionGauge01;
                Color barCol = bp.IsInjectionActive
                    ? (bp.IsAttackingDuringInjection ? new Color(255, 118, 64) : new Color(255, 58, 92))
                    : (bp.IsInjectionReady ? new Color(255, 224, 118) : burgundy);
                Vector2 barPos = local.Bottom - Main.screenPosition + new Vector2(-24f, 16f);
                sb.Draw(ribbon, barPos - new Vector2(2f, 0f), null, Surface(pitchClot, 0.90f), 0f, ribOrig, new Vector2(52f / ribbon.Width, 7.2f / ribbon.Height), SpriteEffects.None, 0f);
                if (fill > 0.01f)
                    sb.Draw(ribbon, barPos, null, Emission(barCol, 0.96f), 0f, ribOrig, new Vector2((48f * fill) / ribbon.Width, 3.8f / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        for (int i = 0; i < MaxBlightVfx; i++)
        {
            ref readonly BlightcoilVfx v = ref _blightVfx[i];
            if (!v.Active) continue;
            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.28f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(24f, 145f, ease);
                sb.Draw(shock, sc, null, Emission(burgundy, 0.94f * fade), p * 2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, 0f, p, 155f, 13f, pitchClot, burgundy, paleCore, fade, 0.85f);
            }
            else if (v.Kind == 2 || v.Kind == 3)
            {
                Color c = v.Kind == 3 ? new Color(98, 255, 164) : burgundy;
                BurningShockwaveProfile w = BlightcoilInjectionWave with { MidColor = c, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.24f, transformMatrix: view);
                DrawSharpCrossFlare(sc, 0f, p, 235f, 18f, pitchClot, c, Color.White, fade, 0.88f);
            }
            else if (v.Kind == 4)
            {
                DrawSeraphicRiftSlash(sc, v.Angle, p, MathHelper.Lerp(45f, 135f, ease), MathHelper.Lerp(28f, 5f, p), pitchClot, burgundy, burgundy, paleCore, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, 128f, 11.5f, pitchClot, burgundy, paleCore, fade, 0.80f);
            }
            else if (v.Kind == 5)
            {
                float d = MathHelper.Lerp(18f, 115f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(bloom, sc, null, Surface(pitchClot, 0.75f * fade), 0f, bloom.Size() * 0.5f, (d * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sc, null, Emission(burgundy, 0.72f * fade), 0f, bloom.Size() * 0.5f, (d * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Surface(pitchClot, 0.86f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.12f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(burgundy, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, 155f, 13f, pitchClot, burgundy, paleCore, fade, 0.78f);
            }
            else if (v.Kind == 6)
            {
                DrawBlightcoilBloodLaser(sb, v.WorldPos, v.EndWorldPos, v.Angle, p, v.Seed, view);
            }
        }

        sb.End();
    }
}

public sealed class BlightcoilVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawBlightAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawBlightAfterProjectiles;
        EffectDrawing.ClearBlightcoilVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearBlightcoilVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateBlightcoilVfx();

    private static void DrawBlightAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllBlightcoilWorldVfx(Main.spriteBatch);
    }
}
