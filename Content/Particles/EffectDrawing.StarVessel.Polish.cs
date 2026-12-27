#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

/// <summary>
/// Усиленный визуал лазеров, кинетические спидлайны, 3D-параллакс боковых лазеров,
/// квадрат-клетка (Axiom Prison Cage) и вспышки в стиле Helluvia для The Zero Axiom.
/// </summary>
public static partial class EffectDrawing
{
    public static void DrawStarArenaAmbientEmbers(SpriteBatch sb, Rectangle arenaWorldRect, bool bossVulnerable, bool isPhase2Palette = false)
    {
        if (Main.dedServ || arenaWorldRect.IsEmpty)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 topLeft = new Vector2(arenaWorldRect.Left, arenaWorldRect.Top) - Main.screenPosition;
        float w = arenaWorldRect.Width;
        float h = arenaWorldRect.Height;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;

        Color primary = bossVulnerable
            ? new Color(255, 206, 86)
            : (isPhase2Palette ? new Color(36, 154, 255) : new Color(235, 34, 72));
        Color accent = bossVulnerable
            ? new Color(255, 245, 205)
            : (isPhase2Palette ? new Color(46, 245, 152) : new Color(255, 140, 168));

        const int emberCount = 28;
        for (int i = 0; i < emberCount; i++)
        {
            float speed = 0.048f + Hash01(i * 17.3f + 2.1f) * 0.07f;
            float cyc = (time * speed + Hash01(i * 31.9f + 4.7f)) % 1f;
            float xFrac = Hash01(i * 11.7f + 0.9f) + MathF.Sin(time * 0.8f + i * 1.9f) * 0.015f;
            float yFrac = 1f - cyc;
            float fade = MathF.Sin(cyc * MathHelper.Pi) * 0.30f;

            Vector2 pos = new(topLeft.X + Math.Clamp(xFrac, 0.02f, 0.98f) * w, topLeft.Y + yFrac * h);
            float sz = 4.5f + Hash01(i * 5.3f) * 5.5f;
            Color col = (i % 4 == 0) ? accent : primary;

            sb.Draw(diamond, pos, null, Emission(col, fade),
                -MathHelper.PiOver2, dOrig, new Vector2((sz * 1.65f) / diamond.Width, (sz * 0.45f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawArenaDirectionalSpeedlines(
        SpriteBatch sb,
        Rectangle arenaWorldRect,
        float directionRad,
        float intensity01,
        Color primaryTint,
        Color accentTint,
        float speedScale = 1.0f,
        bool edgeBiased = true)
    {
        float inten = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || inten <= 0.01f || arenaWorldRect.IsEmpty)
            return;

        float time = Main.GlobalTimeWrappedHourly * (1.75f * speedScale);
        Vector2 center = arenaWorldRect.Center.ToVector2() - Main.screenPosition;
        Vector2 dir = directionRad.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float diagSpan = MathF.Sqrt(arenaWorldRect.Width * arenaWorldRect.Width + arenaWorldRect.Height * arenaWorldRect.Height);

        Texture2D needle = ElongatedNeedleRay;
        Vector2 orig = needle.Size() * 0.5f;

        const int count = 26;
        for (int i = 0; i < count; i++)
        {
            float h1 = Hash01(i * 19.3f + 3.1f);
            float h2 = Hash01(i * 41.7f + 7.9f);
            float cyc = (time * (0.72f + h2 * 0.65f) + h1) % 1f;

            float sideSign = (i % 2 == 0) ? 1f : -1f;
            float lateralFrac = edgeBiased
                ? MathHelper.Lerp(0.30f, 0.52f, Hash01(i * 29.1f + 1.3f)) * sideSign
                : (Hash01(i * 29.1f + 1.3f) * 2f - 1f) * 0.48f;

            float along = MathHelper.Lerp(-diagSpan * 0.56f, diagSpan * 0.56f, cyc);
            Vector2 pos = center + dir * along + perp * (lateralFrac * diagSpan * 0.72f);

            float len = MathHelper.Lerp(110f, 260f, h2) * (0.75f + 0.45f * inten);
            float thick = MathHelper.Lerp(1.6f, 3.4f, h1);
            float fade = MathF.Sin(cyc * MathHelper.Pi) * inten;
            Color col = (i % 5 == 0) ? accentTint : primaryTint;

            sb.Draw(needle, pos, null, Emission(col, fade * (i % 5 == 0 ? 0.34f : 0.24f)),
                directionRad, orig, new Vector2(len / needle.Width, thick / needle.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawArenaRadialDriveLines(
        SpriteBatch sb,
        Vector2 epicenterWorld,
        Rectangle arenaWorldRect,
        float intensity01,
        Color primaryTint,
        Color hotTint)
    {
        float inten = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || inten <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 origin = epicenterWorld - Main.screenPosition;
        float maxR = MathF.Sqrt(arenaWorldRect.Width * arenaWorldRect.Width + arenaWorldRect.Height * arenaWorldRect.Height) * 0.62f;

        Texture2D needle = ElongatedNeedleRay;
        Vector2 orig = new(0f, needle.Height * 0.5f);

        const int rays = 32;
        float snap = MathF.Floor(time * (14f + 10f * inten));
        for (int i = 0; i < rays; i++)
        {
            float ang = i * (MathHelper.TwoPi / rays) + Hash01(i * 13.1f + snap * 0.7f) * 0.08f;
            float h = Hash01(i * 27.9f + snap * 1.3f);
            float startR = MathHelper.Lerp(maxR * 0.48f, maxR * 0.80f, h);
            float len = MathHelper.Lerp(130f, 310f, 1f - h) * (0.75f + 0.45f * inten);
            float thick = MathHelper.Lerp(2.0f, 4.2f, h);
            Vector2 p = origin + ang.ToRotationVector2() * startR;
            Color col = (i % 4 == 0) ? hotTint : primaryTint;

            sb.Draw(needle, p, null, Emission(col, (0.16f + 0.28f * inten) * (0.65f + 0.35f * h)),
                ang, orig, new Vector2(len / needle.Width, thick / needle.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawArenaEdgePulseGlow(SpriteBatch sb, Rectangle arenaWorldRect, Color tint, float intensity01)
    {
        float inten = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || inten <= 0.01f || arenaWorldRect.IsEmpty)
            return;

        Vector2 tl = new Vector2(arenaWorldRect.Left, arenaWorldRect.Top) - Main.screenPosition;
        float w = arenaWorldRect.Width;
        float h = arenaWorldRect.Height;
        Texture2D bloom = SoftBloomCircle;
        Vector2 orig = bloom.Size() * 0.5f;
        float alpha = 0.24f * inten;

        sb.Draw(bloom, new Vector2(tl.X + w * 0.5f, tl.Y), null, Emission(tint, alpha), 0f, orig,
            new Vector2((w * 1.1f) / bloom.Width, 160f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, new Vector2(tl.X + w * 0.5f, tl.Y + h), null, Emission(tint, alpha), 0f, orig,
            new Vector2((w * 1.1f) / bloom.Width, 160f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, new Vector2(tl.X, tl.Y + h * 0.5f), null, Emission(tint, alpha), 0f, orig,
            new Vector2(150f / bloom.Width, (h * 1.1f) / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, new Vector2(tl.X + w, tl.Y + h * 0.5f), null, Emission(tint, alpha), 0f, orig,
            new Vector2(150f / bloom.Width, (h * 1.1f) / bloom.Height), SpriteEffects.None, 0f);
    }

    public static void DrawSapphireStarTrail(SpriteBatch sb, ReadOnlySpan<Vector2> worldTrail, float alpha, bool crimsonPlayerMode = false)
    {
        if (Main.dedServ || worldTrail.Length < 2 || alpha <= 0.02f)
            return;

        Color sapphire = crimsonPlayerMode ? new(252, 36, 74) : new(52, 168, 255);
        Color ice = crimsonPlayerMode ? new(255, 208, 218) : new(196, 242, 255);

        for (int i = 0; i < worldTrail.Length - 1; i++)
        {
            Vector2 a = worldTrail[i] - Main.screenPosition;
            Vector2 b = worldTrail[i + 1] - Main.screenPosition;
            float segLenSq = Vector2.DistanceSquared(a, b);
            if (segLenSq < 4f || segLenSq > 150f * 150f)
                continue;

            float frac = 1f - (i / (float)(worldTrail.Length - 1));
            float w = 5.8f * frac;
            DrawCrispLine(sb, a, b, w * 2.0f, Emission(sapphire, 0.25f * frac * alpha));
            DrawCrispLine(sb, a, b, w * 0.78f, Emission(ice, 0.46f * frac * alpha));
        }
    }

    public static void DrawParryImpactBurst(SpriteBatch sb, Vector2 worldPos, float progress01, float seed)
    {
        float t = Math.Clamp(progress01, 0f, 1f);
        if (Main.dedServ || t >= 1f)
            return;

        Vector2 pos = worldPos - Main.screenPosition;
        float ease = 1f - MathF.Pow(1f - t, 2.6f);
        float fade = MathF.Pow(1f - t, 1.35f);

        Color gold = new(255, 214, 88);
        Color whiteHot = new(255, 252, 232);
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ray = PointedStarRay;
        Vector2 dOrig = diamond.Size() * 0.5f;

        sb.Draw(bloom, pos, null, Emission(gold, 0.60f * fade),
            0f, bloom.Size() * 0.5f, (MathHelper.Lerp(28f, 124f, ease)) / bloom.Width, SpriteEffects.None, 0f);

        if (t < 0.48f)
        {
            float cFade = 1f - t / 0.48f;
            float cLen = MathHelper.Lerp(40f, 128f, ease);
            sb.Draw(ray, pos, null, Emission(whiteHot, 0.90f * cFade),
                seed, ray.Size() * 0.5f, new Vector2(cLen / ray.Width, (7f * cFade) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, pos, null, Emission(gold, 0.85f * cFade),
                seed + MathHelper.PiOver2, ray.Size() * 0.5f, new Vector2((cLen * 0.75f) / ray.Width, (6f * cFade) / ray.Height), SpriteEffects.None, 0f);
        }

        float ringR = MathHelper.Lerp(16f, 84f, ease);
        DrawCrispCircleOutline(sb, pos, ringR, 28, 2.8f * fade, Emission(gold, 0.92f * fade));
        DrawCrispCircleOutline(sb, pos, ringR * 0.68f, 24, 1.6f * fade, Emission(whiteHot, 0.72f * fade));

        for (int i = 0; i < 8; i++)
        {
            float ang = seed + i * (MathHelper.TwoPi / 8f);
            float dist = MathHelper.Lerp(10f, 82f, ease);
            Vector2 sp = pos + ang.ToRotationVector2() * dist;
            float len = MathHelper.Lerp(24f, 8f, t);
            sb.Draw(diamond, sp, null, Emission(i % 2 == 0 ? whiteHot : gold, 0.95f * fade),
                ang, dOrig, new Vector2(len / diamond.Width, (4.5f * fade) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    internal static void DrawCompactParryGauge(
        SpriteBatch sb,
        Vector2 topCenterScreen,
        bool bossVulnerable,
        int parryProgress,
        int parryTarget,
        float vulnerableRatio,
        float parryFlash,
        bool isPhase2Palette = false)
    {
        int totalPips = Math.Max(1, parryTarget);
        bool highCount = totalPips > 14;
        float pipW = highCount ? 13f : 26f;
        float pipH = 7f;
        float gap = highCount ? 3f : 6f;
        float groupExtra = highCount ? 6f : 0f;
        int groupBreaks = highCount ? (totalPips - 1) / 10 : 0;

        float totalW = totalPips * pipW + (totalPips - 1) * gap + groupBreaks * groupExtra;
        Vector2 barOrigin = new(topCenterScreen.X - totalW * 0.5f, topCenterScreen.Y + 12f);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(pixel, new Rectangle((int)(barOrigin.X - 10f), (int)(barOrigin.Y - 5f), (int)(totalW + 20f), (int)(pipH + 10f)),
            Surface(Color.Black, 0.85f));
        Color borderCol = bossVulnerable
            ? new Color(255, 214, 92)
            : (isPhase2Palette ? new Color(46, 198, 255) : new Color(220, 48, 86));
        DrawCrispRectOutline(sb, new Vector2(topCenterScreen.X, barOrigin.Y + pipH * 0.5f),
            new Vector2(totalW * 0.5f + 10f, pipH * 0.5f + 5f), 0f, 1.2f,
            Emission(borderCol, 0.58f));

        float cursorX = barOrigin.X;
        for (int i = 0; i < totalPips; i++)
        {
            if (highCount && i > 0 && i % 10 == 0)
                cursorX += groupExtra;

            Rectangle rect = new((int)cursorX, (int)barOrigin.Y, (int)pipW, (int)pipH);

            if (bossVulnerable)
            {
                float threshold = (i + 1f) / totalPips;
                bool lit = vulnerableRatio >= threshold - (1f / totalPips);
                Color c = lit ? new Color(255, 214, 92) : new Color(40, 32, 14);
                sb.Draw(pixel, rect, lit ? Emission(c, 0.95f) : Surface(c, 0.65f));
            }
            else
            {
                bool filled = i < parryProgress;
                Color c = filled
                    ? Color.Lerp(new Color(255, 214, 92), Color.White, parryFlash * 0.80f)
                    : new Color(44, 14, 24);
                sb.Draw(pixel, rect, filled ? Emission(c, 0.98f) : Surface(c, 0.72f));
            }

            cursorX += pipW + gap;
        }
    }

    /// <summary>
    /// Рисует либо полноразмерную OBB-арену, либо движущийся квадрат-клетку (Axiom Prison Cage)!
    /// </summary>
    public static void DrawStarArenaFrameObb(
        SpriteBatch sb,
        Vector2 obbCenterWorld,
        Vector2 obbHalfExtentsPx,
        float rotationRad,
        Rectangle screenBoundsWorld,
        bool starFormActive,
        bool bossVulnerable,
        int parryProgress,
        int parryTarget,
        float vulnerableRatio,
        float boundaryFlash,
        float parryFlash,
        bool isPhase2Palette = false)
    {
        if (Main.dedServ)
            return;

        bool isMovingCage = !isPhase2Palette && obbHalfExtentsPx.X < screenBoundsWorld.Width * 0.36f;

        if (isMovingCage)
        {
            Vector2 outerTl = new Vector2(screenBoundsWorld.Left + 4f, screenBoundsWorld.Top + 4f) - Main.screenPosition;
            Vector2 outerSize = new(screenBoundsWorld.Width - 8f, screenBoundsWorld.Height - 8f);
            DrawCrispRectOutline(sb, outerTl + outerSize * 0.5f, outerSize * 0.5f, 0f, 1.4f, Surface(new Color(140, 36, 62), 0.34f));

            DrawAxiomPrisonCage(sb, obbCenterWorld, obbHalfExtentsPx, rotationRad, boundaryFlash);

            Vector2 cageGaugeTop = new(screenBoundsWorld.Center.X - Main.screenPosition.X, screenBoundsWorld.Top - Main.screenPosition.Y + 4f);
            DrawCompactParryGauge(sb, cageGaugeTop, bossVulnerable, parryProgress, parryTarget, vulnerableRatio, parryFlash, isPhase2Palette);
            return;
        }

        Vector2 screenCenter = obbCenterWorld - Main.screenPosition;
        Color p2Col = Color.Lerp(new Color(38, 166, 255), new Color(36, 240, 148), 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f));
        Color frameBase = bossVulnerable
            ? new Color(255, 214, 92)
            : (isPhase2Palette
                ? (starFormActive ? p2Col : new Color(28, 96, 138))
                : (starFormActive ? new Color(242, 46, 86) : new Color(138, 42, 66)));

        Color frameCol = Color.Lerp(frameBase, Color.White, Math.Clamp(boundaryFlash * 0.8f, 0f, 1f));
        float frameAlpha = starFormActive ? 0.88f : 0.48f;

        DrawCrispRectOutline(sb, screenCenter, obbHalfExtentsPx, rotationRad, 9.0f + boundaryFlash * 3.0f, Emission(frameCol, 0.28f + boundaryFlash * 0.25f));
        DrawCrispRectOutline(sb, screenCenter, obbHalfExtentsPx, rotationRad, 2.8f + boundaryFlash * 1.4f, Surface(frameCol, frameAlpha));
        DrawCrispRectOutline(sb, screenCenter, obbHalfExtentsPx - new Vector2(4f), rotationRad, 1.1f, Emission(Color.White, 0.55f));

        Vector2 gaugeTop = new(screenBoundsWorld.Center.X - Main.screenPosition.X, screenBoundsWorld.Top - Main.screenPosition.Y + 4f);
        DrawCompactParryGauge(sb, gaugeTop, bossVulnerable, parryProgress, parryTarget, vulnerableRatio, parryFlash, isPhase2Palette);
    }

    /// <summary>
    /// Стилизованный движущийся квадрат-клетка, запирающий игрока во время баллистического обстрела.
    /// </summary>
    public static void DrawAxiomPrisonCage(
        SpriteBatch sb,
        Vector2 cageCenterWorld,
        Vector2 halfExtentsPx,
        float rotationRad,
        float bumpFlash01)
    {
        if (Main.dedServ)
            return;

        Vector2 c = cageCenterWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.85f + 0.15f * MathF.Sin(time * 9.5f);

        Color crimson = new(252, 34, 78);
        Color roseHot = new(255, 178, 202);
        Color railCol = Color.Lerp(crimson, Color.White, Math.Clamp(bumpFlash01 * 0.82f, 0f, 1f));

        // 1. Внутренняя едва заметная чертёжная сетка клетки (подчёркивает границы манёвра)
        Vector2 ax = rotationRad.ToRotationVector2();
        Vector2 ay = (rotationRad + MathHelper.PiOver2).ToRotationVector2();
        Color innerGrid = Emission(crimson, 0.10f + 0.08f * bumpFlash01);
        DrawCrispLine(sb, c - ax * halfExtentsPx.X, c + ax * halfExtentsPx.X, 1.0f, innerGrid);
        DrawCrispLine(sb, c - ay * halfExtentsPx.Y, c + ay * halfExtentsPx.Y, 1.0f, innerGrid);

        // 2. Тройной светящийся контур силовой клетки (мягкая аура + плазменная рама + острая белая нить)
        DrawCrispRectOutline(sb, c, halfExtentsPx, rotationRad, 13.0f * pulse + bumpFlash01 * 4.5f, Emission(crimson, 0.28f + 0.24f * bumpFlash01));
        DrawCrispRectOutline(sb, c, halfExtentsPx, rotationRad, 4.8f + bumpFlash01 * 2.0f, Emission(railCol, 0.96f));
        DrawCrispRectOutline(sb, c, halfExtentsPx, rotationRad, 1.8f, Emission(Color.White, 0.98f));
        // Тонкая внешняя рамка-дублёр на +7px
        DrawCrispRectOutline(sb, c, halfExtentsPx + new Vector2(7f), rotationRad, 1.1f, Emission(roseHot, 0.36f));

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;

        // 2б. Острые внутренние плазменные зубцы вдоль всех 4 граней (явный визуальный сигнал: края дамажат!)
        const int teethPerSide = 7;
        for (int side = 0; side < 4; side++)
        {
            float sideAng = rotationRad + side * MathHelper.PiOver2;
            Vector2 outNormal = sideAng.ToRotationVector2();
            Vector2 tangent = new(-outNormal.Y, outNormal.X);
            float distToEdge = (side % 2 == 0) ? halfExtentsPx.X : halfExtentsPx.Y;
            float spanAlong = ((side % 2 == 0) ? halfExtentsPx.Y : halfExtentsPx.X) - 22f;

            for (int t = 0; t < teethPerSide; t++)
            {
                float u = (t / (float)(teethPerSide - 1)) * 2f - 1f;
                Vector2 basePt = c + outNormal * (distToEdge - 3.5f) + tangent * (u * spanAlong);
                float toothPulse = 0.85f + 0.15f * MathF.Sin(time * 14f + side * 1.9f + t * 0.9f);
                sb.Draw(diamond, basePt - outNormal * 4.5f, null, Emission(crimson, 0.90f),
                    sideAng + MathHelper.Pi, dOrig, new Vector2((14f * toothPulse) / diamond.Width, 6.2f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, basePt - outNormal * 3.5f, null, Emission(Color.White, 0.85f),
                    sideAng + MathHelper.Pi, dOrig, new Vector2((9f * toothPulse) / diamond.Width, 2.8f / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        // 3. Четыре угловых кристаллических замка (вращающиеся ромбы на каждом углу клетки)

        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Vector2 corner = c + ax * (sx * halfExtentsPx.X) + ay * (sy * halfExtentsPx.Y);
                sb.Draw(bloom, corner, null, Emission(crimson, 0.55f + 0.25f * bumpFlash01), 0f, bloom.Size() * 0.5f, 36f / bloom.Width, SpriteEffects.None, 0f);
                DrawCrispRectOutline(sb, corner, new Vector2(9f), MathHelper.PiOver4 + time * 1.8f * sx * sy, 1.8f, Emission(Color.White, 0.95f));
                sb.Draw(diamond, corner, null, Emission(roseHot, 0.95f), rotationRad, dOrig, new Vector2(12f / diamond.Width, 6f / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // ПРОКАЧАННЫЙ ВИЗУАЛ ВСЕХ ЛАЗЕРОВ (ПЛАЗМЕННАЯ ОБОЛОЧКА + СПИРАЛЬНАЯ ВОЛНА + МИКРО-МОЛНИИ)
    // =========================================================================

    /// <summary>
    /// Общий высокодетализированный плазменный луч:
    /// мягкая алая лента + внешняя аура + парные рельсы + спиральная энергетическая нить + бритвенно-белое ядро + бегущие искры.
    /// </summary>
    private static void DrawHighDetailPlasmaBeamCore(
        SpriteBatch sb,
        Vector2 aScreen,
        Vector2 bScreen,
        float halfWidthPx,
        Color outerCol,
        Color midCol,
        Color railCol,
        float intensity,
        float seed,
        bool drawHelixAndSparks = true)
    {
        Vector2 delta = bScreen - aScreen;
        float len = delta.Length();
        if (len <= 2f || intensity <= 0.01f)
            return;

        float rot = delta.ToRotation();
        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);
        float time = Main.GlobalTimeWrappedHourly;
        float w = halfWidthPx * 2f;
        float pulse = 0.90f + 0.10f * MathF.Sin(time * 22f + seed * 3.7f);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 dOrig = diamond.Size() * 0.5f;

        // 1. Широкая мягкая плазменная корона через SoftBeamRibbon (гладкий оптический градиент поперёк луча!)
        sb.Draw(ribbon, aScreen, null, Emission(outerCol, 0.34f * intensity),
            rot, ribOrig, new Vector2(len / ribbon.Width, (w * 4.4f * pulse) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, aScreen, null, Emission(midCol, 0.62f * intensity),
            rot, ribOrig, new Vector2(len / ribbon.Width, (w * 2.15f * pulse) / ribbon.Height), SpriteEffects.None, 0f);

        // 2. Парные геометрические чертёжные рельсы по бокам луча
        float railOff = halfWidthPx * 1.38f;
        DrawCrispLine(sb, aScreen + perp * railOff, bScreen + perp * railOff, 1.35f, Emission(railCol, 0.72f * intensity));
        DrawCrispLine(sb, aScreen - perp * railOff, bScreen - perp * railOff, 1.35f, Emission(railCol, 0.72f * intensity));

        // 3. Ослепительно-белый монолитный стержень + пересвеченная сердцевина
        DrawCrispLine(sb, aScreen, bScreen, w * 0.88f, Surface(Color.White, 0.98f * intensity));
        DrawCrispLine(sb, aScreen, bScreen, w * 0.46f, Emission(Color.White, 1.0f * intensity));

        if (!drawHelixAndSparks)
            return;

        // 4. Бегущая спиральная энергетическая нить (обвивает луч, мгновенно поднимая ощущение мощности!)
        int helixSegs = Math.Clamp((int)(len / 34f), 4, 28);
        float amp = halfWidthPx * 1.25f;
        Vector2 prevH = aScreen;
        for (int i = 1; i <= helixSegs; i++)
        {
            float frac = i / (float)helixSegs;
            float env = MathF.Sin(frac * MathHelper.Pi);
            float wave = MathF.Sin(frac * len * 0.036f - time * 18.5f + seed * 4.1f) * amp * (0.35f + 0.65f * env);
            Vector2 curH = Vector2.Lerp(aScreen, bScreen, frac) + perp * wave;
            DrawCrispLine(sb, prevH, curH, 1.8f, Emission(midCol, 0.72f * intensity));
            prevH = curH;
        }

        // 5. Бегущие вдоль луча световые кристаллы-импульсы
        int sparkCount = Math.Clamp((int)(len / 200f), 1, 6);
        for (int i = 0; i < sparkCount; i++)
        {
            float cyc = (time * 1.65f + seed * 0.37f + i / (float)sparkCount) % 1f;
            Vector2 sp = Vector2.Lerp(aScreen, bScreen, cyc);
            float fade = MathF.Sin(cyc * MathHelper.Pi) * intensity;
            sb.Draw(diamond, sp, null, Emission(Color.White, 0.90f * fade),
                rot, dOrig, new Vector2(32f / diamond.Width, (w * 0.88f) / diamond.Height), SpriteEffects.None, 0f);
            float sideSign = (i % 2 == 0) ? 1f : -1f;
            sb.Draw(diamond, sp + perp * (railOff * sideSign), null, Emission(railCol, 0.80f * fade),
                rot, dOrig, new Vector2(16f / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawOrnateClockworkLaserSegment(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float halfWidthPx,
        bool capStart,
        bool capEnd,
        bool reversedMode,
        float seed)
    {
        if (Main.dedServ)
            return;

        Vector2 a = startWorld - Main.screenPosition;
        Vector2 b = endWorld - Main.screenPosition;
        Vector2 delta = b - a;
        float len = delta.Length();
        if (len <= 2f)
            return;

        float rot = delta.ToRotation();
        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);

        Color auraOuter = reversedMode ? new Color(255, 36, 108) : new Color(238, 22, 64);
        Color auraMid   = reversedMode ? new Color(255, 168, 218) : new Color(255, 178, 202);
        Color railCol   = reversedMode ? new Color(255, 204, 236) : new Color(255, 126, 164);

        DrawHighDetailPlasmaBeamCore(sb, a, b, halfWidthPx, auraOuter, auraMid, railCol, intensity: 1.0f, seed, drawHelixAndSparks: true);

        // Орнаментальные кристаллические ворота-торцы с крест-бликами на границах проёма
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ray = PointedStarRay;
        Vector2 dOrig = diamond.Size() * 0.5f;

        void DrawGapGateCap(Vector2 capPos)
        {
            float capHalf = halfWidthPx * 2.35f;
            sb.Draw(bloom, capPos, null, Emission(auraOuter, 0.64f), 0f, bloom.Size() * 0.5f, 52f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, capPos, null, Emission(Color.White, 0.92f), 0f, bloom.Size() * 0.5f, 22f / bloom.Width, SpriteEffects.None, 0f);
            DrawCrispLine(sb, capPos - perp * capHalf, capPos + perp * capHalf, 3.4f, Emission(Color.White, 0.98f));
            DrawCrispLine(sb, capPos - perp * (capHalf * 1.32f), capPos + perp * (capHalf * 1.32f), 1.6f, Emission(auraMid, 0.82f));
            sb.Draw(diamond, capPos, null, Emission(Color.White, 0.98f),
                rot + MathHelper.PiOver2, dOrig, new Vector2((capHalf * 1.45f) / diamond.Width, 8.0f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, capPos, null, Emission(auraMid, 0.65f),
                rot + MathHelper.PiOver2, ray.Size() * 0.5f, new Vector2((capHalf * 2.6f) / ray.Width, 5.5f / ray.Height), SpriteEffects.None, 0f);
        }

        if (capStart) DrawGapGateCap(a);
        if (capEnd) DrawGapGateCap(b);
    }

    public static void DrawChaseStrikeLaser(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        Vector2 lockPointWorld,
        float telegraph01,
        float fire01,
        float halfWidthPx,
        bool isPunishCross)
    {
        if (Main.dedServ)
            return;

        Vector2 a = startWorld - Main.screenPosition;
        Vector2 b = endWorld - Main.screenPosition;
        Vector2 lockPos = lockPointWorld - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ray = PointedStarRay;
        Vector2 dOrig = diamond.Size() * 0.5f;

        if (fire01 > 0.01f)
        {
            float f = Math.Clamp(fire01, 0f, 1f);
            float liveHalfW = halfWidthPx * MathHelper.Lerp(0.45f, 1.12f, f);
            Color outer = isPunishCross ? new Color(255, 28, 98) : new Color(242, 22, 66);
            Color mid   = isPunishCross ? new Color(255, 188, 226) : new Color(255, 134, 168);
            Color rail  = isPunishCross ? new Color(255, 222, 240) : new Color(255, 178, 198);

            DrawHighDetailPlasmaBeamCore(sb, a, b, liveHalfW, outer, mid, rail, intensity: f, seed: (a.X + a.Y) * 0.01f, drawHelixAndSparks: true);

            // Яркие крест-вспышки на излучателе и в точке фиксации
            sb.Draw(bloom, lockPos, null, Emission(outer, 0.58f * f), 0f, bloom.Size() * 0.5f, (liveHalfW * 7.5f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(ray, lockPos, null, Emission(Color.White, 0.85f * f), 0f, ray.Size() * 0.5f, new Vector2(90f / ray.Width, (6f * f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, lockPos, null, Emission(Color.White, 0.85f * f), MathHelper.PiOver2, ray.Size() * 0.5f, new Vector2(90f / ray.Width, (6f * f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, a, null, Emission(Color.White, 0.90f * f), 0f, bloom.Size() * 0.5f, (liveHalfW * 5.2f) / bloom.Width, SpriteEffects.None, 0f);
            return;
        }

        if (telegraph01 > 0.01f)
        {
            float t = Math.Clamp(telegraph01, 0f, 1f);
            float snap = t * t;
            Color teleCol = Color.Lerp(isPunishCross ? new Color(255, 86, 138) : new Color(255, 48, 88), Color.White, snap);

            DrawCrispLine(sb, a, b, MathHelper.Lerp(1.6f, 4.8f, snap), Emission(teleCol, MathHelper.Lerp(0.28f, 0.96f, t)));

            Vector2 dir = (b - a).SafeNormalize(Vector2.UnitX);
            Vector2 perp = new(-dir.Y, dir.X);
            float railDist = MathHelper.Lerp(halfWidthPx * 3.0f, halfWidthPx * 0.88f, t);
            DrawCrispLine(sb, a + perp * railDist, b + perp * railDist, 1.3f, Emission(teleCol, 0.48f * t));
            DrawCrispLine(sb, a - perp * railDist, b - perp * railDist, 1.3f, Emission(teleCol, 0.48f * t));

            // Двойной сжимающийся прицельный ромб в точке фиксации
            float lockR = MathHelper.Lerp(36f, 9f, t);
            DrawCrispRectOutline(sb, lockPos, new Vector2(lockR), MathHelper.PiOver4 + t * 0.9f, 2.0f, Emission(teleCol, 0.90f * t));
            DrawCrispCircleOutline(sb, lockPos, lockR * 0.65f, 20, 1.2f, Emission(Color.White, 0.65f * t));

            // Кристаллический излучатель на кромке арены
            sb.Draw(bloom, a, null, Emission(teleCol, 0.55f * t), 0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, a, null, Emission(Color.White, 0.95f * t), dir.ToRotation(), dOrig,
                new Vector2(22f / diamond.Width, 11f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawMiniAxiomLaser(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float telegraph01,
        float firing01,
        float halfWidthPx)
    {
        if (Main.dedServ)
            return;

        Vector2 a = startWorld - Main.screenPosition;
        Vector2 b = endWorld - Main.screenPosition;

        if (firing01 > 0.01f)
        {
            float f = Math.Clamp(firing01, 0f, 1f);
            DrawHighDetailPlasmaBeamCore(sb, a, b, halfWidthPx * MathHelper.Lerp(0.48f, 1.05f, f),
                new Color(245, 24, 68), new Color(255, 136, 168), new Color(255, 198, 214), f, seed: a.X * 0.02f, drawHelixAndSparks: true);

            Texture2D bloom = SoftBloomCircle;
            sb.Draw(bloom, a, null, Emission(Color.White, 0.94f * f), 0f, bloom.Size() * 0.5f, (halfWidthPx * 6.5f) / bloom.Width, SpriteEffects.None, 0f);
            return;
        }

        if (telegraph01 > 0.01f)
        {
            float t = Math.Clamp(telegraph01, 0f, 1f);
            Color teleCol = Color.Lerp(new Color(255, 58, 96), Color.White, MathF.Pow(t, 2.5f));
            DrawCrispLine(sb, a, b, MathHelper.Lerp(1.6f, 4.4f, t), Emission(teleCol, MathHelper.Lerp(0.24f, 0.90f, t)));

            if (t > 0.50f)
            {
                Vector2 dir = (b - a).SafeNormalize(Vector2.UnitX);
                Vector2 perp = new(-dir.Y, dir.X);
                float spread = MathHelper.Lerp(halfWidthPx * 2.4f, halfWidthPx * 0.95f, (t - 0.50f) / 0.50f);
                Color railCol = Emission(new Color(255, 185, 204), 0.52f * t);
                DrawCrispLine(sb, a + perp * spread, b + perp * spread, 1.35f, railCol);
                DrawCrispLine(sb, a - perp * spread, b - perp * spread, 1.35f, railCol);
            }
        }
    }

    /// <summary>
    /// 3D + параллакс боковые лазеры для Акта 4 переходной фазы:
    /// чем ближе слой к краю экрана, тем меньше Z (ближе к камере -> толще, ярче и сильнее параллакс-сдвиг от игрока!).
    /// </summary>
    public static void Draw3DParallaxFlankLaser(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float depthZ,           // 0.42 (самый ближний у края экрана) .. 1.40 (глубокий у центрального коридора)
        Vector2 playerOffsetNorm, // (-1..1, -1..1) смещение игрока от центра арены для живого 3D-параллакса
        bool reversedTint,
        float alpha,
        float seed)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        float safeZ = Math.Max(0.32f, depthZ);
        float nearness = Math.Clamp(1f / safeZ, 0.55f, 2.5f);

        // Реальный 3D-параллакс: ближние (малый Z у краёв экрана) ощутимо сдвигаются при движении звезды игрока!
        float parallaxStrength = MathHelper.Lerp(8f, 88f, Math.Clamp((nearness - 0.65f) / 1.75f, 0f, 1f));
        Vector2 parallaxShift = -playerOffsetNorm * parallaxStrength;

        Vector2 a = startWorld - Main.screenPosition + parallaxShift;
        Vector2 b = endWorld - Main.screenPosition + parallaxShift;

        float halfW = Math.Clamp(6.0f * nearness, 4.0f, 17.5f);
        float depthIntensity = Math.Clamp(MathHelper.Lerp(0.42f, 1.0f, (nearness - 0.55f) / 1.45f), 0.35f, 1.0f) * alpha;

        Color outer = reversedTint ? new Color(255, 32, 102) : new Color(236, 20, 62);
        Color mid   = reversedTint ? new Color(255, 168, 214) : new Color(255, 152, 186);
        Color rail  = reversedTint ? new Color(255, 210, 236) : new Color(255, 198, 216);

        // Самые ближние слои получают полноценную спираль и бегущие кристаллы, дальние — чистый плазменный луч
        DrawHighDetailPlasmaBeamCore(sb, a, b, halfW, outer, mid, rail, depthIntensity, seed, drawHelixAndSparks: nearness >= 1.05f);
    }

    public static void DrawMiniAxiomConstruct(
        SpriteBatch sb,
        Vector2 worldCenter,
        float aimAngle,
        float reveal01,
        float charge01,
        float firing01)
    {
        float rev = Math.Clamp(reveal01, 0f, 1f);
        if (Main.dedServ || rev <= 0.01f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float r = 24f * rev;

        Color deep = new(24, 4, 12);
        Color crimson = new(252, 34, 76);
        Color hot = new(255, 226, 234);
        Color activeAccent = Color.Lerp(crimson, Color.White, Math.Max(charge01 * 0.55f, firing01 * 0.85f));

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;

        sb.Draw(bloom, pos, null, Emission(activeAccent, (0.42f + 0.45f * Math.Max(charge01, firing01)) * rev),
            0f, bloom.Size() * 0.5f, (r * 4.0f) / bloom.Width, SpriteEffects.None, 0f);

        if (charge01 > 0.02f)
        {
            float chargeR = MathHelper.Lerp(r * 3.1f, r * 1.0f, charge01);
            DrawCrispCircleOutline(sb, pos, chargeR, 24, 1.8f, Emission(Color.Lerp(crimson, Color.White, charge01), 0.72f * charge01));
        }

        DrawCrispCircleOutline(sb, pos, r * 1.15f, 24, 1.5f, Emission(crimson, 0.72f * rev));
        float spin = time * (1.8f + charge01 * 5.5f + firing01 * 7f);
        for (int i = 0; i < 4; i++)
        {
            float ang = spin + i * MathHelper.PiOver2;
            Vector2 p = pos + ang.ToRotationVector2() * (r * 1.05f);
            sb.Draw(diamond, p, null, Emission(activeAccent, 0.88f * rev),
                ang + MathHelper.PiOver2, dOrig, new Vector2((14f * rev) / diamond.Width, (4.8f * rev) / diamond.Height), SpriteEffects.None, 0f);
        }

        DrawCrispRectOutline(sb, pos, new Vector2(r * 0.64f), MathHelper.PiOver4 + time * 0.6f, 2.0f, Emission(hot, 0.92f * rev));
        sb.Draw(diamond, pos, null, Surface(deep, 0.96f * rev),
            aimAngle, dOrig, new Vector2((r * 1.55f) / diamond.Width, (r * 1.10f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, Emission(activeAccent, 0.96f * rev),
            aimAngle, dOrig, new Vector2((r * 1.18f) / diamond.Width, (r * 0.68f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, Emission(Color.White, 0.98f * rev),
            aimAngle, dOrig, new Vector2((r * 0.62f) / diamond.Width, (r * 0.28f) / diamond.Height), SpriteEffects.None, 0f);
    }

    public static void DrawFallingHorizontalWallSegment(
        SpriteBatch sb,
        float leftWorldX,
        float rightWorldX,
        float worldY,
        float halfThicknessPx,
        bool isAccentStyle,
        float seed,
        float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f || rightWorldX - leftWorldX <= 3f)
            return;

        float sx0 = leftWorldX - Main.screenPosition.X;
        float sx1 = rightWorldX - Main.screenPosition.X;
        float sy = worldY - Main.screenPosition.Y;
        float segW = sx1 - sx0;
        Vector2 center = new((sx0 + sx1) * 0.5f, sy);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color wakeCol = isAccentStyle ? new Color(255, 62, 108) : new Color(220, 26, 68);
        sb.Draw(pixel, new Vector2(sx0, sy - halfThicknessPx - 28f), new Rectangle(0, 0, 1, 1),
            Emission(wakeCol, 0.14f * alpha), 0f, Vector2.Zero, new Vector2(segW, 28f), SpriteEffects.None, 0f);
        sb.Draw(pixel, new Vector2(sx0, sy - halfThicknessPx - 12f), new Rectangle(0, 0, 1, 1),
            Emission(new Color(255, 172, 198), 0.18f * alpha), 0f, Vector2.Zero, new Vector2(segW, 12f), SpriteEffects.None, 0f);

        Vector2 halfSizeRotated = new(halfThicknessPx, segW * 0.5f);
        AxiomPlasmaPalette pal = isAccentStyle
            ? AxiomPlasmaPalette.SteppedRuby
            : AxiomPlasmaPalette.DeepCrimsonWall;

        DrawAxiomPlasmaRect(
            sb,
            center,
            halfSizeRotated,
            rotation: MathHelper.PiOver2,
            in pal,
            seed: seed,
            pulse01: isAccentStyle ? 0.36f : 0.18f,
            alpha: alpha,
            parryChevronMode: false
        );
    }

    public static void DrawFallingHorizontalParryBarrier(
        SpriteBatch sb,
        float leftWorldX,
        float rightWorldX,
        float worldY,
        float halfThicknessPx,
        float splitProgress01,
        float seed,
        float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f || rightWorldX - leftWorldX <= 4f)
            return;

        float sx0 = leftWorldX - Main.screenPosition.X;
        float sx1 = rightWorldX - Main.screenPosition.X;
        float sy = worldY - Main.screenPosition.Y;
        float midX = (sx0 + sx1) * 0.5f;
        float split = Math.Clamp(splitProgress01, 0f, 1f);
        float gapHalf = split * split * Math.Min(240f, (sx1 - sx0) * 0.65f);
        float op = alpha * (1f - split);
        if (op <= 0.01f)
            return;

        AxiomPlasmaPalette goldPal = AxiomPlasmaPalette.ImperialGold;

        void DrawHalf(float xStart, float xEnd, float halfSeed)
        {
            if (xEnd - xStart <= 4f)
                return;
            Vector2 c = new((xStart + xEnd) * 0.5f, sy);
            Vector2 hs = new(halfThicknessPx, (xEnd - xStart) * 0.5f);
            DrawAxiomPlasmaRect(sb, c, hs, MathHelper.PiOver2, in goldPal, halfSeed, pulse01: 0.72f + split * 0.28f, alpha: op, parryChevronMode: true);
        }

        if (split <= 0.001f)
        {
            DrawHalf(sx0, sx1, seed);
        }
        else
        {
            DrawHalf(sx0 - gapHalf, midX - gapHalf, seed);
            DrawHalf(midX + gapHalf, sx1 + gapHalf, seed + 5.1f);
        }
    }

    public static void DrawBossCastShockRing(SpriteBatch sb, Vector2 bossWorld, float progress01, Color tint, float maxRadiusPx = 220f)
    {
        float t = Math.Clamp(progress01, 0f, 1f);
        if (Main.dedServ || t <= 0f || t >= 1f)
            return;

        Vector2 pos = bossWorld - Main.screenPosition;
        float ease = 1f - MathF.Pow(1f - t, 2.4f);
        float fade = MathF.Pow(1f - t, 1.4f);
        float r = MathHelper.Lerp(32f, maxRadiusPx, ease);
        DrawCrispCircleOutline(sb, pos, r, 40, 3.0f * fade, Emission(tint, 0.80f * fade));
        DrawCrispRectOutline(sb, pos, new Vector2(r * 0.72f), MathHelper.PiOver4 + t * 0.5f, 1.5f * fade, Emission(Color.White, 0.48f * fade));
    }

    public static void DrawAttackChainFlash(SpriteBatch sb, Vector2 bossWorld, float progress01, Color tint)
    {
        float t = Math.Clamp(progress01, 0f, 1f);
        if (Main.dedServ || t <= 0f || t >= 1f)
            return;

        Vector2 pos = bossWorld - Main.screenPosition;
        float ease = 1f - MathF.Pow(1f - t, 2.5f);
        float fade = MathF.Pow(1f - t, 1.5f);

        float r = MathHelper.Lerp(28f, 360f, ease);
        DrawCrispCircleOutline(sb, pos, r, 48, 2.8f * fade, Emission(tint, 0.68f * fade));
        DrawCrispRectOutline(sb, pos, new Vector2(r * 0.65f), MathHelper.PiOver4 + t * 0.9f, 1.6f * fade, Emission(Color.White, 0.48f * fade));

        Texture2D ray = PointedStarRay;
        Vector2 orig = ray.Size() * 0.5f;
        float rayLen = MathHelper.Lerp(90f, 320f, ease);
        sb.Draw(ray, pos, null, Emission(tint, 0.55f * fade), 0f, orig,
            new Vector2(rayLen / ray.Width, (10f * fade) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, pos, null, Emission(Color.White, 0.45f * fade), MathHelper.PiOver2, orig,
            new Vector2((rayLen * 0.85f) / ray.Width, (8f * fade) / ray.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Плотно уложенный ("в упор друг к другу") лазерный луч для вращающегося коридора Акта 1:
    /// чистый плазменный стержень с мягкой алой короной без лишнего пересвета при 28+ лучах рядом.
    /// </summary>
    public static void DrawPackedCorridorLaserRay(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float halfWidthPx,
        float intensity,
        float seed)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        Vector2 a = startWorld - Main.screenPosition;
        Vector2 b = endWorld - Main.screenPosition;
        Vector2 delta = b - a;
        float len = delta.Length();
        if (len <= 2f)
            return;

        float rot = delta.ToRotation();
        float time = Main.GlobalTimeWrappedHourly;
        float w = halfWidthPx * 2f;
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 16f + seed * 2.7f);

        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // Мягкая красная плазменная заливка вплотную к соседним лучам + острая бело-розовая сердцевина
        sb.Draw(ribbon, a, null, Emission(new Color(215, 16, 56), 0.28f * intensity * pulse),
            rot, ribOrig, new Vector2(len / ribbon.Width, (w * 3.8f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, a, null, Emission(new Color(255, 86, 124), 0.52f * intensity),
            rot, ribOrig, new Vector2(len / ribbon.Width, (w * 1.65f) / ribbon.Height), SpriteEffects.None, 0f);
        DrawCrispLine(sb, a, b, w * 0.58f, Surface(new Color(255, 224, 232), 0.90f * intensity));
        DrawCrispLine(sb, a, b, w * 0.26f, Emission(Color.White, 0.95f * intensity));
    }

    /// <summary>
    /// Защитное плазменное ядро-кольцо вокруг Axiom в центре Акта 1 (не даёт сидеть прямо на оси босса,
    /// вынуждая кружить внутри вращающегося коридора).
    /// </summary>
    public static void DrawAxiomHubBarrierRing(
        SpriteBatch sb,
        Vector2 bossWorld,
        float radiusPx,
        float corridorCenterAngle,
        float corridorHalfAngle,
        float telegraph01,
        bool isLive)
    {
        if (Main.dedServ || radiusPx <= 4f)
            return;

        Vector2 c = bossWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Color crimson = new(245, 28, 72);
        Color roseHot = new(255, 198, 214);

        if (!isLive)
        {
            float t = Math.Clamp(telegraph01, 0f, 1f);
            float r = MathHelper.Lerp(radiusPx * 0.35f, radiusPx, t);
            DrawCrispCircleOutline(sb, c, r, 40, MathHelper.Lerp(1.5f, 3.2f, t), Emission(roseHot, MathHelper.Lerp(0.22f, 0.85f, t)));
            return;
        }

        float pulse = 0.90f + 0.10f * MathF.Sin(time * 14f);
        DrawCrispCircleOutline(sb, c, radiusPx, 48, 9.0f * pulse, Emission(crimson, 0.30f));
        DrawCrispCircleOutline(sb, c, radiusPx, 48, 3.6f, Emission(roseHot, 0.94f));
        DrawCrispCircleOutline(sb, c, radiusPx, 48, 1.5f, Emission(Color.White, 0.98f));

        // Дуга-ориентир прямо на входе коридора (показывает, где сейчас открыто окно!)
        const int arcSteps = 10;
        float a0 = corridorCenterAngle - corridorHalfAngle;
        float a1 = corridorCenterAngle + corridorHalfAngle;
        Vector2 prev = c + a0.ToRotationVector2() * (radiusPx + 10f);
        for (int i = 1; i <= arcSteps; i++)
        {
            float ang = MathHelper.Lerp(a0, a1, i / (float)arcSteps);
            Vector2 next = c + ang.ToRotationVector2() * (radiusPx + 10f);
            DrawCrispLine(sb, prev, next, 2.2f, Emission(new Color(120, 232, 255), 0.78f));
            prev = next;
        }
    }
}
