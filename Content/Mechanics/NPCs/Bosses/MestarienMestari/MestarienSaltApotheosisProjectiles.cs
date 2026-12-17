#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

// ============================================================================
// 1. СЕКРЕТНАЯ ФАЗА: +40% Симметричный лабиринт мощных чёрных лазеров Deathium
//    + сверхбыстрый поток партиклов со стен (жизнь 6..12 тиков)
//    + увеличенный фиолетовый портал Holy Mountain (Noita) в центре
// ============================================================================
public sealed class SaltDeathiumLabyrinthProjectile : ModProjectile, IDeferredColoredVisual
{
    private readonly record struct SolidArc(float Radius, float StartDeg, float EndDeg);
    private readonly record struct RadialWall(float AngleDeg, float InnerRadius, float OuterRadius);

    private struct DeathiumSpark
    {
        public bool Active;
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Rotation;
        public float Length;
        public float Width;
        public byte Age;
        public byte MaxAge;
        public bool IsViolet;
    }

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 8;

    // +40% ко всем радиусам, проходам, порталу и толщине лазеров
    public const float PortalTouchRadius = 104f;
    public const float R0 = 224f;
    public const float R1 = 512f;
    public const float R2 = 826f;
    public const float R3 = 1140f;

    private const float EntranceAngleDeg = 62f;
    private const int LethalStartTicks = MestarienMestari.SaltIntroEndTick + 8;
    private const float WallCoreWidthPx = 22f;
    private const float WallAuraWidthPx = 56f;
    private const float WallHitHalfWidthPx = 10.5f;

    // Единая симметричная таблица лабиринта (+40% масштаб, 1:1 для рендера и хитбокса)
    private static readonly SolidArc[] SolidArcs =
    [
        // Ring 3 (внешнее кольцо): вход на SE (52°..72°)
        new SolidArc(R3, 72f, 412f),

        // Ring 2 (5 симметричных проходов по 24°)
        new SolidArc(R2, 34.5f, 190.5f),
        new SolidArc(R2, 214.5f, 235.5f),
        new SolidArc(R2, 259.5f, 280.5f),
        new SolidArc(R2, 304.5f, 325.5f),
        new SolidArc(R2, 349.5f, 370.5f),

        // Ring 1 (1 проход на SW-W 142.5°..172.5°)
        new SolidArc(R1, 172.5f, 502.5f),

        // Ring 0 (финальный вход в портал на SE 28°..72°)
        new SolidArc(R0, 72f, 388f)
    ];

    private static readonly RadialWall[] RadialWalls =
    [
        // Внешний коридор [826..1140]
        new RadialWall(45f,  R2, R3),
        new RadialWall(225f, R2, R3),
        new RadialWall(315f, R2, R3),
        new RadialWall(135f, 1015f, R3),

        // Средний коридор [512..826]
        new RadialWall(180f, R1, R2),
        new RadialWall(270f, R1, R2),
        new RadialWall(0f,   R1, R2),
        new RadialWall(90f,  R1, 650f),
        new RadialWall(45f,  R1, 636f),
        new RadialWall(135f, R1, 636f),
        new RadialWall(225f, R1, 630f),
        new RadialWall(315f, R1, 630f),

        // Внутренний коридор [224..512]
        new RadialWall(90f,  R0, R1),
        new RadialWall(180f, R0, 315f),
        new RadialWall(270f, 420f, R1),
        new RadialWall(0f,   R0, 315f)
    ];

    private readonly DeathiumSpark[] _sparks = new DeathiumSpark[380];
    private int _sparkCursor;

    private int _age;
    private Vector2 _lastLocalPlayerPos;

    private int BossIndex => (int)Projectile.ai[0];

