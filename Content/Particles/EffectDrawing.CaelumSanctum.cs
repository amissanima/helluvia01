#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle SanctumMoteParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(132, 140, 156),
        MainColor = new Color(224, 230, 242),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.08f,
        BloomHalo = true,
        Lifetime = 28,
        Drag = 0.94f
    };

    public static readonly ParticleSystemStyle SanctumNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(136, 144, 160),
        MainColor = new Color(228, 234, 244),
        CoreColor = Color.White,
        Lifetime = 20,
        Drag = 0.92f,
        StretchBySpeed = 4.6f
    };

    public static readonly ParticleSystemStyle SanctumRingParticle = new()
    {
        Shape = ParticleShape.ShockRing,
        DarkColor = new Color(142, 150, 166),
        MainColor = new Color(230, 236, 246),
        CoreColor = Color.White,
        AlignToVelocity = false,
        Lifetime = 20,
        Drag = 1.0f
    };

    private static readonly BurningShockwaveProfile SanctumHolyWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = Color.White,
        MidColor = new Color(228, 234, 244),
        TrailColor = new Color(142, 150, 166),
        StartRadiusPx = 22f,
        MaxRadiusPx = 380f,
        EdgeThicknessPx = 22f,
        TrailLengthPx = 140f,
        EdgeJaggednessPx = 14f,
        NoiseFrequency = 7.6f,
        TrailTurbulence = 0.45f,
        FlowSpeed = 3.2f,
        ExpandEasePower = 2.50f
    };

    private struct HolyThreadPulse
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int Age;
        public int MaxAge;
    }

    private struct CaelumTransientCrossBurst
    {
        public bool Active;
        public bool IsExitCross; // true = большой выходной крест из спины моба, false = импактный старт вылета
        public Vector2 WorldPos;
        public float Angle;
        public float Scale;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxThreadPulses = 64;
    private static readonly HolyThreadPulse[] _threadPulses = new HolyThreadPulse[MaxThreadPulses];
    private static int _threadPulseCursor;

    private const int MaxCaelumBursts = 64;
    private static readonly CaelumTransientCrossBurst[] _caelumBursts = new CaelumTransientCrossBurst[MaxCaelumBursts];
    private static int _caelumBurstCursor;

    public static void SpawnHolyThreadPulse(Vector2 startWorld, Vector2 endWorld)
    {
        if (Main.dedServ)
            return;

        _threadPulses[_threadPulseCursor] = new HolyThreadPulse
        {
            Active = true,
            StartWorld = startWorld,
            EndWorld = endWorld,
            Age = 0,
            MaxAge = 12
        };
        _threadPulseCursor = (_threadPulseCursor + 1) % MaxThreadPulses;
    }

    /// <summary>
    /// Большой вылет святой энергии в виде КРЕСТА из спины пронзённого моба!
    /// </summary>
    public static void SpawnCaelumExitCrossBurst(Vector2 exitWorldPos, float flightAngle, float scale = 1.0f)
    {
        if (Main.dedServ)
            return;

        _caelumBursts[_caelumBurstCursor] = new CaelumTransientCrossBurst
        {
            Active = true,
            IsExitCross = true,
            WorldPos = exitWorldPos,
            Angle = flightAngle,
            Scale = scale,
            Age = 0,
            MaxAge = 22,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _caelumBurstCursor = (_caelumBurstCursor + 1) % MaxCaelumBursts;
    }

    /// <summary>
    /// Изящный импактный крест-вспышка в момент срыва игла-креста с места!
    /// </summary>
    public static void SpawnCaelumLaunchFlare(Vector2 originWorldPos, float launchAngle)
    {
        if (Main.dedServ)
            return;

        _caelumBursts[_caelumBurstCursor] = new CaelumTransientCrossBurst
        {
            Active = true,
            IsExitCross = false,
            WorldPos = originWorldPos,
            Angle = launchAngle,
            Scale = 1.0f,
            Age = 0,
            MaxAge = 14,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _caelumBurstCursor = (_caelumBurstCursor + 1) % MaxCaelumBursts;
    }

    internal static void ClearHolyThreadPulses()
    {
        Array.Clear(_threadPulses, 0, _threadPulses.Length);
        Array.Clear(_caelumBursts, 0, _caelumBursts.Length);
    }

    internal static void UpdateHolyThreadPulses()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxThreadPulses; i++)
        {
            if (!_threadPulses[i].Active)
                continue;
            _threadPulses[i].Age++;
            if (_threadPulses[i].Age >= _threadPulses[i].MaxAge)
                _threadPulses[i].Active = false;
        }

        for (int i = 0; i < MaxCaelumBursts; i++)
        {
            if (!_caelumBursts[i].Active)
                continue;
            _caelumBursts[i].Age++;
            if (_caelumBursts[i].Age >= _caelumBursts[i].MaxAge)
                _caelumBursts[i].Active = false;
        }
    }

    internal static void DrawAllHolyThreadPulses(SpriteBatch sb)
    {
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Texture2D bloom = SoftBloomCircle;
        Texture2D star = PointedStarRay;
        Texture2D tapered = TaperedRay;
        Texture2D shock = SoftShockwaveRing;
        Color silver = new(176, 184, 200);
        Color pearl = new(230, 236, 246);

        for (int i = 0; i < MaxThreadPulses; i++)
        {
            ref readonly HolyThreadPulse p = ref _threadPulses[i];
            if (!p.Active)
                continue;

            float t = Math.Clamp(p.Age / (float)p.MaxAge, 0f, 1f);
            float fade = MathF.Sin(t * MathHelper.Pi);
            Vector2 pos = Vector2.Lerp(p.StartWorld, p.EndWorld, t) - Main.screenPosition;
            float ang = (p.EndWorld - p.StartWorld).ToRotation();

            sb.Draw(bloom, pos, null, Emission(Color.White, 0.72f * fade),
                0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(star, pos, null, Emission(Color.White, 0.95f * fade),
                ang, star.Size() * 0.5f, new Vector2(46f / star.Width, 5.5f / star.Height), SpriteEffects.None, 0f);
        }

        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);
        Vector2 shockOrig = shock.Size() * 0.5f;

        for (int i = 0; i < MaxCaelumBursts; i++)
        {
            ref readonly CaelumTransientCrossBurst b = ref _caelumBursts[i];
            if (!b.Active)
                continue;

            float p = Math.Clamp(b.Age / (float)b.MaxAge, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - p, 2.5f);
            float fade = MathF.Pow(1f - p, 1.25f);
            if (fade <= 0.01f)
                continue;

            Vector2 center = b.WorldPos - Main.screenPosition;
            Vector2 fwd = b.Angle.ToRotationVector2();

            if (!b.IsExitCross)
            {
                // Импактный крест-вспышка при срыве игла-креста!
                float r = MathHelper.Lerp(16f, 62f, ease);
                Vector2 s25 = new((r * 0.34f) / shock.Width, r / shock.Height);
                sb.Draw(shock, center, null, Emission(pearl, 0.82f * fade), b.Angle, shockOrig, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(center, b.Angle, p, 128f, 11f, silver, pearl, Color.White, fade, 0.65f);
                continue;
            }

            // БОЛЬШОЙ ВЫЛЕТ СВЯТОЙ ЭНЕРГИИ В ВИДЕ КРЕСТА ИЗ СПИНЫ ПРОНЗЁННОГО МОБА!
            float sc = b.Scale;
            Vector2 crossHub = center + fwd * (24f * ease * sc);

            DrawSapphireRays(
                sb, crossHub,
                diameterPx: MathHelper.Lerp(110f, 265f, ease) * sc,
                rotation: b.Angle + p * 0.9f + b.Seed,
                outerColor: silver,
                innerColor: pearl,
                coreColor: Color.White,
                intensity: 1.25f * fade,
                rayDensity: 1.65f,
                coreRadius: 0.14f,
                transformMatrix: view
            );

            sb.Draw(bloom, crossHub, null, Emission(pearl, 0.68f * fade),
                0f, bloom.Size() * 0.5f, (175f * sc) / bloom.Width, SpriteEffects.None, 0f);

            // Длинное копьё-лучевой вылет креста из спины вперёд + короткий тыл + огромная перекладина креста!
            float fwdLen = MathHelper.Lerp(90f, 275f, ease) * sc;
            float backLen = MathHelper.Lerp(32f, 82f, ease) * sc;
            float armLen = MathHelper.Lerp(65f, 165f, ease) * sc;
            float thick = MathHelper.Lerp(20f, 4.5f, p) * sc;

            // Вперёд (из спины моба!)
            sb.Draw(tapered, crossHub, null, Emission(silver, 0.88f * fade), b.Angle, tapOrig, new Vector2((fwdLen * 1.08f) / tapered.Width, (thick * 1.55f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, crossHub, null, Emission(Color.White, 1.0f * fade), b.Angle, tapOrig, new Vector2(fwdLen / tapered.Width, (thick * 0.62f) / tapered.Height), SpriteEffects.None, 0f);

            // Назад (у основания выхода)
            sb.Draw(tapered, crossHub, null, Emission(pearl, 0.85f * fade), b.Angle + MathHelper.Pi, tapOrig, new Vector2(backLen / tapered.Width, (thick * 1.15f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, crossHub, null, Emission(Color.White, 0.96f * fade), b.Angle + MathHelper.Pi, tapOrig, new Vector2((backLen * 0.85f) / tapered.Width, (thick * 0.45f) / tapered.Height), SpriteEffects.None, 0f);

            // Широкая вертикальная перекладина святого креста!
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float armAng = b.Angle + dir * MathHelper.PiOver2;
                sb.Draw(tapered, crossHub, null, Emission(silver, 0.86f * fade), armAng, tapOrig, new Vector2((armLen * 1.06f) / tapered.Width, (thick * 1.38f) / tapered.Height), SpriteEffects.None, 0f);
                sb.Draw(tapered, crossHub, null, Emission(Color.White, 1.0f * fade), armAng, tapOrig, new Vector2(armLen / tapered.Width, (thick * 0.54f) / tapered.Height), SpriteEffects.None, 0f);
            }

            // 2.5D кольцо пробития на выходе из спины моба
            float ringD = MathHelper.Lerp(36f, 138f, ease) * sc;
            Vector2 rScale = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
            sb.Draw(shock, crossHub + fwd * (18f * ease), null, Emission(pearl, 0.90f * fade), b.Angle, shockOrig, rScale, SpriteEffects.None, 0f);
            sb.Draw(shock, crossHub + fwd * (18f * ease), null, Emission(Color.White, 0.85f * fade), b.Angle, shockOrig, rScale * 0.88f, SpriteEffects.None, 0f);

            DrawSharpCrossFlare(crossHub, b.Angle, p, 240f * sc, 18f * sc, silver, pearl, Color.White, fade, 0.82f);
        }
    }

    // =========================================================================
    // 0. КРАСИВЫЕ БЕЛЫЕ ЛУЧИ ИЗ-ПОД ЛУКА CAELUM SANCTUM (EdgeRays / RadialRays!)
    // =========================================================================

    public static void DrawCaelumBowUnderRays(
        SpriteBatch sb,
        Vector2 bowWorldCenter,
        float bowRotation,
        float scale = 1.0f,
        float opacity = 1.0f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = bowWorldCenter - Main.screenPosition;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color pearlWhite = new(232, 240, 252);
        Color pureWhite = Color.White;
        float breath = 0.92f + 0.08f * MathF.Sin(time * 3.0f);

        // Приятные небыстро вращающиеся радиальные лучи (RadialRays.fxb) прямо под луком —
        // чуть компактнее, БЕЗ длинных световых игл и БЕЗ круглого пузыря-ободка!
        DrawSapphireRays(
            sb, center,
            diameterPx: 148f * scale * breath,
            rotation: bowRotation + time * 0.24f,
            outerColor: new Color(134, 146, 170),
            innerColor: pearlWhite,
            coreColor: pureWhite,
            intensity: 0.78f * opacity * breath,
            rayDensity: 1.55f,
            coreRadius: 0.15f,
            transformMatrix: view
        );
    }

    // =========================================================================
    // 1. УЛЬТРА-ГРАЦИОЗНЫЙ УКРАШЕННЫЙ ИГЛА-КРЕСТ (ЛКМ CAELUM SANCTUM)
    //    - Исправлено направление: ДЛИННАЯ острая игла-клинок смотрит СТРОГО ВПЕРЁД по rotation!
    //    - По дефолту больше на +10%!
    //    - Добавлены мягкие RadialRays (SapphireRays) и тонкие белые внешние лучи!
    // =========================================================================

    public static void DrawGracefulNeedleCross(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float scale,
        float pulsePhase,
        float opacity,
        ReadOnlySpan<Vector2> trailWorld = default,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = worldCenter - Main.screenPosition;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color silverMist = new(168, 176, 192);
        Color pearlSilver = new(226, 232, 242);
        Color pureWhite = Color.White;

        float pulse = 0.91f + 0.13f * MathF.Sin(time * 8.5f + pulsePhase);
        // +10% к дефолтному размеру креста-иглы!
        float s = scale * 1.10f * pulse;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D tapered = TaperedRay;
        Texture2D star = PointedStarRay;
        Texture2D shock = SoftShockwaveRing;

        // 0. Изящный шлейф света во время полёта на бешеной скорости
        if (trailWorld.Length >= 2)
        {
            int count = trailWorld.Length;
            float maxIdx = Math.Max(1f, count - 1);
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

            for (int i = count - 1; i >= 1; i--)
            {
                Vector2 a = trailWorld[i] - Main.screenPosition;
                Vector2 b = trailWorld[i - 1] - Main.screenPosition;
                Vector2 d = b - a;
                float len = d.Length();
                if (len < 0.3f) continue;

                float u = i / maxIdx;
                float aFade = MathF.Pow(1f - u, 1.10f) * opacity;
                float ang = d.ToRotation();
                sb.Draw(ribbon, a, null, Emission(silverMist, 0.66f * aFade),
                    ang, ribOrig, new Vector2((len + 3.0f) / ribbon.Width, (20f * s * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, a, null, Emission(pureWhite, 0.94f * aFade),
                    ang, ribOrig, new Vector2((len + 3.0f) / ribbon.Width, (6.0f * s * (1f - u)) / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // 1. Компактные нежные вращающиеся лучи RadialRays (без длинных световых игл и пузырей!)
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        DrawSapphireRays(
            sb, center,
            diameterPx: 74f * s,
            rotation: rotation + time * 0.34f + pulsePhase,
            outerColor: silverMist,
            innerColor: pearlSilver,
            coreColor: pureWhite,
            intensity: 0.44f * opacity,
            rayDensity: 1.38f,
            coreRadius: 0.14f,
            transformMatrix: view
        );

        for (int dRay = 0; dRay < 4; dRay++)
        {
            float dAng = rotation + MathHelper.PiOver4 + dRay * MathHelper.PiOver2;
            float rayLen = (36f + 7f * MathF.Sin(time * 6f + dRay + pulsePhase)) * s;
            sb.Draw(star, center, null, Emission(pearlSilver, 0.56f * opacity),
                dAng, star.Size() * 0.5f, new Vector2(rayLen / star.Width, (2.2f * s) / star.Height), SpriteEffects.None, 0f);
        }

        // 2. Филигранный нимб-кольцо в центре крестовины
        float haloDiam = 27f * s;
        sb.Draw(shock, center, null, Emission(silverMist, 0.62f * opacity),
            time * 2.2f + pulsePhase, shock.Size() * 0.5f, haloDiam / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, center, null, Emission(pureWhite, 0.54f * opacity),
            -time * 1.8f + pulsePhase, shock.Size() * 0.5f, (haloDiam * 0.68f) / shock.Width, SpriteEffects.None, 0f);

        // 3. ГЛАВНАЯ ИГЛА-КРЕСТ: ДЛИННОЕ ЗАОСТРЁННОЕ ЛЕЗВИЕ-ИГЛА СТРОГО ВПЕРЁД (по rotation!), КОРОТКИЙ ЭФЕС НАЗАД!
        float bladeForwardLen = 74f * s;
        float hiltBackLen = 34f * s;
        float crossHalfH = 40f * s;
        float coreThick = 5.6f * s;

        // Длинное острое копьё-игла ВПЕРЁД (к курсору / врагу!)
        sb.Draw(tapered, center, null, Surface(silverMist, 0.58f * opacity),
            rotation, tapOrig, new Vector2((bladeForwardLen * 1.06f) / tapered.Width, (coreThick * 1.72f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, center, null, Emission(pearlSilver, 0.92f * opacity),
            rotation, tapOrig, new Vector2(bladeForwardLen / tapered.Width, (coreThick * 1.14f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, center, null, Emission(pureWhite, 1.0f * opacity),
            rotation, tapOrig, new Vector2((bladeForwardLen * 0.94f) / tapered.Width, (coreThick * 0.50f) / tapered.Height), SpriteEffects.None, 0f);

        // Короткое навершие креста НАЗАД (за спину!)
        sb.Draw(tapered, center, null, Surface(silverMist, 0.55f * opacity),
            rotation + MathHelper.Pi, tapOrig, new Vector2((hiltBackLen * 1.06f) / tapered.Width, (coreThick * 1.60f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, center, null, Emission(pearlSilver, 0.90f * opacity),
            rotation + MathHelper.Pi, tapOrig, new Vector2(hiltBackLen / tapered.Width, (coreThick * 1.08f) / tapered.Height), SpriteEffects.None, 0f);
        sb.Draw(tapered, center, null, Emission(pureWhite, 0.98f * opacity),
            rotation + MathHelper.Pi, tapOrig, new Vector2((hiltBackLen * 0.92f) / tapered.Width, (coreThick * 0.46f) / tapered.Height), SpriteEffects.None, 0f);

        // Высокая грациозная перекладина креста (вверх и вниз от центра)
        for (int dir = -1; dir <= 1; dir += 2)
        {
            float barAng = rotation + dir * MathHelper.PiOver2;
            sb.Draw(tapered, center, null, Surface(silverMist, 0.55f * opacity),
                barAng, tapOrig, new Vector2((crossHalfH * 1.06f) / tapered.Width, (coreThick * 1.65f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, center, null, Emission(pearlSilver, 0.92f * opacity),
                barAng, tapOrig, new Vector2(crossHalfH / tapered.Width, (coreThick * 1.05f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, center, null, Emission(pureWhite, 1.0f * opacity),
                barAng, tapOrig, new Vector2((crossHalfH * 0.92f) / tapered.Width, (coreThick * 0.44f) / tapered.Height), SpriteEffects.None, 0f);

            Vector2 tip = center + barAng.ToRotationVector2() * (crossHalfH * 0.74f);
            sb.Draw(diamond, tip, null, Emission(pureWhite, 0.88f * opacity),
                barAng, diamond.Size() * 0.5f, new Vector2((8.5f * s) / diamond.Width, (4.8f * s) / diamond.Height), SpriteEffects.None, 0f);
        }

        // Украшение-ромб в центре креста + яркое жемчужное сердце
        sb.Draw(diamond, center, null, Emission(pearlSilver, 0.92f * opacity),
            rotation, diamond.Size() * 0.5f, new Vector2((19f * s) / diamond.Width, (11.5f * s) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Emission(pureWhite, 1.0f * opacity),
            rotation, diamond.Size() * 0.5f, new Vector2((12f * s) / diamond.Width, (6.8f * s) / diamond.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 2. БЕЛАЯ СВЯТАЯ ПУЛЬСИРУЮЩАЯ НИТЬ МЕЖДУ СВЯЗАННЫМИ ВРАГАМИ (ДО 6 ЦЕЛЕЙ)
    // =========================================================================

    public static void DrawCaelumSanctumHolyThreads(
        SpriteBatch sb,
        IReadOnlyList<CaelumSanctumPlayer.HolyThreadLink> links)
    {
        if (Main.dedServ || links.Count == 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Color silver = new(184, 192, 208);
        Texture2D bloom = SoftBloomCircle;
        Texture2D star = PointedStarRay;

        Span<Vector2> centers = stackalloc Vector2[8];
        int count = 0;
        for (int i = 0; i < links.Count && count < 8; i++)
        {
            int idx = links[i].NpcWhoAmI;
            if ((uint)idx >= Main.maxNPCs) continue;
            NPC n = Main.npc[idx];
            if (!n.active || n.life <= 0) continue;
            centers[count++] = n.Center - Main.screenPosition;
        }

        if (count == 0)
            return;

        for (int i = 0; i < count; i++)
        {
            float p = 0.85f + 0.15f * MathF.Sin(time * 8f + i);
            sb.Draw(bloom, centers[i], null, Emission(Color.White, 0.45f * p),
                0f, bloom.Size() * 0.5f, 36f / bloom.Width, SpriteEffects.None, 0f);
            DrawSymmetricStar(sb, centers[i], 32f * p, 3.8f, silver, 0.85f);
        }

        if (count < 2)
            return;

        int edges = count >= 3 ? count : 1;
        for (int i = 0; i < edges; i++)
        {
            Vector2 a = centers[i];
            Vector2 b = centers[(i + 1) % count];
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 4f) continue;

            Vector2 dir = delta / len;
            Vector2 perp = new(-dir.Y, dir.X);
            int segs = Math.Clamp((int)(len / 34f), 4, 16);
            float pulse = 0.78f + 0.22f * MathF.Sin(time * 9f + i * 1.4f);

            Vector2 prev = a;
            for (int s = 1; s <= segs; s++)
            {
                float t = s / (float)segs;
                float env = MathF.Sin(t * MathHelper.Pi);
                float wave = MathF.Sin(t * MathHelper.TwoPi * 1.5f - time * 8f + i) * 6.5f * env;
                Vector2 next = s == segs ? b : Vector2.Lerp(a, b, t) + perp * wave;

                DrawBeamSegment(sb, prev, next, 5.2f * pulse, Emission(silver, 0.52f * pulse));
                DrawBeamSegment(sb, prev, next, 2.0f * pulse, Emission(Color.White, 0.94f * pulse));
                prev = next;
            }

            float beadT = (time * 1.25f + i * 0.27f) % 1f;
            Vector2 bead = Vector2.Lerp(a, b, beadT);
            sb.Draw(star, bead, null, Emission(Color.White, 0.90f),
                dir.ToRotation(), star.Size() * 0.5f, new Vector2(26f / star.Width, 3.5f / star.Height), SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 3. ПКМ: 3-СЕКУНДНЫЙ ЗАРЯД ОГРОМНОГО КРЕСТА В ЛУКЕ + СВЯТАЯ ОБЛАСТЬ 700PX + МЕТКА СЕРАФИМА
    // =========================================================================

    public static void DrawCaelumGrandCrossCharge(
        SpriteBatch sb,
        Vector2 bowCenterWorld,
        float aimAngle,
        float charge01,
        bool overcharged,
        float seed,
        int ageTicks,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 forward = aimAngle.ToRotationVector2();
        Vector2 screenCenter = bowCenterWorld - Main.screenPosition + forward * 20f;

        if (overcharged)
        {
            float jitter = 4.5f;
            screenCenter += new Vector2(
                (Hash01(ageTicks * 13.7f + seed) * 2f - 1f) * jitter,
                (Hash01(ageTicks * 19.3f + seed + 7f) * 2f - 1f) * jitter
            );
        }

        Color silverMist = new(168, 176, 192);
        Color pureWhite = Color.White;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        float scale = MathHelper.Lerp(0.45f, overcharged ? 1.85f : 1.55f, MathF.Pow(charge01, 0.85f));
        if (overcharged)
            scale *= 1f + 0.14f * MathF.Sin(time * 28f);

        if (charge01 > 0.35f)
        {
            float rayT = (charge01 - 0.35f) / 0.65f;
            DrawSapphireRays(
                sb, screenCenter,
                diameterPx: MathHelper.Lerp(90f, overcharged ? 360f : 240f, rayT),
                rotation: time * (overcharged ? 3.8f : 1.6f) + seed,
                outerColor: new Color(112, 118, 134),
                innerColor: new Color(214, 222, 236),
                coreColor: pureWhite,
                intensity: (overcharged ? 1.45f : 0.90f) * rayT,
                rayDensity: overcharged ? 1.85f : 1.35f,
                coreRadius: 0.15f,
                transformMatrix: view
            );
        }

        DrawGracefulNeedleCross(
            sb,
            screenCenter + Main.screenPosition,
            aimAngle,
            scale,
            seed,
            MathHelper.Lerp(0.55f, 1.0f, charge01),
            default,
            view
        );

        if (overcharged)
        {
            float flarePulse = 0.72f + 0.28f * MathF.Sin(time * 32f);
            DrawSharpCrossFlare(
                screenPos: screenCenter,
                forwardRotation: aimAngle + MathF.Sin(time * 16f) * 0.08f,
                progress: 0.18f,
                maxLengthPx: 320f * flarePulse,
                maxThicknessPx: 20f * flarePulse,
                darkColor: silverMist,
                glowColor: new Color(224, 232, 244),
                coreColor: pureWhite,
                opacity: 0.96f,
                crossRatio: 0.85f
            );
        }
    }

    public static void DrawCaelumSanctuaryZone(
        SpriteBatch sb,
        Vector2 crossWorldCenter,
        float crossRotation,
        float radiusPx,
        float lifeRemaining01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeRemaining01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float alpha = Math.Clamp(lifeRemaining01 * 5f, 0f, 1f);
        Vector2 center = crossWorldCenter - Main.screenPosition;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color silverMist = new(162, 170, 186);
        Color pearl = new(224, 230, 242);
        Color pureWhite = Color.White;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        float breath = 0.92f + 0.08f * MathF.Sin(time * 3.2f);
        sb.Draw(bloom, center, null, Emission(silverMist, 0.16f * alpha * breath),
            0f, bloom.Size() * 0.5f, (radiusPx * 2.10f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, center, null, Emission(pureWhite, 0.12f * alpha * breath),
            0f, bloom.Size() * 0.5f, (radiusPx * 1.15f) / bloom.Width, SpriteEffects.None, 0f);

        float exactDiam = (radiusPx * 2f / 0.84f);
        sb.Draw(shock, center, null, Emission(silverMist, 0.52f * alpha * breath),
            time * 0.35f, shock.Size() * 0.5f, exactDiam / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, center, null, Emission(pureWhite, 0.34f * alpha * breath),
            -time * 0.25f, shock.Size() * 0.5f, (exactDiam * 0.985f) / shock.Width, SpriteEffects.None, 0f);

        for (int w = 0; w < 2; w++)
        {
            float wp = (time * 0.42f + w * 0.5f) % 1f;
            float wEase = 1f - MathF.Pow(1f - wp, 2.0f);
            float wFade = MathF.Sin(wp * MathHelper.Pi) * 0.34f * alpha;
            float wDiam = exactDiam * wEase;
            sb.Draw(shock, center, null, Emission(pearl, wFade),
                wp * 1.2f, shock.Size() * 0.5f, wDiam / shock.Width, SpriteEffects.None, 0f);
        }

        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, crossWorldCenter,
            radiusPx: 118f * breath,
            spinZ: time * 1.6f + seed,
            pitchX: 0.95f, yawY: 0.35f, rollAfterZ: crossRotation,
            tint: pearl * (0.58f * alpha),
            additive: true, transformMatrix: view, passes: 1
        );

        DrawSapphireRays(
            sb, center,
            diameterPx: 320f * breath,
            rotation: time * 0.7f + seed,
            outerColor: silverMist,
            innerColor: pearl,
            coreColor: pureWhite,
            intensity: 0.72f * alpha,
            rayDensity: 1.35f,
            coreRadius: 0.16f,
            transformMatrix: view
        );

        DrawGracefulNeedleCross(sb, crossWorldCenter, crossRotation, 1.95f * breath, seed, alpha, default, view);
    }

    public static void DrawCaelumSeraphicEruption(
        SpriteBatch sb,
        Vector2 worldCenter,
        float angle,
        float progress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || progress >= 1f)
            return;

        float fade = MathF.Pow(1f - Math.Clamp(progress, 0f, 1f), 1.25f);
        float ease = 1f - MathF.Pow(1f - progress, 2.5f);
        Vector2 center = worldCenter - Main.screenPosition;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color silverMist = new(162, 170, 186);
        Color pearl = new(228, 234, 244);
        Color pureWhite = Color.White;

        BurningShockwaveProfile wave = SanctumHolyWave with { Seed = seed };
        DrawBurningShockwave(sb, worldCenter, progress, in wave, opacity: 1.25f, transformMatrix: view);

        DrawSapphireRays(
            sb, center,
            diameterPx: MathHelper.Lerp(160f, 760f, ease),
            rotation: progress * 1.8f + seed,
            outerColor: silverMist,
            innerColor: pearl,
            coreColor: pureWhite,
            intensity: 1.65f * fade,
            rayDensity: 1.80f,
            coreRadius: 0.18f,
            transformMatrix: view
        );

        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, worldCenter,
            radiusPx: MathHelper.Lerp(48f, 265f, ease),
            spinZ: progress * 6.5f + seed,
            pitchX: 0.85f, yawY: -0.45f, rollAfterZ: angle,
            tint: pureWhite * (0.90f * fade),
            additive: true, transformMatrix: view, passes: 2
        );

        DrawSharpCrossFlare(
            screenPos: center,
            forwardRotation: angle,
            progress: progress,
            maxLengthPx: 540f,
            maxThicknessPx: 30f,
            darkColor: silverMist,
            glowColor: pearl,
            coreColor: pureWhite,
            opacity: fade,
            crossRatio: 0.90f
        );
    }

    public static void DrawSeraphMarkOverNpc(
        SpriteBatch sb,
        NPC npc,
        int stacks,
        float popFlash)
    {
        if (Main.dedServ || stacks <= 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 anchor = new Vector2(npc.Center.X, npc.Top.Y - 30f) - Main.screenPosition;

        Color silver = new(176, 184, 200);
        Color pureWhite = Color.White;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float pop = 1f + popFlash * 0.35f;
        float size = (24f + stacks * 3.8f) * pop;

        sb.Draw(bloom, anchor, null, Emission(silver, 0.42f), 0f, bloom.Size() * 0.5f, (size * 1.9f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, anchor, null, Emission(pureWhite, 0.78f), time * 2.2f, shock.Size() * 0.5f, (size * 1.15f) / shock.Width, SpriteEffects.None, 0f);

        sb.Draw(star, anchor, null, Emission(pureWhite, 0.96f), 0f, star.Size() * 0.5f, new Vector2((size * 1.25f) / star.Width, 3.8f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, anchor, null, Emission(pureWhite, 0.96f), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((size * 1.65f) / star.Width, 3.8f / star.Height), SpriteEffects.None, 0f);

        for (int i = 0; i < stacks; i++)
        {
            float frac = stacks == 1 ? 0f : (i / (float)(stacks - 1)) * 2f - 1f;
            Vector2 pipPos = anchor + new Vector2(frac * (10f + stacks * 3.2f), -size * 0.68f - (1f - frac * frac) * 5f);
            sb.Draw(diamond, pipPos, null, Emission(silver, 0.90f), 0f, diamond.Size() * 0.5f, new Vector2(9f / diamond.Width, 5.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, pipPos, null, Emission(pureWhite, 1.0f), 0f, diamond.Size() * 0.5f, new Vector2(5.5f / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
        }
    }
}
