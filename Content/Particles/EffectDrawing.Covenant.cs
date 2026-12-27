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
    public static readonly ParticleSystemStyle CovenantSolarSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(82, 54, 12),
        MainColor = new Color(255, 224, 108),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.92f
    };

    private static readonly BurningShockwaveProfile CovenantBoostWave = BurningShockwaveProfile.SeraphicGold with
    {
        CoreColor = Color.White,
        MidColor = new Color(255, 244, 188),
        TrailColor = new Color(235, 178, 52),
        StartRadiusPx = 14f,
        MaxRadiusPx = 185f,
        EdgeThicknessPx = 20f,
        TrailLengthPx = 88f,
        EdgeJaggednessPx = 12f,
        NoiseFrequency = 8.0f,
        TrailTurbulence = 0.44f,
        FlowSpeed = 4.4f,
        ExpandEasePower = 2.25f
    };

    private struct CovenantVfx
    {
        public bool Active;
        public byte Kind; // 1 = Muzzle, 2 = WhiteZoneCrossFlash, 3 = CircleUnlock, 4 = SpearHit, 5 = ColossalBlast
        public Vector2 WorldPos;
        public float Angle;
        public float Scale;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxCovVfx = 64;
    private static readonly CovenantVfx[] _covVfx = new CovenantVfx[MaxCovVfx];
    private static int _covVfxCursor;

    public static void SpawnCovenantMuzzle(Vector2 muzzleWorld, float aimAngle, bool isColossalRmb)
    {
        if (Main.dedServ) return;
        _covVfx[_covVfxCursor] = new CovenantVfx
        {
            Active = true, Kind = 1, WorldPos = muzzleWorld, Angle = aimAngle,
            Scale = isColossalRmb ? 1.85f : 1.0f, Age = 0, MaxAge = isColossalRmb ? 24 : 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _covVfxCursor = (_covVfxCursor + 1) % MaxCovVfx;

        SpawnParallaxNeedleWave(muzzleWorld, isColossalRmb ? 28 : 14, 10f, isColossalRmb ? 46f : 32f, new Color(255, 232, 138), Color.White, 0.89f, 8, 17, isColossalRmb ? 1.48f : 1.12f, coneAngle: aimAngle, coneSpread: 0.82f);
        ParticleSystem.SpawnBurst(CovenantSolarSparkParticle, muzzleWorld, isColossalRmb ? 20 : 10, 3.5f, 15f, 0.75f, 1.55f);
    }

    public static void SpawnCovenantWhiteZoneFlash(Vector2 worldPos, float angle, int newTier)
    {
        if (Main.dedServ) return;
        _covVfx[_covVfxCursor] = new CovenantVfx
        {
            Active = true, Kind = 2, WorldPos = worldPos, Angle = angle,
            Scale = 0.85f + 0.42f * newTier, Age = 0, MaxAge = 16 + newTier * 2, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _covVfxCursor = (_covVfxCursor + 1) % MaxCovVfx;
        SpawnParallaxNeedleWave(worldPos, 10 + newTier * 5, 9f, 28f + newTier * 6f, Color.White, new Color(255, 234, 152), 0.89f, 7, 15, 1.05f + 0.15f * newTier);
        ParticleSystem.SpawnBurst(CovenantSolarSparkParticle, worldPos, 8 + newTier * 4, 3f, 13f, 0.65f, 1.35f);
    }

    public static void SpawnCovenantCircleUnlock(Vector2 playerWorld, float radiusPx)
    {
        if (Main.dedServ) return;
        _covVfx[_covVfxCursor] = new CovenantVfx
        {
            Active = true, Kind = 3, WorldPos = playerWorld, Angle = 0f,
            Scale = radiusPx, Age = 0, MaxAge = 24, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _covVfxCursor = (_covVfxCursor + 1) % MaxCovVfx;
        ParticleSystem.SpawnBurst(CovenantSolarSparkParticle, playerWorld, 18, 3.5f, 14f, 0.75f, 1.50f);
    }

    public static void SpawnCovenantSpearHit(Vector2 hitWorld, float angle, int tier, bool isColossal)
    {
        if (Main.dedServ) return;
        _covVfx[_covVfxCursor] = new CovenantVfx
        {
            Active = true, Kind = isColossal ? (byte)5 : (byte)4, WorldPos = hitWorld, Angle = angle,
            Scale = (isColossal ? 1.75f : 0.85f) + 0.28f * tier, Age = 0, MaxAge = isColossal ? 26 : 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _covVfxCursor = (_covVfxCursor + 1) % MaxCovVfx;
        SpawnParallaxNeedleWave(hitWorld, isColossal ? 26 : (6 + tier * 3), 9f, isColossal ? 44f : 26f, new Color(255, 234, 142), Color.White, 0.89f, 6, 15, isColossal ? 1.45f : 1.0f);
    }

    internal static void ClearCovenantVfx() => Array.Clear(_covVfx, 0, _covVfx.Length);

    internal static void UpdateCovenantVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxCovVfx; i++)
        {
            if (!_covVfx[i].Active) continue;
            _covVfx[i].Age++;
            if (_covVfx[i].Age >= _covVfx[i].MaxAge)
                _covVfx[i].Active = false;
        }
    }

    public static void DrawCovenantChargeVfx(SpriteBatch sb, Vector2 crossbowWorld, float aimAngle, float charge01, bool isRmbColossal, float seed, Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.01f) return;
        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleWorld = crossbowWorld + fwd * 30f;
        Vector2 muzzle = muzzleWorld - Main.screenPosition;

        Color goldDark = new(78, 52, 10);
        Color warmAmber = new(242, 178, 52);
        Color solarGold = isRmbColossal ? Color.White : new Color(255, 226, 118);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(muzzleWorld, new Vector3(1.28f, 1.10f, 0.56f) * (0.45f + 0.75f * t));

        sb.Draw(bloom, muzzle, null, Emission(solarGold, (isRmbColossal ? 0.85f : 0.60f) * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(20f, isRmbColossal ? 86f : 56f, ease) / bloom.Width, SpriteEffects.None, 0f);
        Draw3DGyroscopeQuad(sb, SeraphicRuneRing, muzzleWorld, MathHelper.Lerp(18f, isRmbColossal ? 68f : 44f, ease), time * 5.2f + seed, 0.36f, 1.12f, aimAngle, solarGold * (0.92f * t), true, view, passes: isRmbColossal ? 2 : 1);
        DrawSapphireRays(sb, muzzle, MathHelper.Lerp(40f, isRmbColossal ? 175f : 112f, ease), aimAngle + time * 1.2f, warmAmber, new Color(255, 228, 128), Color.White, (isRmbColossal ? 1.22f : 0.82f) * t, 1.55f, 0.16f, view);

        float rd = MathHelper.Lerp(isRmbColossal ? 98f : 70f, 18f, ease);
        Vector2 s25 = new((rd * 0.34f) / shock.Width, rd / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(solarGold, 0.94f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-18f, 30f);
        sb.Draw(ribbon, barPos - new Vector2(1.5f, 0f), null, Surface(goldDark, 0.88f), 0f, ribOrig, new Vector2(39f / ribbon.Width, 5.8f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(solarGold, 0.96f), 0f, ribOrig, new Vector2((36f * t) / ribbon.Width, 2.6f / ribbon.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Отрисовка святых крестов Covenant (как дробных ЛКМ, так и огромного ПКМ) с чётким ростом размера и яркости по тирам кругов (0..3)!
    /// </summary>
    public static void DrawCovenantHolyCrossProjectile(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, int boostTier, bool isColossalRmb, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color goldDark = new(78, 52, 10);
        Color warmGold = new Color(255, 220, 102);
        Color primary = boostTier >= 2 ? Color.White : (boostTier == 1 ? new Color(255, 246, 198) : warmGold);
        Color accent = boostTier >= 3 ? new Color(176, 236, 255) : warmGold;

        float baseScale = isColossalRmb ? 1.48f : 0.64f;
        float tierScale = boostTier switch
        {
            0 => 1.00f,
            1 => 1.15f,
            2 => 1.32f,
            _ => 1.44f
        };
        float s = baseScale * tierScale;

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: 10.5f * s,
                darkOutlineColor: goldDark,
                primaryGlowColor: boostTier >= 1 ? accent : warmGold,
                coreGlowColor: Color.White,
                opacity: boostTier >= 1 || isColossalRmb ? 0.96f : 0.84f,
                darkAlpha: 0.42f,
                widthTaperPower: 1.44f,
                alphaFadePower: 1.70f,
                coreWidthRatio: 0.46f,
                headOverlapPx: 6f * s,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Vector2 hub = sc - fwd * (4.5f * s);

        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        float fwdLen = 34f * s;
        float backLen = 18f * s;
        float armLen = 19f * s;
        float thick = 4.8f * s;

        sb.Draw(bloom, hub, null, Emission(accent, boostTier >= 1 || isColossalRmb ? 0.78f : 0.48f), 0f, bloom.Size() * 0.5f, (48f * s) / bloom.Width, SpriteEffects.None, 0f);
        if (boostTier >= 2 || isColossalRmb)
            DrawSapphireRays(sb, hub, 68f * s, angle + Main.GlobalTimeWrappedHourly * 2.5f, warmGold, accent, Color.White, 0.92f, 1.55f, 0.16f, view);

        // Передний луч креста
        sb.Draw(tapered, hub, null, Surface(goldDark, 0.84f), angle, tapOrig, new Vector2((fwdLen * 1.06f) / tapered.Width, (thick * 1.55f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(primary, 0.98f), angle, tapOrig, new Vector2(fwdLen / tapered.Width, (thick * 1.12f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(Color.White, 1.0f), angle, tapOrig, new Vector2((fwdLen * 0.92f) / tapered.Width, (thick * 0.52f) / tapered.Height), SpriteEffects.None, 0f);

        // Задний луч креста
        sb.Draw(tapered, hub, null, Surface(goldDark, 0.82f), angle + MathHelper.Pi, tapOrig, new Vector2((backLen * 1.06f) / tapered.Width, (thick * 1.48f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(primary, 0.96f), angle + MathHelper.Pi, tapOrig, new Vector2(backLen / tapered.Width, (thick * 1.04f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, hub, null, Emission(Color.White, 0.98f), angle + MathHelper.Pi, tapOrig, new Vector2((backLen * 0.88f) / tapered.Width, (thick * 0.46f) / tapered.Height), SpriteEffects.None, 0f);

        // Боковые перекладины креста
        for (int side = -1; side <= 1; side += 2)
        {
            float ba = angle + side * MathHelper.PiOver2;
            sb.Draw(tapered, hub, null, Surface(goldDark, 0.84f), ba, tapOrig, new Vector2((armLen * 1.08f) / tapered.Width, (thick * 1.50f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, hub, null, Emission(primary, 0.98f), ba, tapOrig, new Vector2(armLen / tapered.Width, (thick * 1.06f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, hub, null, Emission(Color.White, 1.0f), ba, tapOrig, new Vector2((armLen * 0.90f) / tapered.Width, (thick * 0.48f) / tapered.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, hub, null, Emission(Color.White, 1.0f), angle, diamond.Size() * 0.5f, new Vector2((10f * s) / diamond.Width, (8f * s) / diamond.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Отрисовка 1–3 концентрических золотых кругов вокруг игрока с яркими БЕЛЫМИ ЗОНАМИ УСИЛЕНИЯ!
    /// Когда все 3 белые зоны сходятся на 1 прямой линии (раз в оборот) — вспыхивает белый луч-выравнивание!
    /// </summary>
    private static void DrawCovenantWhiteZoneCircles(SpriteBatch sb, Player pl, CovenantAstrolabePlayer cap, float time, Matrix view)
    {
        int unlocked = cap.UnlockedCircles;
        if (unlocked <= 0)
            return;

        Vector2 centerWorld = pl.MountedCenter;
        Vector2 centerSc = centerWorld - Main.screenPosition;

        Color goldRing = new(245, 206, 98);
        Color pureWhite = Color.White;
        Texture2D runeRing = SeraphicRuneRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D tapered = TaperedRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        // 1. Лёгкий маркер стороны следующего выравнивания (Право -> Низ -> Лево -> Верх) + яркая вспышка при совпадении!
        if (unlocked >= 2)
        {
            float nextAng = cap.NextAlignmentAngle;
            float outerR = cap.GetCircleRadius(unlocked - 1);
            Vector2 nextMarkerSc = centerSc + nextAng.ToRotationVector2() * (outerR + 8f);
            sb.Draw(tapered, nextMarkerSc, null, Emission(pureWhite, 0.58f), nextAng, tapOrig, new Vector2(22f / tapered.Width, 3.8f / tapered.Height), SpriteEffects.None, 0f);
        }

        if (cap.AlignmentFlash01 > 0.02f && unlocked >= 2)
        {
            float alignAng = cap.LastAlignmentAngle;
            float fa = cap.AlignmentFlash01;
            float maxR = cap.GetCircleRadius(unlocked - 1) + 52f;
            sb.Draw(ribbon, centerSc, null, Emission(pureWhite, 0.78f * fa), alignAng, ribOrig, new Vector2(maxR / ribbon.Width, (16f * fa) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, centerSc, null, Emission(goldRing, 0.48f * fa), alignAng, ribOrig, new Vector2((maxR + 46f) / ribbon.Width, (28f * fa) / ribbon.Height), SpriteEffects.None, 0f);
        }

        // 2. Рисуем каждый открытый круг (R1=74, R2=112, R3=150) + его яркую БЕЛУЮ ЗОНУ!
        for (int c = 0; c < unlocked; c++)
        {
            float radius = cap.GetCircleRadius(c);
            float zoneAngle = cap.GetCircleWhiteZoneAngle(c);
            float halfArc = CovenantAstrolabePlayer.GetCircleWhiteZoneHalfArc(c);

            // Тонкое золотое руническое кольцо-основа (чётко видно границу каждого круга)
            float ringDiam = radius * 2.0f;
            sb.Draw(runeRing, centerSc, null, Emission(goldRing, 0.56f), (c % 2 == 0 ? 1f : -1f) * time * 0.45f, runeRing.Size() * 0.5f, ringDiam / runeRing.Width, SpriteEffects.None, 0f);

            // ЯРКАЯ БЕЛАЯ ДУГА-ЗОНА на этом круге (плавный заострённый белый серп — 0 обрезанных краёв!)
            const int arcPts = 13;
            Span<Vector2> zonePts = stackalloc Vector2[arcPts];
            for (int i = 0; i < arcPts; i++)
            {
                float frac = i / (float)(arcPts - 1);
                float a = zoneAngle - halfArc + frac * (halfArc * 2f);
                zonePts[i] = centerWorld + a.ToRotationVector2() * radius;
            }

            int mid = arcPts / 2;
            Span<Vector2> halfA = stackalloc Vector2[mid + 1];
            Span<Vector2> halfB = stackalloc Vector2[arcPts - mid];
            for (int k = 0; k <= mid; k++) halfA[k] = zonePts[mid - k];
            for (int k = 0; k < halfB.Length; k++) halfB[k] = zonePts[mid + k];

            DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA, 16f, goldRing, new Color(235, 246, 255), pureWhite, 0.98f, 0.25f, 1.15f, 1.10f, 0.55f, 2f, view);
            DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB, 16f, goldRing, new Color(235, 246, 255), pureWhite, 0.98f, 0.25f, 1.15f, 1.10f, 0.55f, 2f, view);

            // Светящиеся белые риски-ограничители по краям сектора + мягкое свечение наружу!
            Vector2 zoneMidWorld = centerWorld + zoneAngle.ToRotationVector2() * radius;
            Vector2 zoneMidSc = zoneMidWorld - Main.screenPosition;
            Lighting.AddLight(zoneMidWorld, new Vector3(0.95f, 0.96f, 1.0f));
            sb.Draw(bloom, zoneMidSc, null, Emission(pureWhite, 0.55f), 0f, bloom.Size() * 0.5f, 52f / bloom.Width, SpriteEffects.None, 0f);

            for (int edge = -1; edge <= 1; edge += 2)
            {
                float ea = zoneAngle + edge * halfArc;
                Vector2 eSc = centerSc + ea.ToRotationVector2() * (radius - 6f);
                sb.Draw(tapered, eSc, null, Emission(pureWhite, 0.92f), ea, tapOrig, new Vector2(18f / tapered.Width, 3.2f / tapered.Height), SpriteEffects.None, 0f);
            }
        }
    }

    internal static void DrawAllCovenantWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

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

        // 1. 3 концентрических круга с белыми зонами усиления вокруг игроков с Covenant!
        for (int pi = 0; pi < Main.maxPlayers; pi++)
        {
            Player pl = Main.player[pi];
            if (!pl.active || pl.dead || pl.invis) continue;
            if (pl.TryGetModPlayer(out CovenantAstrolabePlayer cap) && cap.IsHoldingCovenant)
                DrawCovenantWhiteZoneCircles(sb, pl, cap, time, view);
        }

        Color goldDark = new(78, 52, 10);
        Color warmAmber = new(242, 178, 52);
        Color solarGold = new(255, 228, 122);
        Color pureIvory = Color.White;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxCovVfx; i++)
        {
            ref readonly CovenantVfx v = ref _covVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(18f, 105f * v.Scale, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                Lighting.AddLight(v.WorldPos, new Vector3(1.25f, 1.08f, 0.56f) * fade);
                sb.Draw(bloom, sc, null, Emission(solarGold, 0.80f * fade), 0f, bloom.Size() * 0.5f, (d * 1.0f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(pureIvory, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(48f, 155f * v.Scale, ease), v.Angle + p * 1.5f + v.Seed, warmAmber, solarGold, pureIvory, 1.05f * fade, 1.55f, 0.16f, view);
                DrawSharpCrossFlare(sc, v.Angle, p, 165f * v.Scale, 13f * v.Scale, goldDark, solarGold, pureIvory, fade, 0.82f);
            }
            else if (v.Kind == 2)
            {
                // Вспышка БЕЛЫМ СВЯТЫМ КРЕСТОМ при пролёте через белую зону круга!
                float d = MathHelper.Lerp(22f, 118f * v.Scale, ease);
                sb.Draw(bloom, sc, null, Emission(pureIvory, 0.90f * fade), 0f, bloom.Size() * 0.5f, (d * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(pureIvory, 0.95f * fade), v.Angle, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, 165f * v.Scale, 16f * v.Scale, warmAmber, pureIvory, pureIvory, fade, 0.96f);
            }
            else if (v.Kind == 3)
            {
                float d = MathHelper.Lerp(v.Scale * 1.3f, v.Scale * 2.4f, ease);
                sb.Draw(shock, sc, null, Emission(pureIvory, 0.92f * fade), p * 2f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sc, v.Scale * 2.5f, time * 1.8f + v.Seed, warmAmber, solarGold, pureIvory, 1.15f * fade, 1.60f, 0.16f, view);
            }
            else if (v.Kind == 4)
            {
                DrawSeraphicRiftSlash(sc, v.Angle, p, MathHelper.Lerp(48f, 145f * v.Scale, ease), MathHelper.Lerp(26f, 5f, p), goldDark, warmAmber, solarGold, pureIvory, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, 135f * v.Scale, 12f * v.Scale, goldDark, solarGold, pureIvory, fade, 0.84f);
            }
            else if (v.Kind == 5)
            {
                BurningShockwaveProfile w = CovenantBoostWave with { MaxRadiusPx = 195f * (v.Scale * 0.65f), Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.32f, transformMatrix: view);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(95f, 340f, ease), time * 2.0f + v.Seed, warmAmber, solarGold, pureIvory, 1.45f * fade, 1.75f, 0.16f, view);
                DrawSharpCrossFlare(sc, v.Angle, p, 285f, 22f, goldDark, solarGold, pureIvory, fade, 0.92f);
            }
        }

        sb.End();
    }
}

public sealed class CovenantVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawCovAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawCovAfterProjectiles;
        EffectDrawing.ClearCovenantVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearCovenantVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateCovenantVfx();

    private static void DrawCovAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllCovenantWorldVfx(Main.spriteBatch);
    }
}