    public static Vector2 ComputeEntranceSpawnPos(Vector2 arenaCenter)
    {
        float rad = MathHelper.ToRadians(EntranceAngleDeg);
        return arenaCenter + new Vector2(MathF.Cos(rad), MathF.Sin(rad)) * (R3 + 115f);
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 6800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 36000;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    private void EmitWallSpark(Vector2 pos, Vector2 normal)
    {
        float side = Main.rand.NextBool() ? 1f : -1f;
        Vector2 tangent = new(-normal.Y, normal.X);
        Vector2 vel = normal * (side * Main.rand.NextFloat(7.5f, 18.5f))
            + tangent * Main.rand.NextFloat(-5.5f, 5.5f);

        _sparks[_sparkCursor] = new DeathiumSpark
        {
            Active = true,
            WorldPos = pos + normal * (side * Main.rand.NextFloat(4f, 13f)),
            Velocity = vel,
            Rotation = vel.ToRotation(),
            Length = Main.rand.NextFloat(22f, 64f),
            Width = Main.rand.NextFloat(3.5f, 9.5f),
            Age = 0,
            MaxAge = (byte)Main.rand.Next(6, 13), // Очень короткая жизнь: 0.10–0.20 сек!
            IsViolet = Main.rand.NextBool(3)
        };
        _sparkCursor = (_sparkCursor + 1) % _sparks.Length;
    }

    private void UpdateWallSparks()
    {
        for (int i = 0; i < _sparks.Length; i++)
        {
            if (!_sparks[i].Active)
                continue;

            ref DeathiumSpark s = ref _sparks[i];
            s.Age++;
            if (s.Age >= s.MaxAge)
            {
                s.Active = false;
                continue;
            }

            s.WorldPos += s.Velocity;
            s.Velocity *= 0.84f;
        }
    }

    private void SpawnLaserParticleStream()
    {
        bool duringIntroOverview = _age <= MestarienMestari.SaltIntroEndTick;
        Vector2 focus = (!duringIntroOverview && Main.LocalPlayer.active)
            ? Main.LocalPlayer.Center
            : Projectile.Center;
        float cullDistSq = duringIntroOverview ? (R3 + 400f) * (R3 + 400f) : 1450f * 1450f;

        // 1. Сильный поток быстрых партиклов с концентрических дуг (16 спавнов/тик)
        for (int i = 0; i < 16; i++)
        {
            SolidArc arc = SolidArcs[Main.rand.Next(SolidArcs.Length)];
            float deg = Main.rand.NextFloat(arc.StartDeg, arc.EndDeg);
            float rad = MathHelper.ToRadians(deg);
            Vector2 dir = new(MathF.Cos(rad), MathF.Sin(rad));
            Vector2 pt = Projectile.Center + dir * arc.Radius;

            if (Vector2.DistanceSquared(pt, focus) > cullDistSq)
                continue;

            EmitWallSpark(pt, dir);
        }

        // 2. Поток быстрых партиклов с радиальных стен (12 спавнов/тик)
        for (int i = 0; i < 12; i++)
        {
            RadialWall w = RadialWalls[Main.rand.Next(RadialWalls.Length)];
            float rad = MathHelper.ToRadians(w.AngleDeg);
            Vector2 dir = new(MathF.Cos(rad), MathF.Sin(rad));
            Vector2 normal = new(-dir.Y, dir.X);
            float dist = Main.rand.NextFloat(w.InnerRadius, w.OuterRadius);
            Vector2 pt = Projectile.Center + dir * dist;

            if (Vector2.DistanceSquared(pt, focus) > cullDistSq)
                continue;

            EmitWallSpark(pt, normal);
        }

        // 3. Короткоживущие чёрные ParallaxNeedle с лазеров рядом с игроком (жизнь 6..10 тиков)
        if (_age % 3 == 0 && _age > MestarienMestari.SaltFlashEndTick)
        {
            SolidArc arc = SolidArcs[Main.rand.Next(SolidArcs.Length)];
            float rad = MathHelper.ToRadians(Main.rand.NextFloat(arc.StartDeg, arc.EndDeg));
            Vector2 dir = new(MathF.Cos(rad), MathF.Sin(rad));
            Vector2 pt = Projectile.Center + dir * arc.Radius;

            if (Vector2.DistanceSquared(pt, focus) <= cullDistSq)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: pt,
                    count: 3,
                    minSpeed: 10f,
                    maxSpeed: 24f,
                    glowColor: Color.Black,
                    coreColor: new Color(165, 52, 255),
                    drag: 0.82f,
                    minLife: 6,
                    maxLife: 10,
                    lengthScale: 0.90f
                );
            }
        }
    }

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || !boss.IsDesperateWhiteout)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.Center = boss.DesperateArenaCenter;

        if (!Main.dedServ)
        {
            UpdateWallSparks();
            if (_age > MestarienMestari.SaltFlashEndTick)
                SpawnLaserParticleStream();

            Player lp = Main.LocalPlayer;
            if (lp is not null && lp.active && !lp.dead)
            {
                if (_age <= LethalStartTicks)
                    _lastLocalPlayerPos = lp.Center;

                if (_age >= LethalStartTicks)
                {
                    bool jumpedAcrossWall = Vector2.Distance(_lastLocalPlayerPos, lp.Center) > 220f
                        && Vector2.Distance(lp.Center, Projectile.Center) < R3;

                    if (jumpedAcrossWall || CheckDeathiumWallCollision(Projectile.Center, lp.Center, playerRadius: 8.5f))
                        KillPlayerByDeathium(lp, "was erased by the Deathium Labyrinth.");
                }

                _lastLocalPlayerPos = lp.Center;
            }
        }
    }

    internal static void KillPlayerByDeathium(Player player, string reasonSuffix)
    {
        if (player.dead)
            return;

        if (player.whoAmI == Main.myPlayer)
        {
            ScreenPostProcessSystem.TriggerPureInvert(14);
            ScreenPostProcessSystem.TriggerNuclearBw(player.Center, strength: 1.0f, contrast: 8.5f, flashBoost: 0.40f, decay: 0.14f);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 28, 10f, 30f, Color.Black, new Color(178, 72, 255), lengthScale: 1.3f);
            player.KillMe(
                PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{player.name} {reasonSuffix}")),
                9999.0,
                0
            );
        }
    }

    private static float NormalizeDeg(float deg)
    {
        deg %= 360f;
        return deg < 0f ? deg + 360f : deg;
    }

    private static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.0001f)
            return Vector2.Distance(p, a);

        float t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
        return Vector2.Distance(p, a + ab * t);
    }

    private static bool CheckDeathiumWallCollision(Vector2 center, Vector2 playerPos, float playerRadius)
    {
        float threshold = WallHitHalfWidthPx + playerRadius;
        Vector2 rel = playerPos - center;
        float dist = rel.Length();
        float angDeg = NormalizeDeg(MathHelper.ToDegrees(MathF.Atan2(rel.Y, rel.X)));

        for (int i = 0; i < SolidArcs.Length; i++)
        {
            SolidArc arc = SolidArcs[i];
            if (MathF.Abs(dist - arc.Radius) <= threshold)
            {
                bool inRange = (angDeg >= arc.StartDeg && angDeg <= arc.EndDeg)
                    || (angDeg + 360f >= arc.StartDeg && angDeg + 360f <= arc.EndDeg);
                if (inRange)
                    return true;
            }

            float sRad = MathHelper.ToRadians(arc.StartDeg);
            float eRad = MathHelper.ToRadians(arc.EndDeg);
            Vector2 pStart = center + new Vector2(MathF.Cos(sRad), MathF.Sin(sRad)) * arc.Radius;
            Vector2 pEnd = center + new Vector2(MathF.Cos(eRad), MathF.Sin(eRad)) * arc.Radius;
            if (Vector2.DistanceSquared(playerPos, pStart) <= threshold * threshold
                || Vector2.DistanceSquared(playerPos, pEnd) <= threshold * threshold)
            {
                return true;
            }
        }

        for (int i = 0; i < RadialWalls.Length; i++)
        {
            RadialWall w = RadialWalls[i];
            float rad = MathHelper.ToRadians(w.AngleDeg);
            Vector2 dir = new(MathF.Cos(rad), MathF.Sin(rad));
            Vector2 p0 = center + dir * w.InnerRadius;
            Vector2 p1 = center + dir * w.OuterRadius;
            if (DistancePointToSegment(playerPos, p0, p1) <= threshold)
                return true;
        }

        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: true);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float igniteT = Math.Clamp((_age - MestarienMestari.SaltFlashEndTick) / 28f, 0f, 1f);
        float wallOpacity = _age <= MestarienMestari.SaltFlashEndTick ? 0.85f : MathHelper.Lerp(0.65f, 1f, igniteT);
        float coreW = MathHelper.Lerp(12f, WallCoreWidthPx, igniteT);
        float auraW = MathHelper.Lerp(28f, WallAuraWidthPx, igniteT);

        Color deathiumAura = new(56, 12, 88);
        Color deathiumCore = Color.Black;
        Color electricViolet = new(162, 48, 255);

        // ---------------------------------------------------------------------
        // 1. УВЕЛИЧЕННЫЙ (+40%) ФИОЛЕТОВЫЙ ПОРТАЛ HOLY MOUNTAIN (Noita) В ЦЕНТРЕ
        // ---------------------------------------------------------------------
        // 0. Деликатный алхимический чертёж Астролябии и волны портала на белом фоне (не мешает обзору!)
        DrawAstrolabeWhiteCanvasBackdrop(sb, Projectile.Center, time, Math.Clamp(_age / 24f, 0f, 1f));
        DrawHolyMountainPortal(sb, Projectile.Center, time, Math.Clamp(_age / 16f, 0f, 1f), targetTransform);

        // ---------------------------------------------------------------------
        // 2. КОНЦЕНТРИЧЕСКИЕ ШЕЙДЕРНЫЕ ЛАЗЕРЫ DEATHIUM (ScrollRibbon + чёрное рассеивание + бегущие молнии)
        // ---------------------------------------------------------------------
        Span<Vector2> arcPts = stackalloc Vector2[112];
        for (int a = 0; a < SolidArcs.Length; a++)
        {
            SolidArc arc = SolidArcs[a];
            float spanDeg = arc.EndDeg - arc.StartDeg;
            int segs = Math.Clamp((int)(spanDeg * (arc.Radius / 460f) * 0.24f) + 8, 10, arcPts.Length);

            for (int i = 0; i < segs; i++)
            {
                float u = i / (float)(segs - 1);
                float rad = MathHelper.ToRadians(MathHelper.Lerp(arc.StartDeg, arc.EndDeg, u));
                arcPts[i] = Projectile.Center + new Vector2(MathF.Cos(rad), MathF.Sin(rad)) * arc.Radius;
            }

            EffectDrawing.DrawDeathiumLaserCurve(
                sb: sb,
                worldPoints: arcPts[..segs],
                coreWidthPx: coreW,
                auraWidthPx: auraW,
                time: time,
                seed: a * 3.17f,
                opacity: wallOpacity,
                transformMatrix: targetTransform,
                drawRunningLightning: true,
                drawLightPulse: true
            );
        }

        // ---------------------------------------------------------------------
        // 3. РАДИАЛЬНЫЕ ПЕРЕГОРОДКИ DEATHIUM (шейдерные лазеры)
        // ---------------------------------------------------------------------
        const int radialSegs = 12;
        Span<Vector2> linePts = stackalloc Vector2[radialSegs];
        for (int w = 0; w < RadialWalls.Length; w++)
        {
            RadialWall wall = RadialWalls[w];
            float rad = MathHelper.ToRadians(wall.AngleDeg);
            Vector2 dir = new(MathF.Cos(rad), MathF.Sin(rad));

            for (int s = 0; s < radialSegs; s++)
            {
                float u = s / (float)(radialSegs - 1);
                linePts[s] = Projectile.Center + dir * MathHelper.Lerp(wall.InnerRadius, wall.OuterRadius, u);
            }

            EffectDrawing.DrawDeathiumLaserCurve(
                sb: sb,
                worldPoints: linePts,
                coreWidthPx: coreW,
                auraWidthPx: auraW,
                time: time,
                seed: 40f + w * 4.3f,
                opacity: wallOpacity,
                transformMatrix: targetTransform,
                drawRunningLightning: true,
                drawLightPulse: true
            );
        }
        // 3b. Энергетические эмиттеры на каждом торце дуг и перегородок (убирают плоские срезы!)
        DrawDeathiumEmitterNodes(sb, Projectile.Center, time, wallOpacity, coreW);

        // 3c. Бегущие фиолетово-белые сгустки энергии вдоль колец лабиринта
        DrawTravelingLaserPulses(sb, Projectile.Center, time, wallOpacity);

        // ---------------------------------------------------------------------
        // 4. СВЕРХБЫСТРЫЙ ПОТОК ПАРТИКЛОВ СО СТЕН ЛАЗЕРОВ (живут 6..12 тиков!)
        // ---------------------------------------------------------------------
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;

        for (int i = 0; i < _sparks.Length; i++)
        {
            ref readonly DeathiumSpark s = ref _sparks[i];
            if (!s.Active)
                continue;

            float lifeT = s.Age / (float)s.MaxAge;
            float fade = MathF.Pow(1f - lifeT, 1.75f);
            if (fade <= 0.02f)
                continue;

            Vector2 pos = s.WorldPos - Main.screenPosition;
            float len = s.Length * (1f - lifeT * 0.45f);
            float wid = s.Width * (1f - lifeT * 0.55f);

            Color primary = s.IsViolet ? electricViolet : Color.Black;
            sb.Draw(bloom, pos, null, EffectDrawing.Surface(deathiumAura, 0.35f * fade),
                0f, bloomOrigin, (wid * 3.2f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, pos, null, EffectDrawing.Surface(primary, 0.94f * fade),
                s.Rotation, diamondOrigin, new Vector2(len / diamond.Width, wid / diamond.Height), SpriteEffects.None, 0f);
        }

        // ---------------------------------------------------------------------
        // 5. ЯРКИЙ МАРКЕР ВХОДА (виден при возврате камеры и первые 2 сек после старта)
        // ---------------------------------------------------------------------
        if (_age >= MestarienMestari.SaltOverviewHoldEndTick && _age < MestarienMestari.SaltIntroEndTick + 140)
        {
            float hintEnv = MathF.Sin(Math.Clamp((_age - MestarienMestari.SaltOverviewHoldEndTick) / (float)(MestarienMestari.SaltIntroEndTick + 140 - MestarienMestari.SaltOverviewHoldEndTick), 0f, 1f) * MathHelper.Pi);
            float entRad = MathHelper.ToRadians(EntranceAngleDeg);
            Vector2 gateScreen = (Projectile.Center + new Vector2(MathF.Cos(entRad), MathF.Sin(entRad)) * R3) - Main.screenPosition;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            sb.Draw(ring, gateScreen, null, EffectDrawing.Surface(electricViolet, 0.80f * hintEnv),
                time * 2.5f, ring.Size() * 0.5f, 185f / ring.Width, SpriteEffects.None, 0f);
        }
    }

    private static void DrawHolyMountainPortal(SpriteBatch sb, Vector2 worldCenter, float time, float alpha, Matrix targetTransform)
    {
        if (alpha <= 0.01f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D swirl = EffectDrawing.SoftVortexSwirl;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        

        Color abyssViolet = new(24, 6, 44);
        Color deepPurple = new(96, 18, 198);
        Color neonViolet = new(168, 56, 255);
        Color brightLavender = new(226, 152, 255);
        EffectDrawing.DrawAccretionVortex(
                    worldCenter: worldCenter,
                    diameterPx: 330f,
                    intensity: 1.15f * alpha,
                    suctionSpeed: 3.4f,
                    darkColor: abyssViolet,
                    primaryColor: neonViolet,
                    coreColor: brightLavender,
                    transformMatrix: targetTransform
                );
        

        // +40% масштаб портала Holy Mountain
        sb.Draw(bloom, screenCenter, null, EffectDrawing.Surface(deepPurple, 0.55f * alpha),
            0f, bloom.Size() * 0.5f, 365f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, screenCenter, null, EffectDrawing.Surface(neonViolet, 0.65f * alpha),
            time * 1.6f, swirl.Size() * 0.5f, 305f / swirl.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, screenCenter, null, EffectDrawing.Surface(deepPurple, 0.60f * alpha),
            -time * 2.1f, swirl.Size() * 0.5f, 248f / swirl.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSolidCircle(sb, screenCenter, 76f, abyssViolet * alpha);

        for (int r = 0; r < 5; r++)
        {
            float cycle = (time * 0.85f + r / 5f) % 1f;
            float radPx = MathHelper.Lerp(158f, 62f, cycle);
            float env = MathF.Sin(cycle * MathHelper.Pi);
            Color ringCol = r % 2 == 0 ? neonViolet : brightLavender;

            sb.Draw(ring, screenCenter, null, EffectDrawing.Surface(ringCol, 0.82f * env * alpha),
                time * (r % 2 == 0 ? 1.8f : -1.5f) + r, ring.Size() * 0.5f, (radPx * 2f) / ring.Width, SpriteEffects.None, 0f);
        }

        const int moteCount = 88;
        for (int m = 0; m < moteCount; m++)
        {
            float seed = m * 19.37f + 2.7f;
            float hR = MathF.Sin(seed * 12.9898f) * 43758.5453f; hR -= MathF.Floor(hR);
            float hS = MathF.Sin((seed + 5.1f) * 78.233f) * 43758.5453f; hS -= MathF.Floor(hS);

            float band = (m % 4) / 3f;
            float orbitR = MathHelper.Lerp(76f, 166f, band * 0.72f + hR * 0.28f) + MathF.Sin(time * 5f + m) * 5.5f;
            float ang = (m / (float)moteCount) * MathHelper.TwoPi + time * (1.25f + (1f - band) * 1.4f);
            Vector2 pos = screenCenter + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * orbitR;

            float twinkle = 0.55f + 0.45f * MathF.Sin(time * 11f + m * 2.3f);
            float size = MathHelper.Lerp(4.8f, 10.2f, hS);
            Color col = (m % 3 == 0) ? brightLavender : (m % 2 == 0 ? neonViolet : deepPurple);

            sb.Draw(pixel, pos, new Rectangle(0, 0, 1, 1), EffectDrawing.Surface(col, 0.92f * twinkle * alpha),
                ang, new Vector2(0.5f, 0.5f), new Vector2(size * 1.55f, size * 0.75f), SpriteEffects.None, 0f);
        }

        sb.Draw(ring, screenCenter, null, EffectDrawing.Emission(brightLavender, 0.88f * alpha),
            -time * 2.8f, ring.Size() * 0.5f, 164f / ring.Width, SpriteEffects.None, 0f);
    }
    /// <summary>
    /// Атмосферное наполнение белого пространства: гигантские бледные кольца Астролябии,
    /// медленные импульсные волны из портала и дрейфующие оккультные глифы.
    /// </summary>
    private static void DrawAstrolabeWhiteCanvasBackdrop(SpriteBatch sb, Vector2 worldCenter, float time, float alpha)
    {
        if (alpha <= 0.01f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Texture2D seraphic = EffectDrawing.SeraphicRuneRing;
        Texture2D demonic = EffectDrawing.DemonicRuneRing;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        Color faintLavender = new(148, 108, 192);
        Color softInk = new(78, 62, 102);

        // 1. Огромная фоновая Астролябия поверх всего лабиринта (бледная, 100% читаемость чёрных стен)
        sb.Draw(seraphic, screenCenter, null, EffectDrawing.Surface(faintLavender, 0.16f * alpha),
            time * 0.08f, seraphic.Size() * 0.5f, (R3 * 2.18f) / seraphic.Width, SpriteEffects.None, 0f);
        sb.Draw(demonic, screenCenter, null, EffectDrawing.Surface(softInk, 0.12f * alpha),
            -time * 0.11f, demonic.Size() * 0.5f, (R2 * 2.04f) / demonic.Width, SpriteEffects.None, 0f);
        sb.Draw(seraphic, screenCenter, null, EffectDrawing.Surface(faintLavender, 0.18f * alpha),
            time * 0.16f, seraphic.Size() * 0.5f, (R1 * 2.06f) / seraphic.Width, SpriteEffects.None, 0f);

        // 2. Руническая надпись, медленно вращающаяся прямо вокруг внутреннего кольца портала
        EffectDrawing.DrawRunicArc(
            sb, screenCenter, "APOTHEOSIS ",
            R0 + 52f, -time * 0.45f,
            18f, 2.4f, softInk, faintLavender, new Color(182, 110, 255), 0.36f * alpha,
            fullCircle: true, outwardRaysIntensity: 0f
        );

        // 3. Расходящиеся из портала на весь лабиринт гравитационные волны (2 волны в противофазе)
        for (int w = 0; w < 2; w++)
        {
            float cycle = (time * 0.24f + w * 0.5f) % 1f;
            float rad = MathHelper.Lerp(110f, R3 + 220f, cycle);
            float env = MathF.Sin(cycle * MathHelper.Pi);
            sb.Draw(ring, screenCenter, null, EffectDrawing.Surface(faintLavender, 0.22f * env * alpha),
                time * (w == 0 ? 0.4f : -0.4f), ring.Size() * 0.5f, (rad * 2f) / ring.Width, SpriteEffects.None, 0f);
        }

        // 4. Парящие алхимические глифы в коридорах, мягко дрейфующие к порталу
        const int glyphCount = 20;
        for (int g = 0; g < glyphCount; g++)
        {
            Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(g);
            if (glyphTex == null)
                continue;

            float seed = g * 31.7f + 4.9f;
            float hAng = MathF.Sin(seed * 12.9898f) * 43758.5453f; hAng -= MathF.Floor(hAng);
            float hPhase = MathF.Sin((seed + 6.1f) * 78.233f) * 43758.5453f; hPhase -= MathF.Floor(hPhase);

            float pull = (hPhase + time * 0.06f) % 1f;
            float dist = MathHelper.Lerp(R3 + 120f, R0 + 40f, pull);
            float ang = hAng * MathHelper.TwoPi + time * 0.05f * (g % 2 == 0 ? 1f : -1f);
            Vector2 gScreen = (worldCenter + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * dist) - Main.screenPosition;

            float env = MathF.Sin(pull * MathHelper.Pi);
            float scale = 0.55f + (g % 3) * 0.22f;

            sb.Draw(bloom, gScreen, null, EffectDrawing.Surface(faintLavender, 0.10f * env * alpha),
                0f, bloom.Size() * 0.5f, (95f * scale) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(glyphTex, gScreen, null, EffectDrawing.Surface(softInk, 0.22f * env * alpha),
                ang + time * 0.3f, glyphTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Рисует энергетические узлы-эмиттеры на торцах всех дуг и радиальных перегородок
    /// (закрывает плоские прямоугольные срезы и превращает стены в проецируемые лазеры).
    /// </summary>
    private static void DrawDeathiumEmitterNodes(SpriteBatch sb, Vector2 worldCenter, float time, float opacity, float coreWidthPx)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D starRay = EffectDrawing.PointedStarRay;

        Color auraViolet = new(118, 30, 198);
        Color brightViolet = new(210, 132, 255);

        void DrawNode(Vector2 worldPos, float seed, bool isLarge)
        {
            Vector2 sPos = worldPos - Main.screenPosition;
            float pulse = 0.88f + 0.12f * MathF.Sin(time * 9f + seed);
            float r = (coreWidthPx * (isLarge ? 0.72f : 0.62f)) * pulse;

            sb.Draw(bloom, sPos, null, EffectDrawing.Surface(auraViolet, 0.52f * opacity),
                0f, bloom.Size() * 0.5f, (r * 4.4f) / bloom.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSolidCircle(sb, sPos, r, Color.Black * opacity);
            sb.Draw(ring, sPos, null, EffectDrawing.Surface(brightViolet, 0.85f * opacity),
                time * 3.4f + seed, ring.Size() * 0.5f, (r * 2.5f) / ring.Width, SpriteEffects.None, 0f);

            // Острый мини-блик в сердцевине эмиттера
            float flareLen = r * 3.4f;
            float flareThick = Math.Max(2.5f, r * 0.36f);
            sb.Draw(starRay, sPos, null, EffectDrawing.Surface(brightViolet, 0.82f * opacity),
                time * 1.4f + seed, starRay.Size() * 0.5f, new Vector2(flareLen / starRay.Width, flareThick / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, sPos, null, EffectDrawing.Surface(brightViolet, 0.82f * opacity),
                time * 1.4f + seed + MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(flareLen / starRay.Width, flareThick / starRay.Height), SpriteEffects.None, 0f);
        }

        // Торцы всех концентрических дуг (входы/ворота лабиринта)
        for (int a = 0; a < SolidArcs.Length; a++)
        {
            SolidArc arc = SolidArcs[a];
            float sRad = MathHelper.ToRadians(arc.StartDeg);
            float eRad = MathHelper.ToRadians(arc.EndDeg);
            DrawNode(worldCenter + new Vector2(MathF.Cos(sRad), MathF.Sin(sRad)) * arc.Radius, a * 2.1f, isLarge: true);
            DrawNode(worldCenter + new Vector2(MathF.Cos(eRad), MathF.Sin(eRad)) * arc.Radius, a * 2.1f + 1.3f, isLarge: true);
        }

        // Торцы всех радиальных перегородок и зубцов
        for (int w = 0; w < RadialWalls.Length; w++)
        {
            RadialWall wall = RadialWalls[w];
            float rad = MathHelper.ToRadians(wall.AngleDeg);
            Vector2 dir = new(MathF.Cos(rad), MathF.Sin(rad));
            DrawNode(worldCenter + dir * wall.InnerRadius, 30f + w * 1.7f, isLarge: false);
            DrawNode(worldCenter + dir * wall.OuterRadius, 50f + w * 1.7f, isLarge: false);
        }
    }

    /// <summary>
    /// Бегущие по кольцам Deathium яркие фиолетово-белые энергетические сгустки.
    /// </summary>
    private static void DrawTravelingLaserPulses(SpriteBatch sb, Vector2 worldCenter, float time, float opacity)
    {
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Color neonViolet = new(186, 78, 255);
        Color paleCore = new(244, 218, 255);

        for (int a = 0; a < SolidArcs.Length; a++)
        {
            SolidArc arc = SolidArcs[a];
            float span = arc.EndDeg - arc.StartDeg;
            int pulseCount = span > 120f ? 3 : 1;

            for (int p = 0; p < pulseCount; p++)
            {
                float dirSign = (a % 2 == 0) ? 1f : -1f;
                float u = ((time * (0.28f + (a % 3) * 0.08f) * dirSign + p / (float)pulseCount + a * 0.17f) % 1f + 1f) % 1f;
                float deg = MathHelper.Lerp(arc.StartDeg, arc.EndDeg, u);
                float rad = MathHelper.ToRadians(deg);

                Vector2 pos = (worldCenter + new Vector2(MathF.Cos(rad), MathF.Sin(rad)) * arc.Radius) - Main.screenPosition;
                float tangRot = rad + MathHelper.PiOver2;
                float env = MathF.Sin(u * MathHelper.Pi);

                sb.Draw(bloom, pos, null, EffectDrawing.Surface(neonViolet, 0.55f * env * opacity),
                    0f, bloom.Size() * 0.5f, 52f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, EffectDrawing.Surface(paleCore, 0.92f * env * opacity),
                    tangRot, diamond.Size() * 0.5f, new Vector2(58f / diamond.Width, 9f / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }
}


// ============================================================================
// 2. СЕКРЕТНАЯ ФАЗА: Увеличенные (+40%) длинные тонкие чёрные иглы Deathium из портала
// ============================================================================
public sealed class SaltDeathiumNeedleProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 13;

    private const float NeedleLengthPx = 190f;
    private const float NeedleVisualWidthPx = 14f;
    private const float NeedleHitboxHalfWidthPx = 5.5f;

    private int _age;
    private int _dissolveTicks;
    private int BossIndex => (int)Projectile.ai[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 280;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;

   public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || !boss.IsDesperateWhiteout)
        {
            Projectile.Kill();
            return;
        }

        _age++;

        // Когда игрок подошёл вплотную к порталу — все оставшиеся иглы теряют летальность и растворяются
        if (boss.AreSaltNeedlesSuppressed)
        {
            _dissolveTicks++;
            Projectile.velocity *= 0.88f;
            if (_dissolveTicks >= 14)
                Projectile.Kill();
            return;
        }

        if (Projectile.velocity.LengthSquared() > 0.01f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        float maxDist = SaltDeathiumLabyrinthProjectile.R3 + 380f;
        if (Vector2.DistanceSquared(Projectile.Center, boss.DesperateArenaCenter) > maxDist * maxDist)
        {
            Projectile.Kill();
            return;
        }

        if (!Main.dedServ && _age >= 6)
        {
            Player lp = Main.LocalPlayer;
            if (lp is not null && lp.active && !lp.dead)
            {
                Vector2 dir = Projectile.rotation.ToRotationVector2();
                Vector2 tip = Projectile.Center + dir * (NeedleLengthPx * 0.45f);
                Vector2 tail = Projectile.Center - dir * (NeedleLengthPx * 0.45f);
                float cp = 0f;

                if (Collision.CheckAABBvLineCollision(lp.Hitbox.TopLeft(), lp.Hitbox.Size(), tail, tip, NeedleHitboxHalfWidthPx * 2f, ref cp))
                    SaltDeathiumLabyrinthProjectile.KillPlayerByDeathium(lp, "was impaled by a Deathium Needle.");
            }
        }
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        float dissolveFade = _dissolveTicks > 0 ? Math.Clamp(1f - _dissolveTicks / 14f, 0f, 1f) : 1f;
        float appear = Math.Clamp(_age / 8f, 0f, 1f) * dissolveFade;
        if (appear <= 0.01f)
            return;

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 origin = diamond.Size() * 0.5f;

        sb.Draw(diamond, screenPos, null, EffectDrawing.Surface(new Color(102, 24, 178), 0.58f * appear),
            Projectile.rotation, origin,
            new Vector2((NeedleLengthPx * 1.12f) / diamond.Width, (NeedleVisualWidthPx * 1.95f) / diamond.Height),
            SpriteEffects.None, 0f);

        sb.Draw(diamond, screenPos, null, EffectDrawing.Surface(Color.Black, appear),
            Projectile.rotation, origin,
            new Vector2(NeedleLengthPx / diamond.Width, NeedleVisualWidthPx / diamond.Height),
            SpriteEffects.None, 0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: true);
        return false;
    }
    
}

// ============================================================================
// 3. СЕКРЕТНАЯ ФАЗА: Увеличенный (+40%) глаз-лазер Deathium (энергетический стиль)
// ============================================================================
public sealed class SaltDeathiumEyeLaserProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 15;

    private const int TrackTicks = 28;
    private const int LockTicks = 22;
    private const int ActiveTicks = 12;
    private const int FadeTicks = 10;
    private const float BeamLength = 3600f;
    private const float BeamCoreWidthPx = 32f;
    private const float BeamHitboxWidthPx = 22f;

    private int _age;
    private float _aimAngle;
    private bool _locked;

    private int TargetIndex => (int)Projectile.ai[0];
    private int BossIndex => (int)Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 5400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TrackTicks + LockTicks + ActiveTicks + FadeTicks + 4;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_age);
        writer.Write(_aimAngle);
        writer.Write(_locked);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _age = reader.ReadInt32();
        _aimAngle = reader.ReadSingle();
        _locked = reader.ReadBoolean();
    }

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || !boss.IsDesperateWhiteout)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        int targetIdx = TargetIndex;
        Player? target = targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active
            ? Main.player[targetIdx]
            : null;

        int fireStart = TrackTicks + LockTicks;
        int fireEnd = fireStart + ActiveTicks;

        if (_age <= TrackTicks)
        {
            if (target is not null)
                _aimAngle = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();

            if (_age == TrackTicks)
            {
                _locked = true;
                Projectile.netUpdate = true;
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.85f }, Projectile.Center);
            }
            return;
        }

        if (_age == fireStart)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            MestarienMestari.PulseCamera(Projectile.Center, dir, 14f, 13f, 11);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 22, 12f, 34f,
                Color.Black, new Color(172, 62, 255),
                drag: 0.85f, minLife: 8, maxLife: 15, lengthScale: 1.35f,
                coneAngle: _aimAngle, coneSpread: 0.48f
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 1.05f }, Projectile.Center);
                ScreenPostProcessSystem.TriggerPixelSort(Projectile.Center, strength: 0.72f, angle: _aimAngle, threshold: 0.16f, streakLength: 0.16f, decay: 0.22f);
            }
        }

        if (!Main.dedServ && _age >= fireStart && _age < fireEnd)
        {
            Player lp = Main.LocalPlayer;
            if (lp is not null && lp.active && !lp.dead)
            {
                Vector2 end = Projectile.Center + _aimAngle.ToRotationVector2() * BeamLength;
                float cp = 0f;
                if (Collision.CheckAABBvLineCollision(lp.Hitbox.TopLeft(), lp.Hitbox.Size(), Projectile.Center, end, BeamHitboxWidthPx, ref cp))
                    SaltDeathiumLabyrinthProjectile.KillPlayerByDeathium(lp, "was unmade by the Deathium Gaze.");
            }
        }

        if (_age >= fireEnd + FadeTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: true);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 startScreen = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int fireStart = TrackTicks + LockTicks;
        int fireEnd = fireStart + ActiveTicks;
        bool firing = _age >= fireStart;

        float open = _age < 12
            ? MathHelper.SmoothStep(0f, 1f, _age / 12f)
            : (_age >= fireEnd ? Math.Clamp(1f - (_age - fireEnd) / (float)FadeTicks, 0f, 1f) : 1f);

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 endWorld = Projectile.Center + dir * BeamLength;
        Color auraViolet = new(96, 22, 168);

        if (!firing)
        {
            float charge = _age / (float)fireStart;
            float pulse = _locked ? (0.75f + 0.25f * MathF.Sin(time * 48f)) : 0.65f;
            Span<Vector2> telePts = [Projectile.Center, endWorld];
            float teleW = _locked ? MathHelper.Lerp(4f, 11f, (_age - TrackTicks) / (float)LockTicks) : 4f;

            EffectDrawing.DrawDeathiumPolylineMesh(
                sb, telePts, teleW, teleW * 2.5f, auraViolet,
                _locked ? Color.Black : new Color(75, 22, 115),
                (0.28f + 0.55f * charge) * pulse * open, targetTransform
            );
        }
        else
        {
            float fireT = Math.Clamp((_age - fireStart) / (float)(ActiveTicks + FadeTicks), 0f, 1f);
            float beamAlpha = MathF.Pow(1f - fireT, 0.72f);
            float curW = BeamCoreWidthPx * (1f - fireT * 0.42f);

            const int beamSegs = 24;
            Span<Vector2> beamPts = stackalloc Vector2[beamSegs];
            for (int i = 0; i < beamSegs; i++)
                beamPts[i] = Projectile.Center + dir * (BeamLength * (i / (float)(beamSegs - 1)));

            EffectDrawing.DrawDeathiumLaserCurve(
                sb: sb,
                worldPoints: beamPts,
                coreWidthPx: curW,
                auraWidthPx: curW * 2.65f,
                time: time,
                seed: Projectile.whoAmI * 2.7f,
                opacity: beamAlpha,
                transformMatrix: targetTransform,
                drawRunningLightning: true,
                drawLightPulse: true
            );

            // Поверх — встроенная шейдерная чёрная молния (CrimsonLightning.fx в blackMode!)
            EffectDrawing.DrawCrimsonLightning(
                startWorldPos: Projectile.Center,
                endWorldPos: endWorld,
                progress: fireT,
                seed: Projectile.whoAmI * 3.17f,
                intensity: 1.35f * beamAlpha,
                blackMode: true,
                tint: Color.White,
                transformMatrix: targetTransform
            );
        }
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        float eyeSize = firing ? 148f : 128f;
        Vector2 pupilScreen = startScreen + dir * (eyeSize * 0.11f);

        sb.Draw(bloom, startScreen, null, EffectDrawing.Surface(auraViolet, 0.38f * open),
            0f, bloom.Size() * 0.5f, (eyeSize * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, startScreen, null, EffectDrawing.Surface(Color.Black, open),
            0f, diamond.Size() * 0.5f, new Vector2((eyeSize * 1.28f) / diamond.Width, (eyeSize * 0.58f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, startScreen, null, EffectDrawing.Surface(Color.White, open),
            0f, diamond.Size() * 0.5f, new Vector2((eyeSize * 0.92f) / diamond.Width, (eyeSize * 0.34f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, pupilScreen, null, EffectDrawing.Surface(Color.Black, open),
            0f, bloom.Size() * 0.5f, (eyeSize * 0.42f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, pupilScreen, null, EffectDrawing.Surface(auraViolet, 0.85f * open),
            time * 2.8f, ring.Size() * 0.5f, (eyeSize * 0.46f) / ring.Width, SpriteEffects.None, 0f);
    }
}