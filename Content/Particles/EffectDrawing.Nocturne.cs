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
    public static readonly ParticleSystemStyle NocturneFireflyAshParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(6, 0, 5),
        MainColor = new Color(204, 16, 48),
        CoreColor = new Color(255, 204, 214),
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.93f
    };

    private static readonly BurningShockwaveProfile NocturneBlackFlameWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 212, 220),
        MidColor = new Color(196, 14, 46),
        TrailColor = new Color(6, 0, 5),
        StartRadiusPx = 18f,
        MaxRadiusPx = 240f,
        EdgeThicknessPx = 28f,
        TrailLengthPx = 122f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 9.4f,
        TrailTurbulence = 0.82f,
        FlowSpeed = 4.8f,
        ExpandEasePower = 2.30f
    };

    private struct NocturneVfx
    {
        public bool Active;
        public byte Kind; // 1 = FireflySnapRedirect, 2 = HypersonicCrossHit, 3 = PillarStartBurst, 4 = LmbMuzzleShot
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Angle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxNocturneVfx = 64;
    private static readonly NocturneVfx[] _nocturneVfx = new NocturneVfx[MaxNocturneVfx];
    private static int _nocturneVfxCursor;

    public static void SpawnNocturneLmbMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _nocturneVfx[_nocturneVfxCursor] = new NocturneVfx
        {
            Active = true, Kind = 4, StartWorld = muzzleWorld, Angle = aimAngle,
            Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nocturneVfxCursor = (_nocturneVfxCursor + 1) % MaxNocturneVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 18, 10f, 36f, new Color(208, 16, 48), Color.White, 0.90f, 8, 16, 1.24f, coneAngle: aimAngle, coneSpread: 0.80f);
        SpawnParallaxNeedleWave(muzzleWorld, 12, 8f, 26f, new Color(6, 0, 5), new Color(208, 16, 48), 0.89f, 7, 14, 1.05f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.0f);
        ParticleSystem.SpawnBurst(NocturneFireflyAshParticle, muzzleWorld, 12, 3f, 13f, 0.75f, 1.45f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, muzzleWorld, 8, 2.5f, 11f, 0.80f, 1.45f);
    }

    public static void SpawnNocturneFireflyRedirect(Vector2 fireflyWorld, Vector2 targetWorld)
    {
        if (Main.dedServ) return;
        float ang = (targetWorld - fireflyWorld).ToRotation();
        _nocturneVfx[_nocturneVfxCursor] = new NocturneVfx
        {
            Active = true, Kind = 1, StartWorld = fireflyWorld, EndWorld = targetWorld,
            Angle = ang, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nocturneVfxCursor = (_nocturneVfxCursor + 1) % MaxNocturneVfx;
        SpawnParallaxNeedleWave(fireflyWorld, 20, 11f, 38f, new Color(208, 16, 48), Color.White, 0.90f, 8, 16, 1.28f);
        ParticleSystem.SpawnBurst(NocturneFireflyAshParticle, fireflyWorld, 14, 3.5f, 14f, 0.75f, 1.45f);
    }

    public static void SpawnNocturneCrossHit(Vector2 hitWorld, float impactAngle, bool wasRedirected)
    {
        if (Main.dedServ) return;
        _nocturneVfx[_nocturneVfxCursor] = new NocturneVfx
        {
            Active = true, Kind = 2, StartWorld = hitWorld, Angle = impactAngle,
            Age = 0, MaxAge = wasRedirected ? 22 : 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nocturneVfxCursor = (_nocturneVfxCursor + 1) % MaxNocturneVfx;
        SpawnParallaxNeedleWave(hitWorld, wasRedirected ? 24 : 12, 10f, wasRedirected ? 42f : 26f, new Color(208, 16, 48), new Color(6, 0, 5), 0.90f, 8, 17, wasRedirected ? 1.42f : 1.0f);
    }

    public static void SpawnNocturnePillarBurst(Vector2 playerFeetWorld)
    {
        if (Main.dedServ) return;
        _nocturneVfx[_nocturneVfxCursor] = new NocturneVfx
        {
            Active = true, Kind = 3, StartWorld = playerFeetWorld, Angle = MathHelper.PiOver2,
            Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _nocturneVfxCursor = (_nocturneVfxCursor + 1) % MaxNocturneVfx;
        SpawnParallaxNeedleWave(playerFeetWorld, 28, 12f, 46f, new Color(208, 16, 48), Color.White, 0.90f, 10, 20, 1.48f);
    }

    internal static void ClearNocturneVfx() => Array.Clear(_nocturneVfx, 0, _nocturneVfx.Length);

    internal static void UpdateNocturneVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxNocturneVfx; i++)
        {
            if (!_nocturneVfx[i].Active) continue;
            _nocturneVfx[i].Age++;
            if (_nocturneVfx[i].Age >= _nocturneVfx[i].MaxAge)
                _nocturneVfx[i].Active = false;
        }
    }

    public static void DrawNocturneLmbChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 28f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color pitchBlack = new(5, 0, 5);
        Color burgundy = new(208, 16, 48);
        Color paleCrimson = new(255, 212, 222);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D hex = CursedHexSeal;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(0.95f, 0.10f, 0.24f) * (0.45f + 0.65f * t));

        sb.Draw(bloom, muzzle, null, Surface(pitchBlack, 0.80f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(20f, 58f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, muzzle, null, Emission(burgundy, 0.65f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(24f, 68f, ease) / bloom.Width, SpriteEffects.None, 0f);

        float sealD = MathHelper.Lerp(28f, 64f, ease);
        Vector2 hex25 = new((sealD * 0.36f) / hex.Width, sealD / hex.Height);
        sb.Draw(hex, muzzle, null, Emission(burgundy, 0.88f * t), aimAngle + time * 3.0f, hex.Size() * 0.5f, hex25, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(82f, 18f, ease);
        Vector2 r25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Surface(pitchBlack, 0.85f * t), aimAngle, shock.Size() * 0.5f, r25 * 1.12f, SpriteEffects.None, 0f);
        sb.Draw(shock, muzzle, null, Emission(paleCrimson, 0.90f * t), aimAngle, shock.Size() * 0.5f, r25, SpriteEffects.None, 0f);

        if (t > 0.35f)
        {
            float st = (t - 0.35f) / 0.65f;
            float sightLen = MathHelper.Lerp(140f, 460f, st);
            sb.Draw(ribbon, muzzle, null, Emission(burgundy, 0.35f * st), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(5.5f, 1.5f, st) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzle, null, Emission(paleCrimson, 0.48f * st), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(2.0f, 0.7f, st) / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-18f, 30f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(pitchBlack, 0.90f), 0f, ribOrig, new Vector2(39f / ribbon.Width, 6.2f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(burgundy, 0.96f), 0f, ribOrig, new Vector2((36f * t) / ribbon.Width, 2.8f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawNocturneDarkCross(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float moveAngle,
        float spinAngle,
        bool isRedirectedHypersonic,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(5, 0, 5);
        Color deepBurgundy = new(196, 14, 46);
        Color paleCrimson = new(255, 212, 222);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: isRedirectedHypersonic ? 20f : 11f,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: deepBurgundy,
                coreGlowColor: paleCrimson,
                opacity: isRedirectedHypersonic ? 0.96f : 0.88f,
                darkAlpha: 0.90f,
                widthTaperPower: 1.48f,
                alphaFadePower: 1.70f,
                coreWidthRatio: 0.32f,
                headOverlapPx: isRedirectedHypersonic ? 6f : 3.5f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float armLen = isRedirectedHypersonic ? 50f : 38f;
        float armW = isRedirectedHypersonic ? 9.2f : 6.8f;

        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.90f), 0f, bloom.Size() * 0.5f, (isRedirectedHypersonic ? 46f : 32f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(deepBurgundy, isRedirectedHypersonic ? 0.82f : 0.56f), 0f, bloom.Size() * 0.5f, (isRedirectedHypersonic ? 56f : 36f) / bloom.Width, SpriteEffects.None, 0f);

        for (int axis = 0; axis < 2; axis++)
        {
            float a = (isRedirectedHypersonic ? moveAngle : spinAngle) + axis * MathHelper.PiOver2;
            float len = axis == 0 ? armLen : armLen * 0.78f;
            sb.Draw(diamond, sc, null, Surface(pitchBlack, 0.98f), a, diamond.Size() * 0.5f, new Vector2((len * 1.14f) / diamond.Width, (armW * 1.52f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(deepBurgundy, 0.96f), a, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, armW / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(star, sc, null, Emission(paleCrimson, 0.96f), a, star.Size() * 0.5f, new Vector2((len * 0.80f) / star.Width, (armW * 0.34f) / star.Height), SpriteEffects.None, 0f);
        }

        if (isRedirectedHypersonic && trailWorld.Length >= 3)
        {
            Vector2 tailSc = trailWorld[Math.Min(trailWorld.Length - 1, 4)] - Main.screenPosition;
            DrawUltraHDLightning(sb, tailSc, sc, MathF.Floor(Main.GlobalTimeWrappedHourly * 30f) + seed, 2.2f, 12f, 0.90f, pitchBlack, deepBurgundy, paleCrimson, spawnBranches: false);
        }
    }

    public static void DrawNocturneBlackFlamePillar(
        SpriteBatch sb,
        Vector2 topWorld,
        Vector2 bottomWorld,
        float widthPx,
        float lifeProgress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        float envIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeProgress / 0.08f, 0f, 1f));
        float envOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeProgress) / 0.14f, 0f, 1f));
        float alpha = envIn * envOut;
        if (alpha <= 0.01f)
            return;

        Vector2 sTop = topWorld - Main.screenPosition;
        Vector2 sBot = bottomWorld - Main.screenPosition;
        float height = MathF.Max(60f, sBot.Y - sTop.Y);

        Color pitchBlack = new(5, 0, 5);
        Color deepBurgundy = new(162, 10, 36);
        Color arterialRed = new(245, 22, 58);
        Color crimsonGold = new(255, 168, 128);
        Color ashCore = new(255, 224, 232);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float w = widthPx * (0.94f + 0.06f * MathF.Sin(time * 24f + seed)) * alpha;

        int lightPts = Math.Clamp((int)(height / 82f), 3, 12);
        for (int li = 0; li <= lightPts; li++)
        {
            Vector2 lWorld = Vector2.Lerp(topWorld, bottomWorld, li / (float)lightPts);
            Lighting.AddLight(lWorld, new Vector3(1.25f, 0.14f, 0.30f) * alpha);
        }

        sb.Draw(ribbon, sTop, null, Emission(deepBurgundy, 0.36f * alpha), MathHelper.PiOver2, ribOrig, new Vector2(height / ribbon.Width, (w * 2.55f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, sTop, null, Surface(pitchBlack, 0.90f * alpha), MathHelper.PiOver2, ribOrig, new Vector2(height / ribbon.Width, (w * 1.18f) / ribbon.Height), SpriteEffects.None, 0f);

        const int helixPts = 22;
        Span<Vector2> helixA = stackalloc Vector2[helixPts];
        Span<Vector2> helixB = stackalloc Vector2[helixPts];
        float cylR = w * 0.64f;
        for (int i = 0; i < helixPts; i++)
        {
            float u = i / (float)(helixPts - 1);
            float y = topWorld.Y + u * height;
            float angA = u * MathHelper.TwoPi * 2.6f - time * 8.5f + seed;
            float angB = angA + MathHelper.Pi;
            helixA[i] = new Vector2(topWorld.X + MathF.Cos(angA) * cylR, y + MathF.Sin(angA) * cylR * 0.16f);
            helixB[i] = new Vector2(topWorld.X + MathF.Cos(angB) * cylR, y + MathF.Sin(angB) * cylR * 0.16f);
        }

        DrawSeamlessTaperedTrailMesh(sb, helixB[0], helixB, 22f * alpha, pitchBlack, deepBurgundy, arterialRed, 0.72f * alpha, 0.85f, 1.15f, 1.10f, 0.32f, 4f, view);

        const int colPts = 12;
        Span<Vector2> colSpine = stackalloc Vector2[colPts];
        for (int i = 0; i < colPts; i++)
        {
            float u = i / (float)(colPts - 1);
            float sway = MathF.Sin(u * 10f - time * 16f + seed) * 5f * MathF.Sin(u * MathHelper.Pi);
            colSpine[i] = new Vector2(topWorld.X + sway, topWorld.Y + u * height);
        }

        DrawCurvedRibbonMesh(colSpine, w * 1.12f, pitchBlack, deepBurgundy, arterialRed, scrollSpeed: 6.2f, turbulence: 0.95f, opacity: 0.96f * alpha, taperStart: false, taperEnd: true, transformMatrix: view);
        DrawCurvedRibbonMesh(colSpine, w * 0.44f, deepBurgundy, arterialRed, ashCore, scrollSpeed: 9.0f, turbulence: 0.65f, opacity: 0.92f * alpha, taperStart: false, taperEnd: true, transformMatrix: view);

        const int ringBands = 5;
        for (int k = 0; k < ringBands; k++)
        {
            float frac = ((k / (float)ringBands) + time * 1.65f) % 1f;
            float ringFade = MathF.Sin(frac * MathHelper.Pi) * alpha;
            if (ringFade <= 0.04f) continue;

            Vector2 rWorld = new(topWorld.X, topWorld.Y + frac * height);
            float rRad = w * MathHelper.Lerp(0.72f, 1.18f, frac);
            Draw3DGyroscopeQuad(
                sb,
                k % 2 == 0 ? SoftShockwaveRing : DemonicRuneRing,
                rWorld,
                rRad,
                (k % 2 == 0 ? 1f : -1f) * time * 4.2f + k * 1.7f + seed,
                pitchX: 1.24f,
                yawY: 0.08f * MathF.Sin(time * 2.5f + k),
                rollAfterZ: 0.04f,
                tint: Color.Lerp(arterialRed, ashCore, 0.25f) * (0.86f * ringFade),
                additive: true,
                transformMatrix: view,
                passes: 1
            );
        }

        DrawSeamlessTaperedTrailMesh(sb, helixA[0], helixA, 24f * alpha, pitchBlack, arterialRed, ashCore, 0.90f * alpha, 0.78f, 1.15f, 1.10f, 0.36f, 4f, view);

        float snap = MathF.Floor(time * 26f);
        DrawCrimsonLightning(topWorld, bottomWorld, (time * 2.2f) % 1f, seed, 0.72f * alpha, blackMode: true, tint: deepBurgundy, transformMatrix: view);
        DrawUltraHDLightning(sb, sTop, sBot, snap * 6.7f + seed, 3.0f * alpha, 24f, 0.92f * alpha, pitchBlack, arterialRed, ashCore, spawnBranches: true);

        Vector2 crownWorld = topWorld + new Vector2(0f, 8f);
        Vector2 crownSc = crownWorld - Main.screenPosition;

        Vector2 halo3D = new((w * 2.85f) / bloom.Width, (w * 1.05f) / bloom.Height);
        sb.Draw(bloom, crownSc, null, Surface(pitchBlack, 0.62f * alpha), 0f, bloom.Size() * 0.5f, halo3D * 0.78f, SpriteEffects.None, 0f);
        sb.Draw(bloom, crownSc, null, Emission(deepBurgundy, 0.76f * alpha), 0f, bloom.Size() * 0.5f, halo3D * 1.12f, SpriteEffects.None, 0f);
        sb.Draw(bloom, crownSc, null, Emission(arterialRed, 0.85f * alpha), 0f, bloom.Size() * 0.5f, halo3D * 0.76f, SpriteEffects.None, 0f);
        sb.Draw(bloom, crownSc, null, Emission(ashCore, 0.72f * alpha), 0f, bloom.Size() * 0.5f, halo3D * 0.34f, SpriteEffects.None, 0f);

        Draw3DGyroscopeQuad(sb, SoftVortexSwirl, crownWorld, w * 1.18f, -time * 5.2f + seed, 1.22f, 0.08f, 0.03f, pitchBlack * (0.78f * alpha), false, view, passes: 1);
        Draw3DGyroscopeQuad(sb, SoftVortexSwirl, crownWorld, w * 1.14f, -time * 5.8f + seed, 1.22f, 0.08f, 0.03f, arterialRed * (0.88f * alpha), true, view, passes: 2);
        Draw3DGyroscopeQuad(sb, DemonicRuneRing, crownWorld, w * 1.28f, time * 3.8f + seed, 1.22f, 0.12f, 0.04f, arterialRed * (0.96f * alpha), true, view, passes: 2);
        Draw3DGyroscopeQuad(sb, CursedHexSeal, crownWorld, w * 0.90f, -time * 5.4f - seed, 1.22f, -0.10f, -0.04f, crimsonGold * (0.82f * alpha), true, view, passes: 1);

        sb.Draw(bloom, sBot, null, Emission(arterialRed, 0.76f * alpha), 0f, bloom.Size() * 0.5f, new Vector2((w * 2.4f) / bloom.Width, (w * 0.95f) / bloom.Height), SpriteEffects.None, 0f);
        Draw3DGyroscopeQuad(sb, SoftShockwaveRing, bottomWorld, w * 1.12f, time * 4f, 1.24f, 0f, 0f, arterialRed * (0.84f * alpha), true, view, passes: 1);
    }

    private static void DrawNocturneShadowFireflies(SpriteBatch sb, NocturneFireflyPlayer nfp, float time)
    {
        Color pitchBlack = new(5, 0, 5);
        Color deepBurgundy = new(208, 16, 48);
        Color paleCore = new(255, 206, 218);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;

        ReadOnlySpan<NocturneFireflyPlayer.ShadowFirefly> list = nfp.Fireflies;
        for (int i = 0; i < list.Length; i++)
        {
            ref readonly NocturneFireflyPlayer.ShadowFirefly f = ref list[i];
            if (!f.Active) continue;

            Vector2 sc = f.WorldPos - Main.screenPosition;
            float pulse = 0.78f + 0.22f * MathF.Sin(time * 8.5f + f.PhaseA);
            float flap = MathF.Sin(time * 24f + f.PhaseB) * 0.45f;

            sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.86f), 0f, bloom.Size() * 0.5f, (40f * pulse) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, sc, null, Emission(deepBurgundy, 0.68f * pulse), 0f, bloom.Size() * 0.5f, (46f * pulse) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, sc, null, Emission(deepBurgundy, 0.60f * pulse), time * 2.2f + i, shock.Size() * 0.5f, (36f + 6f * pulse) / shock.Width, SpriteEffects.None, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                float wingAng = side * (0.65f + flap) - MathHelper.PiOver2;
                Vector2 wPos = sc + new Vector2(side * 6f, -3f);
                sb.Draw(diamond, wPos, null, Surface(pitchBlack, 0.96f), wingAng, diamond.Size() * 0.5f, new Vector2(24f / diamond.Width, 8.5f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, wPos, null, Emission(deepBurgundy, 0.92f), wingAng, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 4.8f / diamond.Height), SpriteEffects.None, 0f);
            }

            sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.98f), 0f, bloom.Size() * 0.5f, 14f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(star, sc, null, Emission(paleCore, 0.95f * pulse), time * 2f + i, star.Size() * 0.5f, new Vector2(16f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
        }
    }

    internal static void DrawAllNocturneWorldVfx(SpriteBatch sb)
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

        Player local = Main.LocalPlayer;
        if (local != null && local.active && !local.dead
            && local.TryGetModPlayer(out NocturneFireflyPlayer nfp) && nfp.IsHoldingNocturne)
        {
            DrawNocturneShadowFireflies(sb, nfp, time);
        }

        Color pitchBlack = new(5, 0, 5);
        Color deepBurgundy = new(208, 16, 48);
        Color paleCore = new(255, 212, 222);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        for (int i = 0; i < MaxNocturneVfx; i++)
        {
            ref readonly NocturneVfx v = ref _nocturneVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.25f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sA = v.StartWorld - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(24f, 148f, ease);
                sb.Draw(shock, sA, null, Surface(pitchBlack, 0.88f * fade), v.Angle, shock.Size() * 0.5f, (d * 1.12f) / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(deepBurgundy, 0.96f * fade), v.Angle, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sA, v.Angle, p, 185f, 15f, pitchBlack, deepBurgundy, paleCore, fade, 0.85f);

                Vector2 sB = v.EndWorld - Main.screenPosition;
                Vector2 delta = sB - sA;
                float len = delta.Length();
                if (len > 8f)
                {
                    sb.Draw(ribbon, sA, null, Emission(deepBurgundy, 0.70f * fade), v.Angle, ribOrig, new Vector2(len / ribbon.Width, (14f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, sA, null, Emission(paleCore, 0.90f * fade), v.Angle, ribOrig, new Vector2(len / ribbon.Width, (3.6f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                }
            }
            else if (v.Kind == 2)
            {
                DrawSeraphicRiftSlash(sA, v.Angle + MathHelper.PiOver4, p, MathHelper.Lerp(64f, 205f, ease), MathHelper.Lerp(34f, 6f, p), pitchBlack, deepBurgundy, deepBurgundy, paleCore, fade);
                DrawSeraphicRiftSlash(sA, v.Angle - MathHelper.PiOver4, p, MathHelper.Lerp(64f, 205f, ease), MathHelper.Lerp(34f, 6f, p), pitchBlack, deepBurgundy, deepBurgundy, paleCore, fade);
                DrawSharpCrossFlare(sA, v.Angle, p, 205f, 16f, pitchBlack, deepBurgundy, paleCore, fade, 0.90f);
            }
            else if (v.Kind == 3)
            {
                BurningShockwaveProfile w = NocturneBlackFlameWave with { AspectRatio = 0.38f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in w, opacity: 1.32f, transformMatrix: view);
                DrawSharpCrossFlare(sA, 0f, p, 260f, 19f, pitchBlack, deepBurgundy, paleCore, fade, 0.88f);
            }
            else if (v.Kind == 4)
            {
                float d = MathHelper.Lerp(20f, 128f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                sb.Draw(bloom, sA, null, Surface(pitchBlack, 0.80f * fade), 0f, bloom.Size() * 0.5f, (d * 0.90f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sA, null, Emission(deepBurgundy, 0.78f * fade), 0f, bloom.Size() * 0.5f, (d * 1.05f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Surface(pitchBlack, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.12f, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(deepBurgundy, 0.96f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sA, MathHelper.Lerp(56f, 165f, ease), v.Angle + p * 1.5f + v.Seed, pitchBlack, deepBurgundy, paleCore, 1.05f * fade, 1.55f, 0.16f, view);
                DrawSharpCrossFlare(sA, v.Angle, p, 175f, 14f, pitchBlack, deepBurgundy, paleCore, fade, 0.82f);
            }
        }

        sb.End();
    }
}

public sealed class NocturneVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawNocturneAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawNocturneAfterProjectiles;
        EffectDrawing.ClearNocturneVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearNocturneVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateNocturneVfx();

    private static void DrawNocturneAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllNocturneWorldVfx(Main.spriteBatch);
    }
}
