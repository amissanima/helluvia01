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
    public static readonly ParticleSystemStyle VerdictGoldSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(72, 50, 12),
        MainColor = new Color(255, 224, 118),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.92f
    };

    private static readonly BurningShockwaveProfile VerdictShatterWave = BurningShockwaveProfile.SeraphicGold with
    {
        CoreColor = Color.White,
        MidColor = new Color(255, 232, 134),
        TrailColor = new Color(214, 152, 42),
        StartRadiusPx = 22f,
        MaxRadiusPx = 320f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 132f,
        EdgeJaggednessPx = 16f,
        NoiseFrequency = 8.0f,
        TrailTurbulence = 0.56f,
        FlowSpeed = 4.4f,
        ExpandEasePower = 2.25f
    };

    private static readonly BurningShockwaveProfile VerdictBeamImpactWave = BurningShockwaveProfile.SeraphicGold with
    {
        CoreColor = Color.White,
        MidColor = new Color(255, 236, 152),
        TrailColor = new Color(224, 168, 48),
        StartRadiusPx = 12f,
        MaxRadiusPx = 132f,
        EdgeThicknessPx = 16f,
        TrailLengthPx = 64f,
        EdgeJaggednessPx = 12f,
        NoiseFrequency = 8.2f,
        TrailTurbulence = 0.48f,
        FlowSpeed = 4.0f,
        ExpandEasePower = 2.25f
    };

    private struct VerdictVfx
    {
        public bool Active;
        public byte Kind; // 1 = BoltAppear, 2 = BoltsLost, 3 = ShieldShatter, 4 = ShardLineToEnemy, 5 = HolyBeam2Tick, 6 = LmbStandardMuzzle
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Angle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxVerdictVfx = 64;
    private static readonly VerdictVfx[] _verdictVfx = new VerdictVfx[MaxVerdictVfx];
    private static int _verdictVfxCursor;

    public static void SpawnVerdictLmbMuzzle(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _verdictVfx[_verdictVfxCursor] = new VerdictVfx
        {
            Active = true, Kind = 6, StartWorld = muzzleWorld, Angle = aimAngle,
            Age = 0, MaxAge = 15, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _verdictVfxCursor = (_verdictVfxCursor + 1) % MaxVerdictVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 16, 10f, 34f, new Color(255, 224, 118), Color.White, 0.89f, 8, 16, 1.18f, coneAngle: aimAngle, coneSpread: 0.78f);
        ParticleSystem.SpawnBurst(VerdictGoldSparkParticle, muzzleWorld, 12, 3f, 13f, 0.70f, 1.40f);
    }

    public static void SpawnVerdictBoltAppear(Vector2 playerWorld)
    {
        if (Main.dedServ) return;
        _verdictVfx[_verdictVfxCursor] = new VerdictVfx { Active = true, Kind = 1, StartWorld = playerWorld, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f) };
        _verdictVfxCursor = (_verdictVfxCursor + 1) % MaxVerdictVfx;
        ParticleSystem.SpawnBurst(VerdictGoldSparkParticle, playerWorld, 8, 2.5f, 10f, 0.60f, 1.15f);
    }

    public static void SpawnVerdictBoltsLost(Vector2 playerWorld)
    {
        if (Main.dedServ) return;
        _verdictVfx[_verdictVfxCursor] = new VerdictVfx { Active = true, Kind = 2, StartWorld = playerWorld, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f) };
        _verdictVfxCursor = (_verdictVfxCursor + 1) % MaxVerdictVfx;
        SpawnParallaxNeedleWave(playerWorld, 12, 7f, 24f, new Color(255, 214, 96), Color.White, 0.89f, 7, 14, 0.95f);
    }

    public static void SpawnVerdictShieldShatter(Vector2 shieldWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _verdictVfx[_verdictVfxCursor] = new VerdictVfx { Active = true, Kind = 3, StartWorld = shieldWorld, Angle = aimAngle, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f) };
        _verdictVfxCursor = (_verdictVfxCursor + 1) % MaxVerdictVfx;
        SpawnParallaxNeedleWave(shieldWorld, 34, 12f, 48f, new Color(255, 224, 118), Color.White, 0.90f, 10, 22, 1.52f);
        ParticleSystem.SpawnBurst(VerdictGoldSparkParticle, shieldWorld, 24, 4f, 17f, 0.90f, 1.85f);
    }

    public static void SpawnVerdictShardStrikeOnEnemy(Vector2 shieldWorld, Vector2 enemyWorld)
    {
        if (Main.dedServ) return;
        _verdictVfx[_verdictVfxCursor] = new VerdictVfx { Active = true, Kind = 4, StartWorld = shieldWorld, EndWorld = enemyWorld, Angle = (enemyWorld - shieldWorld).ToRotation(), Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f) };
        _verdictVfxCursor = (_verdictVfxCursor + 1) % MaxVerdictVfx;
        SpawnParallaxNeedleWave(enemyWorld, 12, 8f, 28f, new Color(255, 224, 118), Color.White, 0.89f, 7, 14, 1.12f);
    }

    public static void SpawnVerdictJudgmentBeam(Vector2 muzzleWorld, Vector2 endWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _verdictVfx[_verdictVfxCursor] = new VerdictVfx { Active = true, Kind = 5, StartWorld = muzzleWorld, EndWorld = endWorld, Angle = aimAngle, Age = 0, MaxAge = 24, Seed = Main.rand.NextFloat(1f, 999f) };
        _verdictVfxCursor = (_verdictVfxCursor + 1) % MaxVerdictVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 20, 11f, 38f, new Color(255, 226, 124), Color.White, 0.90f, 8, 16, 1.28f, coneAngle: aimAngle, coneSpread: 0.78f);
        SpawnParallaxNeedleWave(endWorld, 22, 10f, 36f, new Color(255, 226, 124), Color.White, 0.90f, 8, 18, 1.32f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.45f);
        ParticleSystem.SpawnBurst(VerdictGoldSparkParticle, muzzleWorld, 14, 3.5f, 14f, 0.75f, 1.45f);
        ParticleSystem.SpawnBurst(VerdictGoldSparkParticle, endWorld, 18, 3.5f, 15f, 0.85f, 1.65f);
    }

    internal static void ClearVerdictVfx() => Array.Clear(_verdictVfx, 0, _verdictVfx.Length);

    internal static void UpdateVerdictVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxVerdictVfx; i++)
        {
            if (!_verdictVfx[i].Active) continue;
            _verdictVfx[i].Age++;
            if (_verdictVfx[i].Age >= _verdictVfx[i].MaxAge)
                _verdictVfx[i].Active = false;
        }
    }

    public static void DrawVerdictChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, bool isFullBeamMode, float seed, Matrix? transformMatrix = null)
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

        Color goldDark = new(74, 48, 10);
        Color holyGold = isFullBeamMode ? new Color(255, 242, 168) : new Color(255, 216, 102);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(1.15f, 0.98f, 0.52f) * (0.45f + 0.65f * t));

        sb.Draw(bloom, muzzle, null, Emission(holyGold, (isFullBeamMode ? 0.78f : 0.54f) * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(20f, isFullBeamMode ? 68f : 48f, ease) / bloom.Width, SpriteEffects.None, 0f);
        float ringD = MathHelper.Lerp(72f, 18f, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(holyGold, 0.92f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (isFullBeamMode)
        {
            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, muzzleWorld, MathHelper.Lerp(20f, 52f, ease), time * 5.8f + seed, 0.35f, 1.10f, aimAngle, holyGold * (0.86f * t), true, view, passes: 1);
            DrawSapphireRays(sb, muzzle, MathHelper.Lerp(42f, 118f, ease), aimAngle + time * 1.4f, goldDark, holyGold, Color.White, 0.85f * t, 1.45f, 0.16f, view);

            float sightLen = MathHelper.Lerp(160f, 520f, ease);
            sb.Draw(ribbon, muzzle, null, Emission(holyGold, 0.36f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(6f, 1.8f, t) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, muzzle, null, Emission(Color.White, 0.48f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, MathHelper.Lerp(2.2f, 0.8f, t) / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-16f, 28f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(goldDark, 0.86f), 0f, ribOrig, new Vector2(35f / ribbon.Width, 5.4f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(holyGold, 0.96f), 0f, ribOrig, new Vector2((32f * t) / ribbon.Width, 2.4f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawVerdictStandardBolt(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color goldDark = new(74, 48, 10);
        Color holyGold = new(255, 224, 112);

        if (trailWorld.Length >= 2)
            DrawSeamlessTaperedTrailMesh(sb, headWorld, trailWorld, 10.5f, goldDark, holyGold, Color.White, 0.88f, 0.55f, 1.48f, 1.75f, 0.38f, 3.5f, view);

        DrawVerdictGoldenCrossSpear(sb, headWorld - Main.screenPosition, angle, scale: 0.82f, opacity: 1.0f);
    }

    private static void DrawVerdictGoldenCrossSpear(SpriteBatch sb, Vector2 sc, float rot, float scale, float opacity)
    {
        Color goldDark = new(74, 48, 10);
        Color holyGold = new(255, 224, 118);
        Color pureIvory = Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        Vector2 fwd = rot.ToRotationVector2();
        Vector2 hub = sc - fwd * (5f * scale);

        float fwdLen = 34f * scale;
        float backLen = 15f * scale;
        float armLen = 14.5f * scale;
        float thick = 4.2f * scale;

        sb.Draw(bloom, hub, null, Emission(holyGold, 0.48f * opacity), 0f, bloom.Size() * 0.5f, (38f * scale) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(tapered, hub, null, Surface(goldDark, 0.85f * opacity), rot, tapOrig, new Vector2((fwdLen * 1.06f) / tapered.Width, (thick * 1.65f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(holyGold, 0.96f * opacity), rot, tapOrig, new Vector2(fwdLen / tapered.Width, (thick * 1.12f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(pureIvory, 1.0f * opacity), rot, tapOrig, new Vector2((fwdLen * 0.92f) / tapered.Width, (thick * 0.48f) / tapered.Height), SpriteEffects.None, 0f);

        sb.Draw(tapered, hub, null, Surface(goldDark, 0.82f * opacity), rot + MathHelper.Pi, tapOrig, new Vector2((backLen * 1.06f) / tapered.Width, (thick * 1.50f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(holyGold, 0.94f * opacity), rot + MathHelper.Pi, tapOrig, new Vector2(backLen / tapered.Width, (thick * 1.04f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(pureIvory, 0.98f * opacity), rot + MathHelper.Pi, tapOrig, new Vector2((backLen * 0.88f) / tapered.Width, (thick * 0.42f) / tapered.Height), SpriteEffects.None, 0f);

        for (int side = -1; side <= 1; side += 2)
        {
            float barAng = rot + side * MathHelper.PiOver2;
            sb.Draw(tapered, hub, null, Surface(goldDark, 0.84f * opacity), barAng, tapOrig, new Vector2((armLen * 1.08f) / tapered.Width, (thick * 1.55f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, hub, null, Emission(holyGold, 0.96f * opacity), barAng, tapOrig, new Vector2(armLen / tapered.Width, (thick * 1.05f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, hub, null, Emission(pureIvory, 1.0f * opacity), barAng, tapOrig, new Vector2((armLen * 0.88f) / tapered.Width, (thick * 0.42f) / tapered.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, hub, null, Emission(holyGold, 0.95f * opacity), rot, diamond.Size() * 0.5f, new Vector2((10f * scale) / diamond.Width, (7f * scale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, hub, null, Emission(pureIvory, 1.0f * opacity), rot, diamond.Size() * 0.5f, new Vector2((6f * scale) / diamond.Width, (4f * scale) / diamond.Height), SpriteEffects.None, 0f);
    }

    private static void DrawVerdictPlayerBoltsAndShield(SpriteBatch sb, Player pl, VerdictPlayer vp, float time, Matrix view)
    {
        int count = vp.HolyBoltCount;
        if (count <= 0)
            return;

        Color goldDark = new(74, 48, 10);
        Color holyGold = new(255, 224, 118);
        Color warmAmber = new(242, 186, 68);
        Color pureIvory = Color.White;
        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Texture2D shock = SoftShockwaveRing;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        Vector2 centerWorld = pl.MountedCenter;
        float shieldT = vp.ShieldLerp01;
        float shieldAim = vp.ShieldAimAngle;
        bool full5 = count >= 5;

        if (shieldT > 0.04f)
        {
            const float shieldR = 72f;
            const int arcPts = 21;
            const float halfArc = 1.08f;
            Span<Vector2> shieldWorldPts = stackalloc Vector2[arcPts];

            for (int s = 0; s < arcPts; s++)
            {
                float frac = s / (float)(arcPts - 1);
                float a = shieldAim - halfArc + frac * (halfArc * 2f);
                shieldWorldPts[s] = centerWorld + a.ToRotationVector2() * shieldR;
            }

            Vector2 shieldFrontWorld = centerWorld + shieldAim.ToRotationVector2() * shieldR;
            Vector2 shieldFrontSc = shieldFrontWorld - Main.screenPosition;
            Lighting.AddLight(shieldFrontWorld, new Vector3(1.28f, 1.08f, 0.54f) * shieldT);

            DrawSapphireRays(
                sb,
                shieldFrontSc + shieldAim.ToRotationVector2() * 14f,
                diameterPx: (195f + 22f * MathF.Sin(time * 5.2f)) * shieldT,
                rotation: shieldAim + time * 0.36f,
                outerColor: warmAmber,
                innerColor: holyGold,
                coreColor: pureIvory,
                intensity: 1.05f * shieldT,
                rayDensity: 1.65f,
                coreRadius: 0.14f,
                transformMatrix: view
            );

            for (int s = 1; s < arcPts - 1; s++)
            {
                float frac = s / (float)(arcPts - 1);
                float env = MathF.Sin(frac * MathHelper.Pi);
                float a = shieldAim - halfArc + frac * (halfArc * 2f);
                Vector2 ptSc = shieldWorldPts[s] - Main.screenPosition;

                float shimmer = 0.78f + 0.22f * MathF.Sin(time * 7.5f + s * 1.15f);
                float rayLen = MathHelper.Lerp(26f, 82f, env) * shimmer * shieldT;
                float rayThick = MathHelper.Lerp(3.2f, 11.5f, env) * shieldT;

                sb.Draw(tapered, ptSc, null, Emission(warmAmber, 0.42f * env * shieldT), a, tapOrig, new Vector2((rayLen * 1.18f) / tapered.Width, (rayThick * 1.85f) / tapered.Height), SpriteEffects.None, 0f);
                sb.Draw(tapered, ptSc, null, Emission(holyGold, 0.66f * env * shieldT), a, tapOrig, new Vector2(rayLen / tapered.Width, rayThick / tapered.Height), SpriteEffects.None, 0f);
                sb.Draw(tapered, ptSc, null, Emission(pureIvory, 0.72f * env * shieldT), a, tapOrig, new Vector2((rayLen * 0.72f) / tapered.Width, (rayThick * 0.38f) / tapered.Height), SpriteEffects.None, 0f);
            }

            sb.Draw(bloom, shieldFrontSc + shieldAim.ToRotationVector2() * 10f, null, Emission(holyGold, 0.56f * shieldT), 0f, bloom.Size() * 0.5f, 148f / bloom.Width, SpriteEffects.None, 0f);

            int midIdx = arcPts / 2;
            Span<Vector2> upperHalf = stackalloc Vector2[midIdx + 1];
            Span<Vector2> lowerHalf = stackalloc Vector2[arcPts - midIdx];
            for (int k = 0; k <= midIdx; k++) upperHalf[k] = shieldWorldPts[midIdx - k];
            for (int k = 0; k < lowerHalf.Length; k++) lowerHalf[k] = shieldWorldPts[midIdx + k];

            DrawSeamlessTaperedTrailMesh(sb, upperHalf[0], upperHalf, 24f * shieldT, goldDark, holyGold, pureIvory, 0.96f * shieldT, 0.52f, 1.18f, 1.15f, 0.38f, 2f, view);
            DrawSeamlessTaperedTrailMesh(sb, lowerHalf[0], lowerHalf, 24f * shieldT, goldDark, holyGold, pureIvory, 0.96f * shieldT, 0.52f, 1.18f, 1.15f, 0.38f, 2f, view);

            Draw3DGyroscopeQuad(sb, SeraphicRuneRing, shieldFrontWorld, 34f * shieldT, time * 4.5f, 0.35f, 1.15f, shieldAim, holyGold * (0.82f * shieldT), true, view, passes: 1);
        }

        for (int i = 0; i < count; i++)
        {
            float frac = count > 1 ? (i / (float)(count - 1) - 0.5f) : 0f;

            float backAngle = (pl.direction >= 0 ? MathHelper.Pi : 0f) + frac * 1.52f;
            float bob = MathF.Sin(time * 4.5f + i * 1.15f) * 3.5f;
            Vector2 backWorld = centerWorld + new Vector2(-pl.direction * 14f, -12f + bob) + backAngle.ToRotationVector2() * 38f;
            float backRot = backAngle;

            float sAng = shieldAim + frac * 1.58f;
            Vector2 shieldWorld = centerWorld + sAng.ToRotationVector2() * 72f;
            float shieldRot = sAng;

            Vector2 drawWorld = Vector2.Lerp(backWorld, shieldWorld, shieldT);
            float drawRot = backRot.AngleLerp(shieldRot, shieldT);
            Vector2 sc = drawWorld - Main.screenPosition;

            float pulse = 0.90f + 0.10f * MathF.Sin(time * (full5 ? 11f : 6f) + i * 0.9f);
            DrawVerdictGoldenCrossSpear(sb, sc, drawRot, scale: (full5 ? 1.06f : 0.92f) * pulse, opacity: 1.0f);
        }

        if (full5 && shieldT < 0.25f)
        {
            float hAlpha = 1f - shieldT * 4f;
            Vector2 haloWorld = centerWorld + new Vector2(-pl.direction * 12f, -12f);
            Vector2 haloSc = haloWorld - Main.screenPosition;
            Lighting.AddLight(haloWorld, new Vector3(0.85f, 0.72f, 0.34f) * hAlpha);
            DrawSapphireRays(sb, haloSc, 118f, time * 0.32f, warmAmber, holyGold, pureIvory, 0.42f * hAlpha, 1.35f, 0.16f, view);
            sb.Draw(shock, haloSc, null, Emission(holyGold, 0.58f * hAlpha), time * 1.8f, shock.Size() * 0.5f, 82f / shock.Width, SpriteEffects.None, 0f);
        }
    }

    internal static void DrawAllVerdictWorldVfx(SpriteBatch sb)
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

        for (int pi = 0; pi < Main.maxPlayers; pi++)
        {
            Player pl = Main.player[pi];
            if (!pl.active || pl.dead || pl.invis) continue;
            if (pl.TryGetModPlayer(out VerdictPlayer vp) && (vp.IsHoldingVerdict || vp.HolyBoltCount > 0))
                DrawVerdictPlayerBoltsAndShield(sb, pl, vp, time, view);
        }

        Color goldDark = new(74, 48, 10);
        Color warmAmber = new(242, 178, 56);
        Color holyGold = new(255, 226, 122);
        Color pureIvory = Color.White;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        for (int i = 0; i < MaxVerdictVfx; i++)
        {
            ref readonly VerdictVfx v = ref _verdictVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sA = v.StartWorld - Main.screenPosition;

            if (v.Kind == 1 || v.Kind == 2)
            {
                float d = MathHelper.Lerp(18f, 98f, ease);
                sb.Draw(shock, sA, null, Emission(holyGold, 0.88f * fade), p * 2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
            }
            else if (v.Kind == 3)
            {
                BurningShockwaveProfile w = VerdictShatterWave with { Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in w, opacity: 1.32f, transformMatrix: view);
                DrawSapphireRays(sb, sA, MathHelper.Lerp(120f, 480f, ease), time * 2.2f + v.Seed, goldDark, holyGold, pureIvory, 1.52f * fade, 1.80f, 0.16f, view);
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, v.StartWorld, MathHelper.Lerp(45f, 220f, ease), time * 4.8f + v.Seed, 0.88f, 0.34f, v.Angle, holyGold * (0.92f * fade), true, view, passes: 2);
                DrawSharpCrossFlare(sA, v.Angle, p, 340f, 24f, goldDark, holyGold, pureIvory, fade, 0.90f);
            }
            else if (v.Kind == 4)
            {
                Vector2 sB = v.EndWorld - Main.screenPosition;
                Vector2 d = sB - sA;
                float len = d.Length();
                if (len > 4f)
                {
                    sb.Draw(ribbon, sA, null, Emission(holyGold, 0.68f * fade), v.Angle, ribOrig, new Vector2(len / ribbon.Width, (11f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, sA, null, Emission(pureIvory, 0.94f * fade), v.Angle, ribOrig, new Vector2(len / ribbon.Width, (3.4f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                }
                DrawSeraphicRiftSlash(sB, v.Angle + MathHelper.PiOver4, p, MathHelper.Lerp(54f, 165f, ease), MathHelper.Lerp(28f, 5f, p), goldDark, holyGold, holyGold, pureIvory, fade);
                DrawSharpCrossFlare(sB, v.Angle, p, 155f, 13f, goldDark, holyGold, pureIvory, fade, 0.85f);
            }
            else if (v.Kind == 5)
            {
                Vector2 sB = v.EndWorld - Main.screenPosition;
                Vector2 d = sB - sA;
                float len = d.Length();

                int lSteps = Math.Clamp((int)(len / 72f), 2, 16);
                for (int li = 0; li <= lSteps; li++)
                    Lighting.AddLight(Vector2.Lerp(v.StartWorld, v.EndWorld, li / (float)lSteps), new Vector3(1.38f, 1.16f, 0.56f) * fade);

                if (len > 8f)
                {
                    float tick2Boost = v.Age is >= 5 and <= 8 ? 1.48f : 1.0f;
                    float wBeam = MathHelper.Lerp(48f, 8f, p) * tick2Boost;

                    int glowDots = Math.Clamp((int)(len / 52f), 2, 22);
                    for (int gi = 0; gi <= glowDots; gi++)
                    {
                        Vector2 gPos = Vector2.Lerp(sA, sB, gi / (float)glowDots);
                        sb.Draw(bloom, gPos, null, Emission(warmAmber, 0.28f * fade * tick2Boost), 0f, bloom.Size() * 0.5f, (wBeam * 3.4f) / bloom.Width, SpriteEffects.None, 0f);
                    }

                    const int beamPts = 10;
                    Span<Vector2> pts = stackalloc Vector2[beamPts];
                    for (int k = 0; k < beamPts; k++)
                        pts[k] = Vector2.Lerp(v.StartWorld, v.EndWorld, k / (float)(beamPts - 1));

                    DrawCurvedRibbonMesh(pts, wBeam * 1.45f, warmAmber, holyGold, pureIvory, scrollSpeed: 8.5f, turbulence: 0.42f, opacity: 0.96f * fade, taperStart: false, taperEnd: true, transformMatrix: view);
                    DrawSeamlessTaperedTrailMesh(sb, pts[0], pts, wBeam * 0.72f, warmAmber, holyGold, pureIvory, 0.98f * fade, 0.25f, 0.65f, 0.55f, 0.55f, 4f, view);

                    for (int r = 0; r < 3; r++)
                    {
                        float rf = 0.10f + r * 0.26f;
                        Vector2 rPos = Vector2.Lerp(sA, sB, rf);
                        float rd = MathHelper.Lerp(24f, 108f, ease);
                        Vector2 s25 = new((rd * 0.30f) / shock.Width, rd / shock.Height);
                        sb.Draw(shock, rPos, null, Emission(holyGold, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                        sb.Draw(shock, rPos, null, Emission(pureIvory, 0.85f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.84f, SpriteEffects.None, 0f);
                    }
                }

                sb.Draw(bloom, sA, null, Emission(holyGold, 0.92f * fade), 0f, bloom.Size() * 0.5f, 118f / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sA, MathHelper.Lerp(64f, 185f, ease), v.Angle + p * 1.4f + v.Seed, warmAmber, holyGold, pureIvory, 1.15f * fade, 1.55f, 0.16f, view);
                DrawSharpCrossFlare(sA, v.Angle, p, 225f, 18f, goldDark, holyGold, pureIvory, fade, 0.84f);

                BurningShockwaveProfile impWave = VerdictBeamImpactWave with { Seed = v.Seed };
                DrawBurningShockwave(sb, v.EndWorld, p, in impWave, opacity: 1.24f, transformMatrix: view);
                sb.Draw(bloom, sB, null, Emission(warmAmber, 0.82f * fade), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(95f, 195f, ease) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sB, null, Emission(pureIvory, 0.96f * fade), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(42f, 92f, ease) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sB, MathHelper.Lerp(92f, 240f, ease), -v.Angle + p * 2.1f + v.Seed, warmAmber, holyGold, pureIvory, 1.35f * fade, 1.65f, 0.18f, view);
                DrawSeraphicRiftSlash(sB, v.Angle + MathHelper.PiOver4, p, MathHelper.Lerp(56f, 165f, ease), MathHelper.Lerp(28f, 5f, p), goldDark, holyGold, holyGold, pureIvory, fade);
                DrawSharpCrossFlare(sB, v.Angle, p, 220f, 18f, goldDark, holyGold, pureIvory, fade, 0.90f);
            }
            else if (v.Kind == 6)
            {
                float d = MathHelper.Lerp(18f, 112f, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                Lighting.AddLight(v.StartWorld, new Vector3(1.15f, 0.96f, 0.48f) * fade);
                sb.Draw(bloom, sA, null, Emission(holyGold, 0.82f * fade), 0f, bloom.Size() * 0.5f, (d * 1.05f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(holyGold, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(pureIvory, 0.88f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.80f, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sA, MathHelper.Lerp(48f, 138f, ease), v.Angle + p * 1.5f + v.Seed, warmAmber, holyGold, pureIvory, 0.98f * fade, 1.45f, 0.16f, view);
                DrawSharpCrossFlare(sA, v.Angle, p, 165f, 13f, goldDark, holyGold, pureIvory, fade, 0.80f);
            }
        }

        sb.End();
    }
}

public sealed class VerdictVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawVerdictAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawVerdictAfterProjectiles;
        EffectDrawing.ClearVerdictVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearVerdictVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateVerdictVfx();

    private static void DrawVerdictAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllVerdictWorldVfx(Main.spriteBatch);
    }
}
