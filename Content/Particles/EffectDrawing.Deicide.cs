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
    public static readonly ParticleSystemStyle DeicidePlasmaSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(5, 0, 2),
        MainColor = new Color(226, 8, 18),
        CoreColor = new Color(255, 86, 44),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle DeicideVoidEmberParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(4, 0, 2),
        MainColor = new Color(186, 6, 16),
        CoreColor = new Color(255, 68, 36),
        Lifetime = 18,
        Drag = 0.90f,
        StretchBySpeed = 5.6f
    };

    // Плотная ало-чёрная ударная волна (без выбеленного розового!)
    private static readonly BurningShockwaveProfile DeicideCrimsonWave = BurningShockwaveProfile.SolarCrimson with
    {
        CoreColor = new Color(255, 76, 38),
        MidColor = new Color(216, 8, 18),
        TrailColor = new Color(8, 0, 3),
        StartRadiusPx = 22f,
        MaxRadiusPx = 340f,
        EdgeThicknessPx = 30f,
        TrailLengthPx = 156f,
        EdgeJaggednessPx = 26f,
        NoiseFrequency = 9.6f,
        TrailTurbulence = 0.84f,
        FlowSpeed = 5.4f,
        ExpandEasePower = 2.32f
    };

    private struct DeicideTransientVfx
    {
        public bool Active;
        // 1 = LungeSwordBeam, 2 = Circular360Ring, 3 = BlastRecoilMuzzle, 4 = PlasmaDetonation,
        // 5 = SlashHit, 6 = VortexBurst, 7 = Sphere3DSlashes, 8 = DeathBeamMuzzleBurst,
        // 9 = PostBeamFullScreenDeathStar, 10 = BlackFlameBoltPop
        public byte Kind;
        public byte Flags; // bit0 = fullCircle2D (для Kind 2)
        public int FollowOwner; // >= 0 -> жёстко следует за игроком!
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxDeicideVfx = 72;
    private static readonly DeicideTransientVfx[] _deicideVfx = new DeicideTransientVfx[MaxDeicideVfx];
    private static int _deicideVfxCursor;

    internal static float ComputeDeicideSymmetricPitch(float aimAngle)
    {
        float sinA = Math.Clamp(MathF.Sin(aimAngle), -1f, 1f);
        float cosSign = MathF.Cos(aimAngle) >= 0f ? 1f : -1f;
        return MathF.Asin(sinA) * cosSign;
    }

    public static void SpawnDeicidePiercingSwordBeam(Vector2 originWorld, float angle, float lengthPx = 750f)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 1, FollowOwner = -1, WorldPos = originWorld, Angle = angle,
            RadiusPx = lengthPx, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        Vector2 dir = angle.ToRotationVector2();
        SpawnParallaxNeedleWave(originWorld + dir * 48f, 26, 14f, 52f, new Color(226, 8, 18), new Color(255, 86, 44), 0.90f, 9, 18, 1.52f, coneAngle: angle, coneSpread: 0.72f);
        SpawnParallaxNeedleWave(originWorld + dir * 48f, 20, 12f, 44f, new Color(6, 0, 2), new Color(220, 8, 18), 0.90f, 9, 18, 1.40f, coneAngle: angle, coneSpread: 0.45f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, originWorld + dir * 64f, 16, 4f, 16f, 0.90f, 1.75f);
    }

    public static void SpawnDeicide3DSlashSphere(Vector2 centerWorld, float radiusPx = 640f, int followOwner = -1)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 7, FollowOwner = followOwner, WorldPos = centerWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 30, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(centerWorld, 44, 16f, 66f, new Color(226, 8, 18), new Color(255, 78, 42), 0.90f, 12, 24, 1.85f);
        SpawnParallaxNeedleWave(centerWorld, 32, 14f, 56f, new Color(5, 0, 2), new Color(220, 8, 18), 0.90f, 11, 22, 1.68f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, centerWorld, 28, 5f, 22f, 1.05f, 2.15f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, centerWorld, 22, 4f, 18f, 1.05f, 1.95f);
    }

    public static void SpawnDeicideCircular360Burst(Vector2 centerWorld, float radiusPx = 560f, int followOwner = -1, bool fullCircle2D = false)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 2, Flags = fullCircle2D ? (byte)1 : (byte)0, FollowOwner = followOwner,
            WorldPos = centerWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = fullCircle2D ? 24 : 20, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(centerWorld, fullCircle2D ? 36 : 26, 14f, fullCircle2D ? 58f : 46f, new Color(226, 8, 18), new Color(5, 0, 2), 0.90f, 10, 20, fullCircle2D ? 1.72f : 1.45f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, centerWorld, fullCircle2D ? 22 : 14, 4.5f, 18f, 0.95f, 1.85f);
    }

    public static void SpawnDeicideRecoilMuzzle(Vector2 muzzleWorld, float fireAngle)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 3, FollowOwner = -1, WorldPos = muzzleWorld, Angle = fireAngle,
            RadiusPx = 152f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 28, 14f, 48f, new Color(226, 8, 18), new Color(255, 86, 44), 0.90f, 10, 20, 1.55f, coneAngle: fireAngle, coneSpread: 0.90f);
        SpawnParallaxNeedleWave(muzzleWorld, 18, 12f, 38f, new Color(5, 0, 2), new Color(220, 8, 18), 0.90f, 9, 18, 1.38f, coneAngle: fireAngle + MathHelper.Pi, coneSpread: 0.95f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, muzzleWorld, 18, 4f, 16f, 0.95f, 1.85f);
    }

    public static void SpawnDeicidePlasmaDetonation(Vector2 epicenterWorld, float radiusPx = 425f)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 4, FollowOwner = -1, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 32, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 34, 14f, 52f, new Color(226, 8, 18), new Color(255, 86, 44), 0.90f, 12, 24, 1.62f);
        SpawnParallaxNeedleWave(epicenterWorld, 24, 12f, 44f, new Color(5, 0, 2), new Color(216, 8, 18), 0.90f, 10, 20, 1.45f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, epicenterWorld, 22, 4.5f, 18f, 1.0f, 1.95f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, epicenterWorld, 18, 3.5f, 15f, 1.0f, 1.85f);
    }

    public static void SpawnDeicideBlackFlamePop(Vector2 epicenterWorld, float radiusPx = 175f)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 10, FollowOwner = -1, WorldPos = epicenterWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 22, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(epicenterWorld, 16, 10f, 34f, new Color(5, 0, 2), new Color(226, 8, 18), 0.90f, 8, 16, 1.25f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, epicenterWorld, 12, 3.5f, 14f, 0.90f, 1.70f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, epicenterWorld, 10, 3.5f, 14f, 0.85f, 1.55f);
    }

    public static void SpawnDeicideSlashHit(Vector2 hitWorld, float slashAngle)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 5, FollowOwner = -1, WorldPos = hitWorld, Angle = slashAngle,
            RadiusPx = 118f, Age = 0, MaxAge = 14, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(hitWorld, 10, 9f, 28f, new Color(226, 8, 18), new Color(255, 86, 44), 0.89f, 7, 14, 1.15f);
    }

    public static void SpawnDeicideVortexBurst(Vector2 centerWorld, float radiusPx = 218f)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 6, FollowOwner = -1, WorldPos = centerWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 24, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(centerWorld, 22, 12f, 42f, new Color(226, 8, 18), new Color(255, 86, 44), 0.90f, 9, 18, 1.40f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, centerWorld, 16, 4f, 15f, 0.90f, 1.70f);
    }

    public static void SpawnDeicideDeathCataclysmBurst(Vector2 muzzleWorld, float aimAngle)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 8, FollowOwner = -1, WorldPos = muzzleWorld, Angle = aimAngle,
            RadiusPx = 425f, Age = 0, MaxAge = 34, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(muzzleWorld, 48, 16f, 64f, new Color(226, 8, 18), new Color(255, 86, 44), 0.90f, 12, 26, 1.85f, coneAngle: aimAngle, coneSpread: 1.15f);
        SpawnParallaxNeedleWave(muzzleWorld, 34, 14f, 54f, new Color(4, 0, 2), new Color(220, 8, 18), 0.90f, 12, 24, 1.72f, coneAngle: aimAngle + MathHelper.Pi, coneSpread: 1.25f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, muzzleWorld, 32, 5f, 22f, 1.10f, 2.25f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, muzzleWorld, 24, 4f, 18f, 1.05f, 2.05f);
    }

    /// <summary>
    /// Финальный пост-лазерный взрыв лука: гигантская ало-багровая звезда с чёрными молниями
    /// вверх, вниз и по бокам НА ВЕСЬ ЭКРАН!
    /// </summary>
    public static void SpawnDeicideFullScreenStarBurst(Vector2 centerWorld, int followOwner = -1)
    {
        if (Main.dedServ)
            return;

        _deicideVfx[_deicideVfxCursor] = new DeicideTransientVfx
        {
            Active = true, Kind = 9, FollowOwner = followOwner, WorldPos = centerWorld, Angle = 0f,
            RadiusPx = 1580f, Age = 0, MaxAge = 40, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _deicideVfxCursor = (_deicideVfxCursor + 1) % MaxDeicideVfx;

        SpawnParallaxNeedleWave(centerWorld, 56, 18f, 74f, new Color(226, 8, 18), new Color(255, 84, 42), 0.90f, 14, 28, 2.15f);
        SpawnParallaxNeedleWave(centerWorld, 44, 16f, 64f, new Color(4, 0, 2), new Color(226, 8, 18), 0.90f, 14, 26, 1.95f);
        ParticleSystem.SpawnBurst(DeicidePlasmaSparkParticle, centerWorld, 38, 6f, 26f, 1.15f, 2.40f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, centerWorld, 30, 5f, 22f, 1.10f, 2.20f);
    }

    internal static void ClearDeicideVfx() => Array.Clear(_deicideVfx, 0, _deicideVfx.Length);

    internal static void UpdateDeicideVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxDeicideVfx; i++)
        {
            if (!_deicideVfx[i].Active) continue;
            _deicideVfx[i].Age++;
            if (_deicideVfx[i].FollowOwner >= 0 && _deicideVfx[i].FollowOwner < Main.maxPlayers)
            {
                Player p = Main.player[_deicideVfx[i].FollowOwner];
                if (p.active && !p.dead)
                    _deicideVfx[i].WorldPos = p.MountedCenter;
            }
            if (_deicideVfx[i].Age >= _deicideVfx[i].MaxAge)
                _deicideVfx[i].Active = false;
        }
    }

    // =========================================================================
    // 0. НОВАЯ ЧЁТКАЯ ВЕКТОРНАЯ 2.5D-ПЕЧАТЬ СМЕРТИ (БЕЗ МЫЛЬНОГО DemonicRuneRing!)
    //    Строго в 2.5D перспективе перпендикулярно лучу: двойной 6-лучевой контур,
    //    острые обсидиановые шипы, ромбы в вершинах и встречно вращающийся передний затвор!
    // =========================================================================

    private static void DrawDeicide25DDeathSealLayer(
        SpriteBatch sb,
        Vector2 screenCenter,
        float aimAngle,
        float radiusPx,
        float foreshorten,
        float spinRad,
        float opacity,
        bool withOuterSpikes)
    {
        if (opacity <= 0.01f || radiusPx < 8f)
            return;

        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(118, 4, 14);
        Color denseCrimson = new(226, 8, 18);
        Color hotScarlet = new(255, 68, 34);
        Color razorCore = new(255, 198, 142);

        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        Vector2 axisAlong = aimAngle.ToRotationVector2();
        Vector2 axisPerp = new(-axisAlong.Y, axisAlong.X);

        Vector2 Proj(float a, float r)
        {
            return screenCenter + axisAlong * (MathF.Cos(a) * r * foreshorten) + axisPerp * (MathF.Sin(a) * r);
        }

        // 1. Внешнее, среднее и внутреннее чёткие 2.5D кольца
        Vector2 outerS = new((radiusPx * 2.08f * foreshorten) / shock.Width, (radiusPx * 2.08f) / shock.Height);
        sb.Draw(shock, screenCenter, null, Surface(pitchBlack, 0.96f * opacity), aimAngle, shock.Size() * 0.5f, outerS * 1.07f, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(denseCrimson, 0.98f * opacity), aimAngle, shock.Size() * 0.5f, outerS, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(hotScarlet, 0.88f * opacity), aimAngle, shock.Size() * 0.5f, outerS * 0.92f, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Surface(pitchBlack, 0.90f * opacity), aimAngle, shock.Size() * 0.5f, outerS * 0.72f, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(deepBurgundy, 0.92f * opacity), aimAngle, shock.Size() * 0.5f, outerS * 0.69f, SpriteEffects.None, 0f);

        float lineScale = Math.Clamp(radiusPx / 120f, 0.65f, 2.2f);

        // 2. Векторный 6-лучевой гексаграмм-кристалл (2 скрещённых треугольника + внутренний шестиугольник!)
        Span<Vector2> vOuter = stackalloc Vector2[6];
        for (int i = 0; i < 6; i++)
            vOuter[i] = Proj(spinRad + i * (MathHelper.TwoPi / 6f), radiusPx * 0.93f);

        for (int i = 0; i < 6; i++)
        {
            Vector2 pA = vOuter[i];
            Vector2 pB = vOuter[(i + 2) % 6]; // Хорды двух скрещённых равносторонних треугольников!
            DrawBeamSegment(sb, pA, pB, 7.6f * lineScale, Surface(pitchBlack, 0.95f * opacity));
            DrawBeamSegment(sb, pA, pB, 4.4f * lineScale, Emission(denseCrimson, 0.98f * opacity));
            DrawBeamSegment(sb, pA, pB, 2.0f * lineScale, Emission(hotScarlet, 0.96f * opacity));
            DrawBeamSegment(sb, pA, pB, 0.85f * lineScale, Emission(razorCore, 0.90f * opacity));
        }

        // 3. Внутренний перевёрнутый рунный 6-угольник (контр-вращение)
        Span<Vector2> vInner = stackalloc Vector2[6];
        for (int i = 0; i < 6; i++)
            vInner[i] = Proj(-spinRad * 1.35f + i * (MathHelper.TwoPi / 6f), radiusPx * 0.66f);

        for (int i = 0; i < 6; i++)
        {
            Vector2 pA = vInner[i];
            Vector2 pB = vInner[(i + 1) % 6];
            DrawBeamSegment(sb, pA, pB, 5.2f * lineScale, Surface(pitchBlack, 0.92f * opacity));
            DrawBeamSegment(sb, pA, pB, 2.8f * lineScale, Emission(denseCrimson, 0.92f * opacity));
            DrawBeamSegment(sb, pA, pB, 1.1f * lineScale, Emission(razorCore, 0.86f * opacity));
        }

        // 4. Чёткие 24 радиальных зуба-риски по ободу (чистая готическая геометрия без мыла!)
        if (withOuterSpikes)
        {
            const int ticks = 24;
            for (int k = 0; k < ticks; k++)
            {
                float a = -spinRad * 0.55f + k * (MathHelper.TwoPi / ticks);
                bool major = (k % 4 == 0);
                Vector2 pIn = Proj(a, radiusPx * (major ? 0.92f : 0.96f));
                Vector2 pOut = Proj(a, radiusPx * (major ? 1.18f : 1.07f));
                Vector2 seg = pOut - pIn;
                float segLen = seg.Length();
                if (segLen < 1.5f) continue;

                float segAng = seg.ToRotation();
                Vector2 mid = (pIn + pOut) * 0.5f;
                float spW = (major ? 7.5f : 3.2f) * lineScale;
                sb.Draw(diamond, mid, null, Surface(pitchBlack, 0.92f * opacity), segAng, diamond.Size() * 0.5f, new Vector2((segLen * 1.25f) / diamond.Width, (spW * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, mid, null, Emission(major ? hotScarlet : denseCrimson, 0.94f * opacity), segAng, diamond.Size() * 0.5f, new Vector2(segLen / diamond.Width, spW / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        // 5. Яркие острые узлы-звёзды на 6 вершинах печати
        for (int i = 0; i < 6; i++)
        {
            float fSize = 24f * lineScale;
            sb.Draw(star, vOuter[i], null, Emission(hotScarlet, 0.94f * opacity), aimAngle, star.Size() * 0.5f, new Vector2(fSize / star.Width, (3.2f * lineScale) / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, vOuter[i], null, Emission(razorCore, 0.92f * opacity), aimAngle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((fSize * 0.85f) / star.Width, (2.4f * lineScale) / star.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawDeicide25DDeathSeal(
        SpriteBatch sb,
        Vector2 worldCenter,
        float aimAngle,
        float radiusPx,
        float spinRad,
        float opacity)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 scMain = worldCenter - Main.screenPosition;
        Vector2 scFront = scMain + fwd * (radiusPx * 0.24f);

        // Задняя большая 2.5D-печать + передний контр-вращающийся 2.5D-коллиматор (объёмная глубина!)
        DrawDeicide25DDeathSealLayer(sb, scMain, aimAngle, radiusPx, foreshorten: 0.30f, spinRad, opacity, withOuterSpikes: true);
        DrawDeicide25DDeathSealLayer(sb, scFront, aimAngle, radiusPx * 0.58f, foreshorten: 0.28f, -spinRad * 1.45f, opacity * 0.92f, withOuterSpikes: false);
    }

    // =========================================================================
    // 1. КОНЦЕНТРАЦИЯ АЛО-ЧЁРНОЙ ЭНЕРГИИ СМЕРТИ НА ТЕТИВЕ (УДАРЫ 7, 8 И ФИНАЛ 10B)
    // =========================================================================

    public static void DrawDeicideCrimsonCharge(
        SpriteBatch sb,
        Vector2 orbWorld,
        float aimAngle,
        float charge01,
        bool isDeathFinale,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || charge01 <= 0.02f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 sc = orbWorld - Main.screenPosition;

        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(118, 4, 14);
        Color denseCrimson = new(226, 8, 18);
        Color hotScarlet = new(255, 64, 34);
        Color razorCore = new(255, 178, 128);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;

        float scaleBoost = isDeathFinale ? 1.85f : 1.0f;
        float jitter = (isDeathFinale ? 5.2f : 2.6f) * t;
        Vector2 jSc = sc + Main.rand.NextVector2Circular(jitter, jitter);
        float orbDiam = MathHelper.Lerp(26f, 96f, ease) * scaleBoost;

        sb.Draw(bloom, jSc, null, Surface(pitchBlack, 0.96f * ease), 0f, bloom.Size() * 0.5f, (orbDiam * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, jSc, null, Emission(deepBurgundy, 0.85f * ease), 0f, bloom.Size() * 0.5f, (orbDiam * 1.38f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, jSc, null, Emission(denseCrimson, 0.92f * ease), 0f, bloom.Size() * 0.5f, (orbDiam * 0.88f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, jSc, null, Surface(pitchBlack, 0.98f * t), 0f, bloom.Size() * 0.5f, (orbDiam * 0.42f) / bloom.Width, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(118f * scaleBoost, 30f * scaleBoost, ease);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, jSc, null, Surface(pitchBlack, 0.94f * t), aimAngle, shock.Size() * 0.5f, s25 * 1.14f, SpriteEffects.None, 0f);
        sb.Draw(shock, jSc, null, Emission(denseCrimson, 0.96f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        float snap = MathF.Floor(time * 28f);
        int bolts = isDeathFinale ? 6 : 4;
        for (int k = 0; k < bolts; k++)
        {
            float a = aimAngle + k * (MathHelper.TwoPi / bolts) + time * 5.2f + seed;
            float reach = orbDiam * (isDeathFinale ? 0.95f : 0.72f);
            Vector2 pOuter = jSc + a.ToRotationVector2() * reach;
            DrawUltraHDLightning(sb, pOuter, jSc, snap * 7.3f + k * 23f + seed, (isDeathFinale ? 3.2f : 2.2f) * t, 18f, 0.94f * t, pitchBlack, denseCrimson, hotScarlet, spawnBranches: isDeathFinale);
        }

        if (isDeathFinale)
        {
            // Чёткая 2.5D-печать на зарядке (вместо DemonicRuneRing!)
            DrawDeicide25DDeathSeal(sb, orbWorld, aimAngle, MathHelper.Lerp(48f, 165f, ease), time * 5.2f + seed, 0.94f * t);
            DrawRadialBlackFlameTongues(sb, jSc, orbDiam * 0.72f, t * 0.65f, seed, 12, pitchBlack, denseCrimson, hotScarlet, 0.92f * t);
        }

        sb.Draw(star, jSc, null, Emission(hotScarlet, 0.96f * t), aimAngle, star.Size() * 0.5f, new Vector2((orbDiam * 1.45f) / star.Width, (6.0f * scaleBoost) / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, jSc, null, Emission(razorCore, 0.92f * t), aimAngle, star.Size() * 0.5f, new Vector2((orbDiam * 1.05f) / star.Width, (2.6f * scaleBoost) / star.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 2. ПЛОТНАЯ АЛАЯ 3D-ДУГА РАЗРЕЗА + ТРЕЙЛ С ЧЁРНО-БАГРОВЫМИ МОЛНИЯМИ
    //    Поддерживает вертикальные, диагональные (customPlaneRot), полные 360° и строго горизонтальные удары!
    // =========================================================================

    public static void DrawDeicide3DSlashArc(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float baseAimAngle,
        float currentLocalAngle,
        float sweepDirection,
        float radiusPx,
        float perspectiveTiltY,
        float arcSpanRad,
        float opacity,
        float seed,
        bool strictlyHorizontal = false,
        float maxWidthPx = 48f,
        float customPlaneRot = float.NaN,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(118, 4, 14);
        Color denseCrimson = new(226, 8, 18);
        Color hotScarlet = new(255, 64, 34);

        const int pts = 22;
        Span<Vector2> arcPts = stackalloc Vector2[pts];
        float tiltScaleY = Math.Clamp(1f - perspectiveTiltY, 0.16f, 1.0f);
        float planeRot = strictlyHorizontal
            ? 0f
            : (!float.IsNaN(customPlaneRot) ? customPlaneRot : ComputeDeicideSymmetricPitch(baseAimAngle) * 0.22f);

        for (int i = 0; i < pts; i++)
        {
            float frac = i / (float)(pts - 1);
            float localA = currentLocalAngle - sweepDirection * frac * arcSpanRad;
            Vector2 localEll = new(MathF.Cos(localA) * radiusPx, MathF.Sin(localA) * radiusPx * tiltScaleY);
            arcPts[i] = pivotWorld + (planeRot != 0f ? localEll.RotatedBy(planeRot) : localEll);
        }

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: arcPts[0],
            trailWorld: arcPts,
            maxWidthPx: maxWidthPx,
            darkOutlineColor: pitchBlack,
            primaryGlowColor: denseCrimson,
            coreGlowColor: hotScarlet,
            opacity: 0.97f * opacity,
            darkAlpha: 0.95f,
            widthTaperPower: 1.28f,
            alphaFadePower: 1.44f,
            coreWidthRatio: 0.28f,
            headOverlapPx: 10f,
            transformMatrix: view
        );

        if (opacity > 0.16f)
        {
            float snap = MathF.Floor(Main.GlobalTimeWrappedHourly * 28f);
            DrawCrimsonLightning(arcPts[pts - 1], arcPts[0], 1f - opacity, seed, 0.78f * opacity, blackMode: true, tint: deepBurgundy, transformMatrix: view);

            Vector2 pHead = arcPts[0] - Main.screenPosition;
            Vector2 pQ1 = arcPts[pts / 3] - Main.screenPosition;
            Vector2 pQ2 = arcPts[(pts * 2) / 3] - Main.screenPosition;
            Vector2 pTail = arcPts[pts - 1] - Main.screenPosition;

            DrawUltraHDLightning(sb, pTail, pQ1, snap * 7.1f + seed, 3.6f * opacity, 24f, 0.96f * opacity, pitchBlack, deepBurgundy, denseCrimson, spawnBranches: true);
            DrawUltraHDLightning(sb, pQ2, pHead, snap * 9.3f + seed + 17f, 3.2f * opacity, 20f, 0.97f * opacity, pitchBlack, denseCrimson, hotScarlet, spawnBranches: true);

            if (!Main.gamePaused && Main.rand.NextBool(2))
            {
                int rIdx = Main.rand.Next(0, pts / 2);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? DeicidePlasmaSparkParticle : DeicideVoidEmberParticle,
                    arcPts[rIdx] + Main.rand.NextVector2Circular(12f, 12f),
                    Main.rand.NextVector2Circular(4.5f, 4.5f),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.35f),
                    lifetimeOverride: 12
                );
            }
        }
    }

    // =========================================================================
    // 3. АЛЫЙ ВЫСТРЕЛ С МОЛНИЕЙ (УДАРЫ 7, 8 И БЫСТРЫЕ ВЫСТРЕЛЫ 10A)
    // =========================================================================

    public static void DrawDeicideCrimsonLightningShot(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        float scale,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(122, 4, 14);
        Color denseCrimson = new(228, 8, 18);
        Color hotScarlet = new(255, 64, 32);
        Color razorCore = new(255, 182, 126);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: headWorld,
                trailWorld: trailWorld,
                maxWidthPx: 44f * scale,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: denseCrimson,
                coreGlowColor: hotScarlet,
                opacity: 0.98f,
                darkAlpha: 0.95f,
                widthTaperPower: 1.38f,
                alphaFadePower: 1.56f,
                coreWidthRatio: 0.28f,
                headOverlapPx: 10f * scale,
                transformMatrix: view
            );
        }

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;

        sb.Draw(bloom, headScreen, null, Surface(pitchBlack, 0.96f), 0f, bloom.Size() * 0.5f, (66f * scale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(deepBurgundy, 0.82f), 0f, bloom.Size() * 0.5f, (92f * scale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(denseCrimson, 0.88f), 0f, bloom.Size() * 0.5f, (62f * scale) / bloom.Width, SpriteEffects.None, 0f);

        Vector2 s25 = new((56f * scale * 0.32f) / shock.Width, (56f * scale) / shock.Height);
        sb.Draw(shock, headScreen - fwd * (14f * scale), null, Surface(pitchBlack, 0.92f), angle, shock.Size() * 0.5f, s25 * 1.15f, SpriteEffects.None, 0f);
        sb.Draw(shock, headScreen - fwd * (14f * scale), null, Emission(denseCrimson, 0.96f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        sb.Draw(diamond, headScreen + fwd * (8f * scale), null, Surface(pitchBlack, 0.98f), angle, diamond.Size() * 0.5f, new Vector2((118f * scale) / diamond.Width, (26f * scale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * (8f * scale), null, Emission(denseCrimson, 0.98f), angle, diamond.Size() * 0.5f, new Vector2((104f * scale) / diamond.Width, (18f * scale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * (12f * scale), null, Emission(hotScarlet, 0.98f), angle, star.Size() * 0.5f, new Vector2((94f * scale) / star.Width, (7.4f * scale) / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * (14f * scale), null, Emission(razorCore, 0.94f), angle, star.Size() * 0.5f, new Vector2((68f * scale) / star.Width, (2.6f * scale) / star.Height), SpriteEffects.None, 0f);

        if (trailWorld.Length >= 3)
        {
            float snap = MathF.Floor(time * 30f);
            Vector2 tailWorld = trailWorld[Math.Min(trailWorld.Length - 1, 7)];
            Vector2 tailSc = tailWorld - Main.screenPosition;
            DrawCrimsonLightning(tailWorld, headWorld, 0.25f, seed, 0.78f, blackMode: true, tint: deepBurgundy, transformMatrix: view);
            DrawUltraHDLightning(sb, tailSc, headScreen + fwd * (16f * scale), snap * 7.7f + seed, 3.4f * scale, 22f * scale, 0.96f, pitchBlack, denseCrimson, hotScarlet, spawnBranches: true);
            DrawUltraHDLightning(sb, tailSc, headScreen, snap * 11.3f + seed + 31f, 2.2f * scale, 16f * scale, 0.90f, pitchBlack, deepBurgundy, razorCore, spawnBranches: false);
        }
    }

    // =========================================================================
    // 4. ФИНАЛЬНЫЙ ВЫСТРЕЛ ЭНЕРГИИ СМЕРТИ НА ПОЛ-ЭКРАНА (УДАР 10B!)
    //    - Кастомный шейдер DeicideDeathBeam.fxb с чёрными молниями
    //    - Новая чёткая 2.5D-печать (вместо старого DemonicRuneRing)
    //    - Выраженный, увеличенный центральный крест прямо на дуле!
    // =========================================================================

    private static bool _checkedDeicideBeamFx;
    private static Effect? _deicideBeamFx;

    private static Effect? GetDeicideDeathBeamEffect()
    {
        if (!_checkedDeicideBeamFx)
        {
            _checkedDeicideBeamFx = true;
            const string path = "helluvia01/Content/Effects/DeicideDeathBeam";
            if (ModContent.FileExists(path + ".fxb"))
                _deicideBeamFx = GetShader(path);
            else if (ModContent.HasAsset(path))
                _deicideBeamFx = ModContent.Request<Effect>(path, AssetRequestMode.ImmediateLoad).Value;
        }
        return _deicideBeamFx is { IsDisposed: false } fx ? fx : null;
    }

    private static bool TryDrawDeicideDeathBeamShader(
        SpriteBatch sb,
        Vector2 startScreen,
        float aimAngle,
        float lengthPx,
        float visualWidthPx,
        float opacity,
        float seed,
        float surge,
        Matrix view)
    {
        if (Main.dedServ || lengthPx < 16f || visualWidthPx < 16f || opacity <= 0.01f)
            return false;

        Effect? fx = GetDeicideDeathBeamEffect();
        if (fx == null)
            return false;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float aspect = Math.Clamp(lengthPx / MathF.Max(64f, visualWidthPx), 1.6f, 14.0f);

        sb.End();
        fx.CurrentTechnique = fx.Techniques["DeicideDeathBeam"];
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
        fx.Parameters["uAspect"]?.SetValue(aspect);
        fx.Parameters["uSeed"]?.SetValue(seed);
        fx.Parameters["uSurge"]?.SetValue(Math.Clamp(surge, 0f, 1f));

        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            fx,
            view
        );
        sb.Draw(
            pixel,
            startScreen,
            null,
            Color.White,
            aimAngle,
            new Vector2(0f, pixel.Height * 0.5f),
            new Vector2(lengthPx / pixel.Width, visualWidthPx / pixel.Height),
            SpriteEffects.None,
            0f
        );
        sb.End();

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );
        return true;
    }

    /// <summary>
    /// Острый, контрастный и выраженный крест-вспышка в центре дула (чёрная обводка + алое пламя + ослепительная белая нить).
    /// </summary>
    private static void DrawDeicideProminentCenterCross(
        SpriteBatch sb,
        Vector2 screenCenter,
        float aimAngle,
        float armLenPx,
        float thicknessPx,
        float opacity)
    {
        Color pitchBlack = new(4, 0, 2);
        Color denseCrimson = new(228, 8, 18);
        Color hotScarlet = new(255, 74, 34);
        Color whiteCore = new(255, 240, 214);

        Texture2D tapered = TaperedRay;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        for (int arm = 0; arm < 4; arm++)
        {
            float a = aimAngle + arm * MathHelper.PiOver2;
            float len = arm % 2 == 0 ? armLenPx : (armLenPx * 0.94f);
            float th = arm % 2 == 0 ? thicknessPx : (thicknessPx * 0.90f);

            sb.Draw(tapered, screenCenter, null, Surface(pitchBlack, 0.96f * opacity), a, tapOrig, new Vector2((len * 1.06f) / tapered.Width, (th * 1.90f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, screenCenter, null, Emission(denseCrimson, 0.98f * opacity), a, tapOrig, new Vector2(len / tapered.Width, (th * 1.25f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, screenCenter, null, Emission(hotScarlet, 0.98f * opacity), a, tapOrig, new Vector2((len * 0.92f) / tapered.Width, (th * 0.62f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, screenCenter, null, Emission(whiteCore, 1.0f * opacity), a, tapOrig, new Vector2((len * 0.80f) / tapered.Width, (th * 0.24f) / tapered.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, screenCenter, null, Emission(whiteCore, 1.0f * opacity), aimAngle, diamond.Size() * 0.5f, new Vector2((thicknessPx * 2.4f) / diamond.Width, (thicknessPx * 1.4f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, screenCenter, null, Emission(whiteCore, 1.0f * opacity), aimAngle + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((thicknessPx * 2.2f) / diamond.Width, (thicknessPx * 1.3f) / diamond.Height), SpriteEffects.None, 0f);
    }

    public static void DrawDeicideDeathCataclysmBeam(
        SpriteBatch sb,
        Vector2 muzzleWorld,
        float aimAngle,
        float lengthPx,
        float halfScreenWidthPx,
        float lifeProgress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeProgress >= 1f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        float envIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeProgress / 0.09f, 0f, 1f));
        float envOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeProgress) / 0.26f, 0f, 1f));
        float alpha = envIn * envOut;
        if (alpha <= 0.01f)
            return;

        float expand = 1f - MathF.Pow(1f - Math.Clamp(lifeProgress / 0.18f, 0f, 1f), 2.4f);
        float w = halfScreenWidthPx * (0.68f + 0.32f * expand) * MathHelper.Lerp(0.35f, 1.0f, envOut);

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);
        Vector2 endWorld = muzzleWorld + fwd * lengthPx;
        Vector2 sA = muzzleWorld - Main.screenPosition;
        Vector2 sB = endWorld - Main.screenPosition;

        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(118, 4, 14);
        Color denseCrimson = new(228, 8, 18);
        Color hotScarlet = new(255, 62, 30);
        Color razorCore = new(255, 192, 138);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        for (int li = 0; li <= 12; li++)
            Lighting.AddLight(Vector2.Lerp(muzzleWorld, endWorld, li / 12f), new Vector3(1.55f, 0.10f, 0.16f) * alpha);

        // 1. Внешняя глубокая подложка + КАСТОМНЫЙ ШЕЙДЕР DeicideDeathBeam с чёрными молниями!
        sb.Draw(ribbon, sA, null, Surface(pitchBlack, 0.86f * alpha), aimAngle, ribOrig, new Vector2(lengthPx / ribbon.Width, (w * 1.18f) / ribbon.Height), SpriteEffects.None, 0f);

        float surge = Math.Clamp(1f - lifeProgress * 2.2f, 0f, 1f);
        bool drewCustomShader = TryDrawDeicideDeathBeamShader(
            sb, sA, aimAngle, lengthPx, w * 1.18f, alpha, seed, surge, view
        );

        if (!drewCustomShader)
        {
            sb.Draw(ribbon, sA, null, Emission(deepBurgundy, 0.72f * alpha), aimAngle, ribOrig, new Vector2(lengthPx / ribbon.Width, (w * 1.06f) / ribbon.Height), SpriteEffects.None, 0f);
            const int segs = 14;
            Span<Vector2> pts = stackalloc Vector2[segs];
            for (int k = 0; k < segs; k++)
            {
                float u = k / (float)(segs - 1);
                float wobble = MathF.Sin(u * MathHelper.TwoPi * 2.5f - time * 24f + seed) * 10f * u;
                pts[k] = Vector2.Lerp(muzzleWorld, endWorld, u) + perp * wobble;
            }
            DrawCurvedRibbonMesh(pts, w * 0.96f, pitchBlack, deepBurgundy, denseCrimson, scrollSpeed: 14f, turbulence: 0.85f, opacity: 0.96f * alpha, taperStart: false, taperEnd: true, transformMatrix: view);
            DrawCurvedRibbonMesh(pts, w * 0.58f, pitchBlack, denseCrimson, hotScarlet, scrollSpeed: 18f, turbulence: 0.62f, opacity: 0.98f * alpha, taperStart: false, taperEnd: true, transformMatrix: view);
            sb.Draw(ribbon, sA, null, Surface(pitchBlack, 0.95f * alpha), aimAngle, ribOrig, new Vector2((lengthPx * 0.94f) / ribbon.Width, (w * 0.24f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, sA, null, Emission(hotScarlet, 0.98f * alpha), aimAngle, ribOrig, new Vector2((lengthPx * 0.92f) / ribbon.Width, (w * 0.11f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(ribbon, sA, null, Emission(razorCore, 0.88f * alpha), aimAngle, ribOrig, new Vector2((lengthPx * 0.90f) / ribbon.Width, (w * 0.024f) / ribbon.Height), SpriteEffects.None, 0f);

        // 2. Объёмные чёрные молнии пустоты вдоль луча
        float snap = MathF.Floor(time * 32f);
        DrawCrimsonLightning(muzzleWorld, endWorld, lifeProgress, seed, 0.95f * alpha, blackMode: true, tint: denseCrimson, transformMatrix: view);
        DrawCrimsonLightning(muzzleWorld + perp * (w * 0.14f), endWorld + perp * (w * 0.20f), lifeProgress, seed + 13.7f, 0.82f * alpha, blackMode: true, tint: deepBurgundy, transformMatrix: view);
        DrawCrimsonLightning(muzzleWorld - perp * (w * 0.14f), endWorld - perp * (w * 0.20f), lifeProgress, seed + 29.3f, 0.82f * alpha, blackMode: true, tint: deepBurgundy, transformMatrix: view);
        for (int b = 0; b < 4; b++)
        {
            float lat = ((b - 1.5f) / 1.5f) * (w * 0.36f);
            Vector2 p0 = sA + perp * (lat * 0.42f);
            Vector2 p1 = sB + perp * lat;
            bool outerBlack = (b == 0 || b == 3);
            DrawUltraHDLightning(
                sb, p0, p1,
                snap * 7.3f + b * 29f + seed,
                (outerBlack ? 4.4f : 5.2f) * alpha,
                46f,
                0.96f * alpha,
                outerBlack ? denseCrimson : pitchBlack,
                outerBlack ? pitchBlack : denseCrimson,
                outerBlack ? pitchBlack : hotScarlet,
                spawnBranches: true
            );
        }

        // 3. Бегущие вперёд 2.5D-кольца сжатия
        for (int r = 0; r < 5; r++)
        {
            float rf = ((r / 5f) + time * 2.8f) % 1f;
            float rFade = MathF.Sin(rf * MathHelper.Pi) * alpha;
            Vector2 rSc = Vector2.Lerp(sA + fwd * 45f, sB, rf);
            float rd = w * MathHelper.Lerp(0.95f, 1.38f, rf);
            Vector2 r25 = new((rd * 0.28f) / shock.Width, rd / shock.Height);
            sb.Draw(shock, rSc, null, Surface(pitchBlack, 0.92f * rFade), aimAngle, shock.Size() * 0.5f, r25 * 1.12f, SpriteEffects.None, 0f);
            sb.Draw(shock, rSc, null, Emission(denseCrimson, 0.96f * rFade), aimAngle, shock.Size() * 0.5f, r25, SpriteEffects.None, 0f);
        }

        // 4. НОВАЯ ЧЁТКАЯ 2.5D-ПЕЧАТЬ НА ДУЛЕ + ВЫРАЖЕННЫЙ УВЕЛИЧЕННЫЙ КРЕСТ В ЦЕНТРЕ!
        DrawDeicide25DDeathSeal(sb, muzzleWorld + fwd * 14f, aimAngle, w * 0.62f, time * 5.2f + seed, alpha);
        DrawRadialBlackFlameTongues(sb, sA, w * 0.60f, lifeProgress * 0.85f, seed, 16, pitchBlack, denseCrimson, hotScarlet, 0.94f * alpha);
        DrawSapphireRays(sb, sA, w * 1.48f, aimAngle + time * 1.8f, pitchBlack, denseCrimson, hotScarlet, 1.42f * alpha, 1.80f, 0.16f, view);
        sb.Draw(bloom, sA, null, Surface(pitchBlack, 0.92f * alpha), 0f, bloom.Size() * 0.5f, (w * 0.62f) / bloom.Width, SpriteEffects.None, 0f);

        // Увеличенный, контрастный, выраженный крест в центре!
        DrawSharpCrossFlare(sA, aimAngle, lifeProgress * 0.42f, w * 2.28f, 38f, pitchBlack, denseCrimson, razorCore, alpha, 0.94f);
        DrawDeicideProminentCenterCross(sb, sA, aimAngle, armLenPx: w * 1.08f, thicknessPx: 14.5f, opacity: alpha);
    }

    // =========================================================================
    // 5. ПКМ 3D-ВИХРЬ ПОЛЁТА ПО КУРСОРУ
    // =========================================================================

    public static void DrawDeicideCursorVortex(
        SpriteBatch sb,
        Vector2 playerWorld,
        ReadOnlySpan<Vector2> flightTrailWorld,
        Texture2D bowTex,
        Texture2D? glowTex,
        float spinAngle,
        float lifeProgress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        float envIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeProgress / 0.08f, 0f, 1f));
        float envOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeProgress) / 0.14f, 0f, 1f));
        float alpha = envIn * envOut;
        if (alpha <= 0.01f)
            return;

        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(118, 4, 14);
        Color denseCrimson = new(226, 8, 18);
        Color hotScarlet = new(255, 64, 34);

        if (flightTrailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: playerWorld,
                trailWorld: flightTrailWorld,
                maxWidthPx: 54f * alpha,
                darkOutlineColor: pitchBlack,
                primaryGlowColor: denseCrimson,
                coreGlowColor: hotScarlet,
                opacity: 0.88f * alpha,
                darkAlpha: 0.86f,
                widthTaperPower: 1.40f,
                alphaFadePower: 1.70f,
                coreWidthRatio: 0.26f,
                headOverlapPx: 12f,
                transformMatrix: view
            );
        }

        Vector2 sc = playerWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        const float discR = 178f;
        Vector2 disc3D = new((discR * 2.25f) / bloom.Width, (discR * 0.74f) / bloom.Height);
        sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.84f * alpha), 0f, bloom.Size() * 0.5f, disc3D, SpriteEffects.None, 0f);
        sb.Draw(bloom, sc, null, Emission(deepBurgundy, 0.72f * alpha), 0f, bloom.Size() * 0.5f, disc3D * 1.12f, SpriteEffects.None, 0f);

        DrawDeicide3DSlashArc(sb, playerWorld, 0f, spinAngle, 1f, discR, perspectiveTiltY: 0.74f, arcSpanRad: 3.4f, opacity: 0.96f * alpha, seed: seed, strictlyHorizontal: true, transformMatrix: view);
        DrawDeicide3DSlashArc(sb, playerWorld, 0f, spinAngle + MathHelper.Pi, 1f, discR * 0.82f, perspectiveTiltY: 0.74f, arcSpanRad: 2.9f, opacity: 0.86f * alpha, seed: seed + 11.3f, strictlyHorizontal: true, transformMatrix: view);

        Vector2 bowOrig = new(bowTex.Width * 0.46f, bowTex.Height * 0.50f);
        const float baseScale = 0.54f;
        for (int g = 4; g >= 0; g--)
        {
            float a = spinAngle - g * 0.34f;
            float cosA = MathF.Cos(a);
            float sinA = MathF.Sin(a);
            Vector2 offset = new(cosA * 38f, sinA * 12f);
            float depthScale = 0.82f + 0.24f * sinA;
            Vector2 scale3D = new(baseScale * MathF.Max(0.28f, MathF.Abs(cosA)) * depthScale, baseScale * depthScale * 0.58f);
            float rot3D = a + MathHelper.PiOver2;
            float gAlpha = g == 0 ? alpha : (0.48f - g * 0.09f) * alpha;

            Color tint = g == 0 ? Color.White * gAlpha : Emission(denseCrimson, gAlpha);
            sb.Draw(bowTex, sc + offset, null, tint, rot3D, bowOrig, scale3D, SpriteEffects.None, 0f);
            if (g == 0 && glowTex != null)
                sb.Draw(glowTex, sc + offset, null, Emission(hotScarlet, 0.95f * alpha), rot3D, bowOrig, scale3D, SpriteEffects.None, 0f);
        }

        Vector2 rimScale = new((discR * 2.15f) / shock.Width, (discR * 0.62f) / shock.Height);
        sb.Draw(shock, sc, null, Emission(denseCrimson, 0.84f * alpha), 0f, shock.Size() * 0.5f, rimScale, SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 6. ПЛОТНОЕ АЛОЕ 360° ТРЕЙЛ-КОЛЬЦО С МОЛНИЯМИ (ДЛЯ УДАРОВ 4 И 9!)
    // =========================================================================

    private static void DrawDeicideSphereTrailRing(
        SpriteBatch sb,
        Vector2 centerWorld,
        float radiusPx,
        float planeRotationRad,
        float tiltScaleY,
        float headAngle,
        float fade,
        float seed,
        Matrix view,
        float maxTrailWidthPx = 56f)
    {
        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(118, 4, 14);
        Color denseCrimson = new(226, 8, 18);
        Color hotScarlet = new(255, 64, 34);

        const int pts = 22;
        Span<Vector2> arcA = stackalloc Vector2[pts];
        Span<Vector2> arcB = stackalloc Vector2[pts];

        for (int i = 0; i < pts; i++)
        {
            float frac = i / (float)(pts - 1);
            float a1 = headAngle - frac * (MathHelper.Pi * 1.18f);
            float a2 = headAngle + MathHelper.Pi - frac * (MathHelper.Pi * 1.18f);

            Vector2 p1 = new(MathF.Cos(a1) * radiusPx, MathF.Sin(a1) * radiusPx * tiltScaleY);
            Vector2 p2 = new(MathF.Cos(a2) * radiusPx, MathF.Sin(a2) * radiusPx * tiltScaleY);
            arcA[i] = centerWorld + p1.RotatedBy(planeRotationRad);
            arcB[i] = centerWorld + p2.RotatedBy(planeRotationRad);
        }

        float trailW = MathHelper.Lerp(maxTrailWidthPx, maxTrailWidthPx * 0.42f, 1f - fade);
        DrawSeamlessTaperedTrailMesh(sb, arcA[0], arcA, trailW, pitchBlack, denseCrimson, hotScarlet, 0.98f * fade, 0.95f, 1.26f, 1.42f, 0.28f, 8f, view);
        DrawSeamlessTaperedTrailMesh(sb, arcB[0], arcB, trailW, pitchBlack, denseCrimson, hotScarlet, 0.98f * fade, 0.95f, 1.26f, 1.42f, 0.28f, 8f, view);

        float snap = MathF.Floor(Main.GlobalTimeWrappedHourly * 28f);
        DrawCrimsonLightning(arcA[pts - 1], arcA[0], 1f - fade, seed, 0.78f * fade, blackMode: true, tint: deepBurgundy, transformMatrix: view);
        DrawUltraHDLightning(sb, arcA[pts / 2] - Main.screenPosition, arcA[0] - Main.screenPosition, snap * 7.3f + seed, 3.6f * fade, 24f, 0.96f * fade, pitchBlack, denseCrimson, hotScarlet, spawnBranches: true);
        DrawUltraHDLightning(sb, arcB[pts / 2] - Main.screenPosition, arcB[0] - Main.screenPosition, snap * 8.9f + seed + 19f, 3.4f * fade, 22f, 0.96f * fade, pitchBlack, deepBurgundy, denseCrimson, spawnBranches: true);
    }

    // =========================================================================
    // 7. МИРОВОЙ РЕНДЕР ВСЕХ ВЗРЫВОВ, 360° РАЗРЕЗОВ И ПОЛНОЭКРАННОЙ ЗВЕЗДЫ!
    // =========================================================================

    internal static void DrawAllDeicideWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < MaxDeicideVfx; i++)
            if (_deicideVfx[i].Active) { any = true; break; }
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

        Color pitchBlack = new(4, 0, 2);
        Color deepBurgundy = new(118, 4, 14);
        Color denseCrimson = new(226, 8, 18);
        Color hotScarlet = new(255, 64, 34);
        Color razorCore = new(255, 196, 140);
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D tapered = TaperedRay;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        for (int i = 0; i < MaxDeicideVfx; i++)
        {
            ref readonly DeicideTransientVfx v = ref _deicideVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sc = v.WorldPos - Main.screenPosition;

            if (v.Kind == 1)
            {
                Vector2 fwd = v.Angle.ToRotationVector2();
                float len = MathHelper.Lerp(180f, v.RadiusPx, ease);
                Vector2 tipWorld = v.WorldPos + fwd * len;
                Vector2 tipScreen = tipWorld - Main.screenPosition;
                Vector2 midScreen = (sc + tipScreen) * 0.5f;

                Texture2D diamond = SoftSharpDiamond;
                Texture2D star = PointedStarRay;

                float bladeW = MathHelper.Lerp(78f, 16f, p);
                float gD = MathHelper.Lerp(44f, 152f, ease);
                Vector2 g25 = new((gD * 0.32f) / shock.Width, gD / shock.Height);
                sb.Draw(shock, sc + fwd * 22f, null, Surface(pitchBlack, 0.92f * fade), v.Angle, shock.Size() * 0.5f, g25 * 1.14f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc + fwd * 22f, null, Emission(denseCrimson, 0.96f * fade), v.Angle, shock.Size() * 0.5f, g25, SpriteEffects.None, 0f);

                sb.Draw(diamond, midScreen, null, Surface(pitchBlack, 0.98f * fade), v.Angle, diamond.Size() * 0.5f, new Vector2((len * 1.08f) / diamond.Width, (bladeW * 1.52f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, midScreen, null, Emission(deepBurgundy, 0.94f * fade), v.Angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, (bladeW * 1.10f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, midScreen, null, Emission(denseCrimson, 0.98f * fade), v.Angle, diamond.Size() * 0.5f, new Vector2((len * 0.96f) / diamond.Width, (bladeW * 0.64f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(star, midScreen + fwd * 18f, null, Emission(hotScarlet, 0.98f * fade), v.Angle, star.Size() * 0.5f, new Vector2((len * 0.90f) / star.Width, (bladeW * 0.24f) / star.Height), SpriteEffects.None, 0f);

                DrawCrimsonLightning(v.WorldPos, tipWorld, p, v.Seed, 0.74f * fade, blackMode: true, tint: deepBurgundy, transformMatrix: view);
                DrawUltraHDLightning(sb, sc, tipScreen, MathF.Floor(time * 28f) + v.Seed, 3.4f * fade, 24f, fade, pitchBlack, denseCrimson, hotScarlet, spawnBranches: true);
                DrawSharpCrossFlare(sc + fwd * 26f, v.Angle, p, 240f, 18f, pitchBlack, denseCrimson, hotScarlet, fade, 0.85f);
            }
            else if (v.Kind == 2 || v.Kind == 6)
            {
                bool full2D = v.Kind == 2 && (v.Flags & 1) != 0;
                float aspectY = full2D ? 0.94f : 0.34f;
                float rNow = MathHelper.Lerp(v.RadiusPx * 0.32f, v.RadiusPx * 1.05f, ease);

                BurningShockwaveProfile w = DeicideCrimsonWave with { MaxRadiusPx = v.RadiusPx * 1.12f, AspectRatio = full2D ? 1.0f : 0.36f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: full2D ? 1.38f : 1.28f, transformMatrix: view);
                DrawDeicideSphereTrailRing(sb, v.WorldPos, rNow, 0f, aspectY, time * 8.5f + v.Seed, fade, v.Seed, view, maxTrailWidthPx: full2D ? 66f : 50f);
                if (full2D)
                    DrawDeicideSphereTrailRing(sb, v.WorldPos, rNow * 0.76f, 0f, aspectY, -time * 9.5f - v.Seed, fade * 0.92f, v.Seed + 17f, view, maxTrailWidthPx: 48f);

                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.35f, full2D ? 22f : 18f, pitchBlack, denseCrimson, hotScarlet, fade, 0.90f);
            }
            else if (v.Kind == 3)
            {
                float d = MathHelper.Lerp(32f, v.RadiusPx * 2.0f, ease);
                Vector2 s25 = new((d * 0.32f) / shock.Width, d / shock.Height);
                sb.Draw(shock, sc, null, Surface(pitchBlack, 0.94f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.15f, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(denseCrimson, 0.98f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(hotScarlet, 0.90f * fade), v.Angle, shock.Size() * 0.5f, s25 * 0.72f, SpriteEffects.None, 0f);
                DrawDimensionalTear(v.WorldPos, v.Angle + MathHelper.PiOver2, v.RadiusPx * 1.45f * fade, v.RadiusPx * 0.54f * fade, fade, v.Seed, pitchBlack, denseCrimson, hotScarlet, 1.35f * fade, view);
                Vector2 fwd = v.Angle.ToRotationVector2();
                DrawUltraHDLightning(sb, sc, sc + fwd * (v.RadiusPx * 1.65f), MathF.Floor(time * 30f) + v.Seed, 3.8f * fade, 26f, fade, pitchBlack, denseCrimson, hotScarlet, spawnBranches: true);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.35f, 22f, pitchBlack, denseCrimson, razorCore, fade, 0.82f);
            }
            else if (v.Kind == 4)
            {
                DrawBloodMiasmaZone(sb, v.WorldPos, v.RadiusPx * 0.82f, v.Seed, Math.Clamp(p * 2.2f, 0.1f, 1f), 0.95f * fade);
                BurningShockwaveProfile w = DeicideCrimsonWave with { MaxRadiusPx = v.RadiusPx * 1.15f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.36f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.96f * ease, p, v.Seed, 14, pitchBlack, denseCrimson, hotScarlet, 0.96f * fade);
                sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.78f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sc, null, Emission(denseCrimson, 0.76f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.35f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                for (int b = 0; b < 5; b++)
                {
                    float a = v.Seed + b * (MathHelper.TwoPi / 5f);
                    DrawUltraHDLightning(sb, sc, sc + a.ToRotationVector2() * (v.RadiusPx * 0.95f * ease), MathF.Floor(time * 28f) + v.Seed + b * 17f, 3.2f * fade, 24f, fade, pitchBlack, denseCrimson, hotScarlet, spawnBranches: true);
                }
                DrawSapphireRays(sb, sc, MathHelper.Lerp(100f, v.RadiusPx * 2.05f, ease), time * 2.3f + v.Seed, pitchBlack, denseCrimson, hotScarlet, 1.42f * fade, 1.75f, 0.15f, view);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.85f, 24f, pitchBlack, denseCrimson, razorCore, fade, 0.92f);
            }
            else if (v.Kind == 5)
            {
                DrawSeraphicRiftSlash(sc, v.Angle, p, MathHelper.Lerp(60f, v.RadiusPx * 1.65f, ease), MathHelper.Lerp(30f, 6f, p), pitchBlack, deepBurgundy, denseCrimson, hotScarlet, fade);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.45f, 12f, pitchBlack, denseCrimson, hotScarlet, fade, 0.78f);
            }
            else if (v.Kind == 7)
            {
                // УДАР 9 — ГИГАНТСКАЯ 360° 3D-СФЕРА ПОРЕЗОВ СТРОГО НА ПЕРСОНАЖЕ (2x радиус = 640px!)
                float r = MathHelper.Lerp(160f, v.RadiusPx, ease);

                DrawBloodMiasmaZone(sb, v.WorldPos, r * 0.78f, v.Seed, Math.Clamp(p * 2.2f, 0.1f, 1f), 0.92f * fade);
                BurningShockwaveProfile w = DeicideCrimsonWave with { MaxRadiusPx = r * 1.12f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.38f, transformMatrix: view);

                // Внешний полный 2D 360° контур сферы (делает круговой размах абсолютно читаемым и огромным!)
                DrawDeicideSphereTrailRing(sb, v.WorldPos, r, 0f, 0.96f, time * 8.0f + v.Seed, fade, v.Seed + 3f, view, maxTrailWidthPx: 64f);

                // 2 ГОРИЗОНТАЛЬНЫХ 3D-ТРЕЙЛ-РАЗРЕЗА С МОЛНИЯМИ
                for (int h = 0; h < 2; h++)
                {
                    float yOff = h == 0 ? -r * 0.14f : r * 0.14f;
                    float tiltAng = h == 0 ? -0.15f : 0.15f;
                    Vector2 hWorld = v.WorldPos + new Vector2(0f, yOff);
                    float headA = (h == 0 ? 1f : -1f) * (time * 9.5f + p * MathHelper.TwoPi) + v.Seed + h * 1.7f;
                    DrawDeicideSphereTrailRing(sb, hWorld, r, tiltAng, 0.30f, headA, fade, v.Seed + h * 19f, view, maxTrailWidthPx: 58f);
                    DrawSeraphicRiftSlash(hWorld - Main.screenPosition, tiltAng, p, r * 2.10f, MathHelper.Lerp(46f, 8f, p), pitchBlack, deepBurgundy, denseCrimson, hotScarlet, fade);
                }

                // 2 ВЕРТИКАЛЬНЫХ 3D-ТРЕЙЛ-РАЗРЕЗА С МОЛНИЯМИ
                for (int vv = 0; vv < 2; vv++)
                {
                    float xOff = vv == 0 ? -r * 0.14f : r * 0.14f;
                    float vRot = MathHelper.PiOver2 + (vv == 0 ? -0.15f : 0.15f);
                    Vector2 vWorld = v.WorldPos + new Vector2(xOff, 0f);
                    float headA = (vv == 0 ? 1f : -1f) * (time * 9.5f + p * MathHelper.TwoPi) + v.Seed + 41f + vv * 2.1f;
                    DrawDeicideSphereTrailRing(sb, vWorld, r, vRot, 0.30f, headA, fade, v.Seed + 41f + vv * 23f, view, maxTrailWidthPx: 58f);
                    DrawSeraphicRiftSlash(vWorld - Main.screenPosition, vRot, p, r * 2.10f, MathHelper.Lerp(46f, 8f, p), pitchBlack, deepBurgundy, denseCrimson, hotScarlet, fade);
                }

                DrawSharpCrossFlare(sc, 0f, p, r * 1.65f, 26f, pitchBlack, denseCrimson, razorCore, fade, 0.92f);
            }
            else if (v.Kind == 8)
            {
                BurningShockwaveProfile w = DeicideCrimsonWave with { MaxRadiusPx = v.RadiusPx * 1.35f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.42f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 1.05f * ease, p, v.Seed, 18, pitchBlack, denseCrimson, hotScarlet, 0.98f * fade);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(140f, v.RadiusPx * 2.4f, ease), time * 2.4f + v.Seed, pitchBlack, denseCrimson, hotScarlet, 1.48f * fade, 1.85f, 0.16f, view);
            }
            else if (v.Kind == 9)
            {
                // ФИНАЛЬНЫЙ ПОСТ-ЛАЗЕРНЫЙ ВЗРЫВ ЛУКА:
                // ОГРОМНАЯ АЛО-БАГРОВАЯ ЗВЕЗДА С ЧЁРНЫМИ МОЛНИЯМИ ВВЕРХ, ВНИЗ И ПО БОКАМ НА ВЕСЬ ЭКРАН!
                float armLen = MathHelper.Lerp(320f, v.RadiusPx, ease);
                float armThick = MathHelper.Lerp(148f, 18f, p);
                float snap = MathF.Floor(time * 32f);

                Lighting.AddLight(v.WorldPos, new Vector3(1.65f, 0.10f, 0.18f) * fade);

                // Центральная ударная волна, чёрное пламя и лучи
                BurningShockwaveProfile w = DeicideCrimsonWave with { MaxRadiusPx = 580f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.48f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, MathHelper.Lerp(90f, 440f, ease), p, v.Seed, 20, pitchBlack, denseCrimson, hotScarlet, 0.98f * fade);
                DrawSapphireRays(sb, sc, MathHelper.Lerp(220f, 1080f, ease), time * 2.2f + v.Seed, pitchBlack, deepBurgundy, denseCrimson, 1.55f * fade, 1.90f, 0.14f, view);

                // 4 ВТОРОСТЕПЕННЫХ ДИАГОНАЛЬНЫХ ЛУЧА ЗВЕЗДЫ (±45°, ±135°)
                float diagLen = armLen * 0.56f;
                float diagTh = armThick * 0.44f;
                for (int d = 0; d < 4; d++)
                {
                    float da = MathHelper.PiOver4 + d * MathHelper.PiOver2;
                    sb.Draw(tapered, sc, null, Surface(pitchBlack, 0.95f * fade), da, tapOrig, new Vector2((diagLen * 1.06f) / tapered.Width, (diagTh * 1.70f) / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, sc, null, Emission(deepBurgundy, 0.94f * fade), da, tapOrig, new Vector2(diagLen / tapered.Width, (diagTh * 1.25f) / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, sc, null, Emission(denseCrimson, 0.96f * fade), da, tapOrig, new Vector2((diagLen * 0.90f) / tapered.Width, (diagTh * 0.65f) / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, sc, null, Emission(hotScarlet, 0.94f * fade), da, tapOrig, new Vector2((diagLen * 0.72f) / tapered.Width, (diagTh * 0.24f) / tapered.Height), SpriteEffects.None, 0f);
                }

                // 4 ГЛАВНЫХ ЛУЧА ЗВЕЗДЫ НА ВЕСЬ ЭКРАН: ПРАВО (0°), НИЗ (90°), ЛЕВО (180°), ВЕРХ (270°)!
                for (int c = 0; c < 4; c++)
                {
                    float ca = c * MathHelper.PiOver2;
                    Vector2 dir = ca.ToRotationVector2();
                    Vector2 tipWorld = v.WorldPos + dir * armLen;
                    Vector2 tipScreen = tipWorld - Main.screenPosition;

                    sb.Draw(tapered, sc, null, Surface(pitchBlack, 0.98f * fade), ca, tapOrig, new Vector2((armLen * 1.05f) / tapered.Width, (armThick * 1.58f) / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, sc, null, Emission(deepBurgundy, 0.96f * fade), ca, tapOrig, new Vector2(armLen / tapered.Width, (armThick * 1.22f) / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, sc, null, Emission(denseCrimson, 0.98f * fade), ca, tapOrig, new Vector2((armLen * 0.95f) / tapered.Width, (armThick * 0.72f) / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, sc, null, Emission(hotScarlet, 0.98f * fade), ca, tapOrig, new Vector2((armLen * 0.86f) / tapered.Width, (armThick * 0.30f) / tapered.Height), SpriteEffects.None, 0f);
                    sb.Draw(tapered, sc, null, Emission(razorCore, 0.98f * fade), ca, tapOrig, new Vector2((armLen * 0.74f) / tapered.Width, (armThick * 0.09f) / tapered.Height), SpriteEffects.None, 0f);

                    // ЧЁРНЫЕ МОЛНИИ ПУСТОТЫ ВДОЛЬ КАЖДОГО ЛУЧА ЗВЕЗДЫ (ВВЕРХ, ВНИЗ, ВЛЕВО, ВПРАВО НА ВЕСЬ ЭКРАН!)
                    DrawCrimsonLightning(v.WorldPos, tipWorld, p, v.Seed + c * 23.7f, 0.96f * fade, blackMode: true, tint: denseCrimson, transformMatrix: view);
                    DrawUltraHDLightning(sb, sc, tipScreen, snap * 7.1f + c * 31f + v.Seed, 5.4f * fade, 48f, 0.98f * fade, denseCrimson, pitchBlack, pitchBlack, spawnBranches: true);
                    DrawUltraHDLightning(sb, sc, Vector2.Lerp(sc, tipScreen, 0.72f), snap * 11.3f + c * 47f + v.Seed, 3.6f * fade, 36f, 0.94f * fade, pitchBlack, denseCrimson, hotScarlet, spawnBranches: true);
                }

                // Ядро звезды в центре
                sb.Draw(bloom, sc, null, Surface(pitchBlack, 0.95f * fade), 0f, bloom.Size() * 0.5f, (260f * fade) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sc, null, Emission(denseCrimson, 0.88f * fade), 0f, bloom.Size() * 0.5f, (360f * fade) / bloom.Width, SpriteEffects.None, 0f);
                DrawDeicideProminentCenterCross(sb, sc, 0f, armLenPx: MathHelper.Lerp(260f, 520f, ease), thicknessPx: 22f * fade, opacity: fade);
            }
            else if (v.Kind == 10)
            {
                // Взрыв стрелы Чёрного Пламени (10A)
                BurningShockwaveProfile w = DeicideCrimsonWave with { MaxRadiusPx = v.RadiusPx * 1.10f, MidColor = deepBurgundy, Seed = v.Seed };
                DrawBurningShockwave(sb, v.WorldPos, p, in w, opacity: 1.24f, transformMatrix: view);
                DrawRadialBlackFlameTongues(sb, sc, v.RadiusPx * 0.92f * ease, p, v.Seed, 10, pitchBlack, denseCrimson, hotScarlet, 0.96f * fade);
                DrawSharpCrossFlare(sc, 0f, p, v.RadiusPx * 1.55f, 14f, pitchBlack, denseCrimson, hotScarlet, fade, 0.85f);
            }
        }

        sb.End();
    }
}

public sealed class DeicideVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawDeicideAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawDeicideAfterProjectiles;
        EffectDrawing.ClearDeicideVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearDeicideVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateDeicideVfx();

    private static void DrawDeicideAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllDeicideWorldVfx(Main.spriteBatch);
    }
}
