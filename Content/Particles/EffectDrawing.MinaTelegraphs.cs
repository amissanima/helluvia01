using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static void MinaTellStroke(SpriteBatch sb, Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 delta = b - a;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(pixel, a, null, color, delta.ToRotation(), new Vector2(0f, pixel.Height * 0.5f),
            new Vector2(delta.Length() / pixel.Width, width / pixel.Height), SpriteEffects.None, 0f);
    }

    internal const int MinaDashHitRayTicks = 13;

    private static readonly (float Angle, float Length, bool Forked)[] MinaDashHitRays =
    [
        (-0.43f, 228f, false), (0.54f, 206f, true), (0.13f, 179f, false),
        (-1.08f, 150f, true), (1.23f, 126f, false), (-1.97f, 92f, false),
        (2.34f, 130f, true), (-2.82f, 118f, false), (2.95f, 81f, false)
    ];

    internal static void DrawMinaDashHitRays(SpriteBatch sb, Vector2 center, float angle, int age)
    {
        float t = age / (float)MinaDashHitRayTicks;
        float alpha = 1f - MathHelper.SmoothStep(0f, 1f, t);
        float extent = MathHelper.SmoothStep(0.72f, 1f, Math.Min(age / 4f, 1f));
        Vector2 origin = center - Main.screenPosition;
        Color ink = Surface(new Color(40, 4, 26), alpha * 0.94f);
        Color ruby = Surface(new Color(255, 61, 105), alpha * 0.95f);
        Color core = Surface(new Color(255, 238, 222), alpha);
        float root = 24f + 42f * t * t;

        void LightningSegment(Vector2 a, Vector2 b, float width)
        {
            MinaTellStroke(sb, a, b, width + 1.8f, ink);
            MinaTellStroke(sb, a, b, width, core);
        }

        foreach (var ray in MinaDashHitRays)
        {
            Vector2 axis = (angle + ray.Angle).ToRotationVector2();
            Vector2 start = origin + axis * root;
            Vector2 end = origin + axis * (ray.Length * extent + 38f * t);
            if (!ray.Forked)
            {
                DrawBeamSegment(sb, start, end, 4.3f, ink);
                DrawBeamSegment(sb, start, end, 2.9f, ruby);
                DrawBeamSegment(sb, start, Vector2.Lerp(start, end, 0.86f), 1.65f, core);
                continue;
            }

            Vector2 normal = new(-axis.Y, axis.X);
            float side = MathF.Sign(ray.Angle);
            Vector2 a = Vector2.Lerp(start, end, 0.33f) + normal * (8f * side);
            Vector2 b = Vector2.Lerp(start, end, 0.55f) - normal * (5f * side);
            Vector2 c = Vector2.Lerp(start, end, 0.78f) + normal * (5f * side);
            LightningSegment(start, a, 2.15f);
            LightningSegment(a, b, 1.9f);
            LightningSegment(b, c, 1.65f);
            LightningSegment(c, end, 1.2f);
            Vector2 fork = a + axis * 19f + normal * (17f * side);
            LightningSegment(a, fork, 1.25f);
            MinaTellStroke(sb, fork, fork + axis * 16f + normal * (9f * side), 1.25f, ruby);
        }
    }

    // Предупреждающий крест рывка Мины:
    // появляется сразу большим, уменьшается в ease-out по мере приближения рывка,
    // плавно закручивается и переходит в ослепительно белый цвет перед самым ударом!
    internal static void DrawMinaPalmWarning(SpriteBatch sb, Vector2 at, float progress, float scale = 1f)
    {
        float t = Math.Clamp(progress, 0f, 1f);
        float easeOut = 1f - MathF.Pow(1f - t, 2.55f);
        float whiteShift = MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.14f) / 0.86f, 0f, 1f));
        float peakWhite = MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.78f) / 0.22f, 0f, 1f));

        // Сразу крупный (350px) -> плавно сжимается в ease-out к моменту рывка (98px)
        float length = MathHelper.Lerp(350f, 98f, easeOut) * scale;
        float thickness = MathHelper.Lerp(26f, 13.5f, easeOut) * scale;
        float glowSize = MathHelper.Lerp(255f, 118f, easeOut) * scale;

        // Закручивание креста (135° с мягким подхватом к самому старту рывка)
        float spin = MathHelper.ToRadians(135f) * (0.38f * easeOut + 0.62f * t * t);

        Texture2D flare = SoftSharpDiamond, glow = SoftBloomCircle;
        Color ruby = new(255, 20, 54);
        Color pink = new(255, 118, 142);
        Color ink = new(33, 3, 17);

        Color outerCol = Color.Lerp(ruby, Color.White, whiteShift);
        Color midCol = Color.Lerp(pink, Color.White, Math.Clamp(whiteShift * 1.25f, 0f, 1f));
        Color glowCol = Color.Lerp(ruby, Color.White, whiteShift * 0.90f);

        sb.Draw(glow, at, null, Emission(glowCol, 0.52f + 0.34f * peakWhite), 0f,
            glow.Size() * 0.5f, glowSize / glow.Width, SpriteEffects.None, 0f);

        // Вторичные диагональные белые иглы, закручивающиеся и смыкающиеся к моменту рывка
        if (whiteShift > 0.12f)
        {
            float diagAlpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp((whiteShift - 0.12f) / 0.88f, 0f, 1f));
            float diagLen = length * MathHelper.Lerp(0.46f, 0.68f, peakWhite);
            float diagThick = thickness * 0.44f;
            Vector2 diagSize = new Vector2(diagLen, diagThick) / flare.Size();
            for (int d = 0; d < 2; d++)
            {
                float dAng = -spin * 0.75f + MathHelper.PiOver4 + d * MathHelper.PiOver2;
                sb.Draw(flare, at, null, Emission(outerCol, 0.76f * diagAlpha), dAng, flare.Size() * 0.5f, diagSize, SpriteEffects.None, 0f);
                sb.Draw(flare, at, null, Emission(Color.White, 0.96f * diagAlpha), dAng, flare.Size() * 0.5f,
                    diagSize * new Vector2(0.72f, 0.44f), SpriteEffects.None, 0f);
            }
        }

        // Главный закручивающийся крест
        for (int i = 0; i < 2; i++)
        {
            float angle = spin + i * MathHelper.PiOver2;
            float arm = i == 0 ? length : length * 0.88f;
            Vector2 size = new Vector2(arm, thickness) / flare.Size();
            sb.Draw(flare, at, null, Surface(ink, MathHelper.Lerp(0.92f, 0.72f, peakWhite)), angle, flare.Size() * 0.5f,
                size * new Vector2(1.04f, 1.68f), SpriteEffects.None, 0f);
            sb.Draw(flare, at, null, Emission(outerCol, 1f), angle, flare.Size() * 0.5f, size, SpriteEffects.None, 0f);
            sb.Draw(flare, at, null, Emission(midCol, 0.96f), angle, flare.Size() * 0.5f,
                size * new Vector2(0.84f, 0.58f), SpriteEffects.None, 0f);
            sb.Draw(flare, at, null, Emission(Color.White, 1f), angle, flare.Size() * 0.5f,
                size * new Vector2(MathHelper.Lerp(0.40f, 0.92f, whiteShift), MathHelper.Lerp(0.28f, 0.48f, whiteShift)), SpriteEffects.None, 0f);
        }

        // Белая фокусная вспышка прямо в сердцевине в финальный момент перед рывком
        if (peakWhite > 0.02f)
        {
            sb.Draw(glow, at, null, Emission(Color.White, 0.88f * peakWhite), 0f,
                glow.Size() * 0.5f, (66f + 44f * peakWhite) * scale / glow.Width, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // PHASE 2 OVERDRIVE: 8-SECTOR DIRECTIONAL PARRY-DASH COMPASS ON PLAYER
    // =========================================================================
    internal static void DrawMinaPhase2SectorCompass(
        SpriteBatch sb,
        Vector2 playerWorld,
        int activeSector,
        int playerHeldSector,
        bool sectorLocked,
        bool palmWarning,
        float warningProgress,
        float driveProgress,
        float opacity,
        ReadOnlySpan<string> labels)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 center = playerWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float drive = Math.Clamp(driveProgress, 0f, 1f);
        float pulse = 0.80f + 0.20f * MathF.Sin(time * (palmWarning ? 28f : (12f + 8f * drive)));
        float warnBoost = palmWarning ? (0.48f + 0.52f * Math.Clamp(warningProgress, 0f, 1f)) : (sectorLocked ? 0.35f : 0f);

        Texture2D rayTex = ElongatedNeedleRay;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 rayOrig = new(0f, rayTex.Height * 0.5f);
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color darkInk = new(16, 4, 14);
        Color idleLine = new(92, 232, 178);
        Color heldCyan = new(126, 236, 255);
        Color activeRed = new(255, 20, 56);
        Color activeGold = new(255, 198, 92);
        Color activeRose = new(255, 118, 142);
        Color activeCore = new(255, 244, 248);

        const float innerRadius = 34f;
        const float idleLineLen = 435f;
        const float activeLineLen = 590f;
        const float halfSector = MathHelper.Pi / 8f;
        float lockedExpand = sectorLocked ? MathHelper.ToRadians(8.5f) : 0f;
        float activeHalf = halfSector + lockedExpand;

        if ((uint)activeSector < 8)
        {
            float midAngle = -MathHelper.PiOver2 + activeSector * MathHelper.PiOver4;
            Vector2 midDir = midAngle.ToRotationVector2();
            Color wedgeAccent = Color.Lerp(activeRose, activeGold, Math.Max(drive * 0.55f, sectorLocked ? 0.45f : 0f));

            float glowDist = 98f + 30f * warnBoost;
            sb.Draw(bloom, center + midDir * glowDist, null,
                Emission(activeRed, (0.30f + 0.28f * warnBoost + 0.10f * drive) * pulse * opacity),
                midAngle, bloomOrig, new Vector2((195f + 85f * warnBoost) / bloom.Width, (142f + 56f * warnBoost) / bloom.Height),
                SpriteEffects.None, 0f);

            const int rayCount = 13;
            for (int r = 0; r < rayCount; r++)
            {
                float frac = (r / (float)(rayCount - 1)) * 2f - 1f;
                float flutter = MathF.Sin(time * (7.5f + (r % 3) * 2.5f + drive * 4f) + r * 1.9f);
                float a = midAngle + frac * (activeHalf * 0.88f) + flutter * 0.018f;
                Vector2 rDir = a.ToRotationVector2();

                float edgeTaper = 1f - 0.30f * MathF.Abs(frac);
                float waveLen = 0.72f + 0.28f * MathF.Sin(time * (10.5f + (r % 4) * 2.0f) + r * 2.3f);
                float rLen = (165f + 150f * warnBoost + 45f * drive) * edgeTaper * waveLen;
                float rWidth = (15f + 12f * warnBoost) * edgeTaper;
                float rAlpha = (0.44f + 0.44f * warnBoost + 0.12f * drive) * edgeTaper * pulse * opacity;

                Vector2 rStart = center + rDir * (innerRadius + 4f);
                sb.Draw(ribbon, rStart, null, Emission(activeRed, rAlpha * 0.88f),
                    a, ribOrig, new Vector2(rLen / ribbon.Width, (rWidth * 1.48f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, rStart, null, Emission(wedgeAccent, rAlpha * 0.94f),
                    a, rayOrig, new Vector2((rLen * 0.90f) / rayTex.Width, (rWidth * 0.56f) / rayTex.Height), SpriteEffects.None, 0f);
                if (r % 2 == 0)
                {
                    sb.Draw(rayTex, rStart, null, Emission(activeCore, rAlpha * 0.82f),
                        a, rayOrig, new Vector2((rLen * 0.58f) / rayTex.Width, (rWidth * 0.24f) / rayTex.Height), SpriteEffects.None, 0f);
                }
            }

            for (int c = 0; c < 3; c++)
            {
                float u = 1f - ((time * (1.85f + 0.95f * drive + 0.85f * warnBoost) + c / 3f) % 1f);
                float chevDist = MathHelper.Lerp(innerRadius + 24f, 340f + 50f * warnBoost, u);
                float chevFade = MathF.Sin(u * MathHelper.Pi) * (0.45f + 0.45f * warnBoost) * opacity;
                Vector2 chevTip = center + midDir * chevDist;
                DrawMinaRefugeChevron(sb, chevTip, -midDir, 11f + 5f * warnBoost, chevFade);
            }
        }

        int activeEdgeA = (uint)activeSector < 8 ? activeSector : -1;
        int activeEdgeB = (uint)activeSector < 8 ? ((activeSector + 1) & 7) : -1;

        for (int e = 0; e < 8; e++)
        {
            if (e == activeEdgeA || e == activeEdgeB) continue;

            float edgeAngle = -MathHelper.PiOver2 - halfSector + e * MathHelper.PiOver4;
            Vector2 dir = edgeAngle.ToRotationVector2();
            Vector2 start = center + dir * innerRadius;
            float idleDim = sectorLocked ? 0.55f : 1f;

            sb.Draw(rayTex, start, null, Surface(darkInk, 0.50f * idleDim * opacity),
                edgeAngle, rayOrig, new Vector2(idleLineLen / rayTex.Width, 3.6f / rayTex.Height), SpriteEffects.None, 0f);
            sb.Draw(rayTex, start, null, Emission(idleLine, 0.34f * idleDim * opacity),
                edgeAngle, rayOrig, new Vector2(idleLineLen / rayTex.Width, 1.8f / rayTex.Height), SpriteEffects.None, 0f);
        }

        if ((uint)activeSector < 8)
        {
            float midAngle = -MathHelper.PiOver2 + activeSector * MathHelper.PiOver4;
            float len = activeLineLen + 75f * warnBoost;
            float glowW = (19f + 12f * warnBoost) * pulse;
            float lineW = (6.4f + 3.6f * warnBoost) * pulse;
            float a = Math.Clamp((0.90f + 0.10f * warnBoost) * opacity, 0f, 1f);
            Color railCore = sectorLocked ? Color.Lerp(activeCore, activeGold, 0.35f) : activeCore;

            for (int side = -1; side <= 1; side += 2)
            {
                float edgeAngle = midAngle + side * activeHalf;
                Vector2 dir = edgeAngle.ToRotationVector2();
                Vector2 start = center + dir * innerRadius;

                sb.Draw(ribbon, start, null, Emission(activeRed, 0.58f * a),
                    edgeAngle, ribOrig, new Vector2(len / ribbon.Width, glowW / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Surface(darkInk, 0.86f * a),
                    edgeAngle, rayOrig, new Vector2(len / rayTex.Width, (lineW * 1.65f) / rayTex.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Emission(activeRed, 1.0f * a),
                    edgeAngle, rayOrig, new Vector2(len / rayTex.Width, lineW / rayTex.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Emission(railCore, 0.98f * a),
                    edgeAngle, rayOrig, new Vector2((len * 0.84f) / rayTex.Width, (lineW * 0.38f) / rayTex.Height), SpriteEffects.None, 0f);

                float railBeat = (time * (2.6f + drive * 1.4f) + (side > 0 ? 0.37f : 0f)) % 1f;
                Vector2 sparkPos = start + dir * (railBeat * len * 0.78f);
                float sparkFade = MathF.Sin(railBeat * MathHelper.Pi) * a;
                sb.Draw(diamond, sparkPos, null, Emission(railCore, sparkFade),
                    edgeAngle, diamOrig, new Vector2(46f / diamond.Width, 7.5f / diamond.Height), SpriteEffects.None, 0f);

                sb.Draw(bloom, start, null, Emission(sectorLocked ? activeGold : activeRed, 0.78f * a),
                    0f, bloomOrig, (24f + 12f * warnBoost) / bloom.Width, SpriteEffects.None, 0f);
            }
        }

        float ringDiam = innerRadius * 2f / 0.84f;
        sb.Draw(shock, center, null, Surface(darkInk, 0.72f * opacity),
            0f, shock.Size() * 0.5f, (ringDiam * 1.04f) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, center, null, Emission(idleLine, 0.52f * opacity),
            0f, shock.Size() * 0.5f, ringDiam / shock.Width, SpriteEffects.None, 0f);

        if ((uint)activeSector < 8)
        {
            float midAngle = -MathHelper.PiOver2 + activeSector * MathHelper.PiOver4;
            float startA = midAngle - activeHalf;
            float spanA = activeHalf * 2f;
            const int arcSegs = 10;
            Vector2 prev = center + startA.ToRotationVector2() * innerRadius;
            for (int s = 1; s <= arcSegs; s++)
            {
                float a = startA + (s / (float)arcSegs) * spanA;
                Vector2 cur = center + a.ToRotationVector2() * innerRadius;
                MinaTellStroke(sb, prev, cur, 5.4f + 2.4f * warnBoost, Surface(darkInk, 0.88f * opacity));
                MinaTellStroke(sb, prev, cur, 3.0f + 1.5f * warnBoost, Emission(activeRed, opacity));
                MinaTellStroke(sb, prev, cur, 1.4f + 0.6f * warnBoost, Emission(sectorLocked ? activeGold : activeCore, opacity));
                prev = cur;
            }
        }

        if ((uint)playerHeldSector < 8)
        {
            bool matched = playerHeldSector == activeSector;
            float heldMid = -MathHelper.PiOver2 + playerHeldSector * MathHelper.PiOver4;
            Vector2 pinPos = center + heldMid.ToRotationVector2() * (innerRadius + 8f);
            Color pinCol = matched ? activeGold : heldCyan;
            sb.Draw(bloom, pinPos, null, Emission(pinCol, (matched ? 0.82f : 0.48f) * opacity),
                0f, bloomOrig, (matched ? 26f : 18f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, pinPos, null, Emission(matched ? activeCore : pinCol, 0.95f * opacity),
                heldMid, diamOrig, new Vector2((matched ? 18f : 13f) / diamond.Width, (matched ? 7.5f : 5.5f) / diamond.Height),
                SpriteEffects.None, 0f);
        }

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        int labelCount = Math.Min(8, labels.Length);
        for (int i = 0; i < labelCount; i++)
        {
            string text = labels[i];
            bool isActive = i == activeSector;
            bool isHeld = i == playerHeldSector;
            bool isDiagonal = (i & 1) == 1;

            float midAngle = -MathHelper.PiOver2 + i * MathHelper.PiOver4;
            float dist = isDiagonal ? 198f : 178f;
            Vector2 pos = center + midAngle.ToRotationVector2() * dist;

            Vector2 textSize = font.MeasureString(text);
            Vector2 textOrigin = textSize * 0.5f;
            float scale = isActive ? (0.98f + 0.14f * warnBoost) : (isHeld ? 0.82f : 0.74f);

            if (isActive)
            {
                sb.Draw(bloom, pos, null, Emission(activeRed, (0.38f + 0.30f * warnBoost) * pulse * opacity),
                    0f, bloomOrig, new Vector2((textSize.X * scale + 54f) / bloom.Width, (textSize.Y * scale + 26f) / bloom.Height),
                    SpriteEffects.None, 0f);

                if (palmWarning || sectorLocked)
                {
                    float lockP = palmWarning ? warningProgress : 1f;
                    float halfW = textSize.X * scale * 0.5f + MathHelper.Lerp(26f, 10f, lockP);
                    float bH = textSize.Y * scale * 0.45f;
                    Color brCol = Emission(Color.Lerp(activeRed, activeGold, lockP), opacity);
                    MinaTellStroke(sb, pos + new Vector2(-halfW, -bH), pos + new Vector2(-halfW, bH), 2.8f, brCol);
                    MinaTellStroke(sb, pos + new Vector2(halfW, -bH), pos + new Vector2(halfW, bH), 2.8f, brCol);
                }
            }

            Color shadow = Color.Black * ((isActive ? 0.94f : 0.68f) * opacity);
            Color fg = isActive
                ? Color.Lerp(isHeld || sectorLocked ? activeGold : activeRose, Color.White, 0.55f + 0.35f * warnBoost) * opacity
                : (isHeld ? Color.Lerp(heldCyan, Color.White, 0.4f) * (0.78f * opacity) : Color.Lerp(idleLine, Color.White, 0.48f) * (0.52f * opacity));

            sb.DrawString(font, text, pos + new Vector2(-1.6f, 0f), shadow, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, pos + new Vector2(1.6f, 0f), shadow, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, pos + new Vector2(0f, -1.6f), shadow, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, pos + new Vector2(0f, 1.6f), shadow, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, pos, fg, 0f, textOrigin, scale, SpriteEffects.None, 0f);
        }
    }

    private static readonly (float NormX, float NormY, float Size, float Delay)[] BlackSphereWarningStars =
    [
        (0.14f, 0.22f, 148f, 0.00f),
        (0.86f, 0.24f, 156f, 0.04f),
        (0.20f, 0.78f, 142f, 0.08f),
        (0.82f, 0.76f, 150f, 0.02f),
        (0.50f, 0.14f, 164f, 0.06f),
        (0.10f, 0.50f, 134f, 0.10f),
        (0.90f, 0.52f, 138f, 0.05f),
        (0.34f, 0.28f, 126f, 0.12f),
        (0.67f, 0.70f, 130f, 0.09f)
    ];

    // Красные звёзды предупреждения в Тёмной сфере:
    // горят ярко-красным во время заряда и вспыхивают ослепительным БЕЛЫМ в последний момент,
    // когда Мина уже начинает рывок!
    internal static void DrawMinaBlackSphereCrossFlareStars(
        SpriteBatch sb,
        Vector2 bossWorld,
        Vector2 playerWorld,
        Vector2 viewportOrigin,
        Vector2 viewportSize,
        Matrix worldToOutput,
        float progress,
        float opacity = 1f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float t = Math.Clamp(progress, 0f, 1f);
        float imminent = MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.65f) / 0.35f, 0f, 1f));
        // Вспышка в чистый белый в последние ~4 тика до старта и на самом запуске рывка (t == 1f)
        float whiteFlash = MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.82f) / 0.18f, 0f, 1f));
        float launchPop = t >= 0.96f ? 1f : whiteFlash * whiteFlash;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = SoftBloomCircle;

        Color darkInk = new(28, 2, 12);
        Color vividRed = new(255, 16, 48);
        Color hotCore = new(255, 232, 238);

        Color starGlowCol = Color.Lerp(vividRed, Color.White, whiteFlash);
        Color starCoreCol = Color.Lerp(hotCore, Color.White, whiteFlash);
        Color starDarkCol = Color.Lerp(darkInk, new Color(90, 96, 120), launchPop * 0.55f);

        for (int i = 0; i < BlackSphereWarningStars.Length; i++)
        {
            var s = BlackSphereWarningStars[i];
            float localT = Math.Clamp((t - s.Delay) / Math.Max(0.25f, 1f - s.Delay), 0f, 1f);
            if (localT <= 0.005f) continue;

            float onsetPop = MathHelper.SmoothStep(0f, 1f, Math.Clamp(localT / 0.16f, 0f, 1f));
            float flicker = 0.84f + 0.16f * MathF.Sin(time * 28f + i * 1.9f);
            float starAlpha = Math.Clamp(onsetPop * (0.82f + 0.18f * imminent + 0.18f * launchPop) * flicker * opacity, 0f, 1f);
            float starLen = s.Size * (0.76f + 0.42f * onsetPop + 0.32f * imminent + 0.36f * launchPop);
            float starThick = (9.5f + 4.5f * imminent + 5.5f * launchPop) * (0.85f + 0.15f * onsetPop);

            Vector2 pos = viewportOrigin + new Vector2(s.NormX * viewportSize.X, s.NormY * viewportSize.Y);

            sb.Draw(bloom, pos, null, Emission(starGlowCol, (0.38f + 0.44f * launchPop) * starAlpha),
                0f, bloom.Size() * 0.5f, (starLen * (0.92f + 0.25f * launchPop)) / bloom.Width, SpriteEffects.None, 0f);

            DrawSharpCrossFlare(
                screenPos: pos,
                forwardRotation: 0f,
                progress: 0.15f,
                maxLengthPx: starLen,
                maxThicknessPx: starThick,
                darkColor: starDarkCol,
                glowColor: starGlowCol,
                coreColor: starCoreCol,
                opacity: starAlpha,
                crossRatio: 0.90f
            );

            // Диагональная чисто-белая вспышка на каждой звезде в момент старта рывка!
            if (whiteFlash > 0.15f)
            {
                DrawSharpCrossFlare(
                    screenPos: pos,
                    forwardRotation: MathHelper.PiOver4,
                    progress: 0.15f,
                    maxLengthPx: starLen * (0.58f + 0.24f * launchPop),
                    maxThicknessPx: starThick * 0.56f,
                    darkColor: starDarkCol,
                    glowColor: Color.White,
                    coreColor: Color.White,
                    opacity: starAlpha * whiteFlash,
                    crossRatio: 0.94f
                );
            }
        }

        Vector2 bossOut = Vector2.Transform(bossWorld - Main.screenPosition, worldToOutput);
        Vector2 center = viewportOrigin + viewportSize * 0.5f;
        Vector2 half = viewportSize * 0.5f;
        Vector2 relBoss = bossOut - center;
        if (MathF.Abs(relBoss.X) > half.X - 36f || MathF.Abs(relBoss.Y) > half.Y - 36f)
        {
            Vector2 inset = Vector2.Max(Vector2.One, half - new Vector2(44f));
            float scale = Math.Max(MathF.Abs(relBoss.X) / inset.X, MathF.Abs(relBoss.Y) / inset.Y);
            bossOut = center + relBoss / scale;
        }

        float onsetBoss = MathF.Pow(1f - t, 6f);
        float bossStarLen = 195f + 55f * onsetBoss + 48f * imminent + 64f * launchPop;
        float bossStarThick = 13f + 5f * imminent + 6f * launchPop;
        float bossAlpha = Math.Clamp((0.90f + 0.10f * imminent + 0.10f * launchPop) * opacity, 0f, 1f);

        sb.Draw(bloom, bossOut, null, Emission(starGlowCol, (0.50f + 0.45f * launchPop) * bossAlpha),
            0f, bloom.Size() * 0.5f, (bossStarLen * (0.85f + 0.22f * launchPop)) / bloom.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: bossOut,
            forwardRotation: 0f,
            progress: 0.15f,
            maxLengthPx: bossStarLen,
            maxThicknessPx: bossStarThick,
            darkColor: starDarkCol,
            glowColor: starGlowCol,
            coreColor: Color.White,
            opacity: bossAlpha,
            crossRatio: 0.92f
        );

        if (imminent > 0.05f)
        {
            DrawSharpCrossFlare(
                screenPos: bossOut,
                forwardRotation: MathHelper.PiOver4,
                progress: 0.16f,
                maxLengthPx: bossStarLen * (0.58f * imminent + 0.24f * launchPop),
                maxThicknessPx: bossStarThick * (0.55f + 0.18f * launchPop),
                darkColor: starDarkCol,
                glowColor: starGlowCol,
                coreColor: Color.White,
                opacity: bossAlpha * Math.Max(imminent, whiteFlash),
                crossRatio: 0.95f
            );
        }
    }

    internal static void DrawMinaDashTell(SpriteBatch sb, Vector2 at, Vector2 axis, bool palm)
    {
        Color ink = Surface(new Color(16, 9, 24), 0.74f);
        if (palm)
        {
            Color gold = Surface(new Color(255, 226, 163), 0.85f);
            Texture2D diamond = SoftSharpDiamond;
            Vector2 origin = diamond.Size() * 0.5f;
            float angle = axis.ToRotation();
            sb.Draw(diamond, at, null, ink, angle, origin, new Vector2(11f, 8f) / diamond.Size(), SpriteEffects.None, 0f);
            sb.Draw(diamond, at, null, gold, angle, origin, new Vector2(8f, 5f) / diamond.Size(), SpriteEffects.None, 0f);
        }
        else
        {
            Color lilac = Surface(new Color(202, 168, 235), 0.72f);
            MinaTellStroke(sb, at - axis * 5f, at - axis * 2f, 2.8f, ink);
            MinaTellStroke(sb, at + axis * 2f, at + axis * 5f, 2.8f, ink);
            MinaTellStroke(sb, at - axis * 5f, at - axis * 2f, 1.2f, lilac);
            MinaTellStroke(sb, at + axis * 2f, at + axis * 5f, 1.2f, lilac);
        }
    }

    private static readonly Vector4[][] MinaRefugeMarks =
    {
        new Vector4[] { new(-6, 4, 0, -7), new(0, -7, 6, 4), new(6, 4, -6, 4), new(0, 1, 0, 8) },
        new Vector4[] { new(0, -8, 0, 7), new(-6, -5, -3, 0), new(-3, 0, 3, 0), new(3, 0, 6, -5) },
        new Vector4[] { new(-6, 1, 0, -5), new(0, -5, 6, 1), new(6, 1, 0, 6), new(0, 6, -6, 1), new(0, -1, 0, 3) },
        new Vector4[] { new(5, -6, -2, -6), new(-2, -6, -6, 0), new(-6, 0, -2, 6), new(-2, 6, 5, 6), new(-2, 0, 5, 0) },
        new Vector4[] { new(-5, -6, 5, -6), new(-5, 6, 5, 6), new(-5, -6, 4, 6), new(5, -6, -4, 6) },
        new Vector4[] { new(-5, -7, -5, 7), new(-5, -1, 5, -7), new(-5, 3, 5, -3), new(5, -7, 5, 4) },
        new Vector4[] { new(-6, -2, 0, -7), new(0, -7, 6, -2), new(-6, 4, 0, -1), new(0, -1, 6, 4), new(0, 2, 0, 8) },
        new Vector4[] { new(-6, -6, 6, 6), new(6, -6, -6, 6), new(0, -8, 0, 8), new(-4, 0, 4, 0) }
    };

    internal static void DrawMinaRefugeGlyphs(SpriteBatch sb, Vector2 center, float radius, int age, float presence)
    {
        const float glyphScale = 2.25f;
        for (int i = 0; i < MinaRefugeMarks.Length; i++)
        {
            float phase = ((age + i * 47) % 128) / 128f;
            float glow = MathF.Max(0f, MathF.Sin(MathHelper.Pi * Math.Clamp((phase - 0.10f) / 0.80f, 0f, 1f)));
            float alpha = glow * glow * presence;
            if (alpha < 0.025f) continue;

            float angle = 0.19f + i * MathHelper.TwoPi / MinaRefugeMarks.Length + age * 0.0036f;
            float distance = radius * 1.65f + 9f * MathF.Sin(i * 2.4f + age * 0.021f);
            Vector2 point = center + angle.ToRotationVector2() * distance;
            Vector2 axis = (0.24f * MathF.Sin(angle)).ToRotationVector2();
            Vector2 vertical = new(-axis.Y, axis.X);
            Color chalk = Surface(Color.White, 0.86f * alpha);
            foreach (Vector4 stroke in MinaRefugeMarks[i])
            {
                Vector2 a = point + (axis * stroke.X + vertical * stroke.Y) * glyphScale;
                Vector2 b = point + (axis * stroke.Z + vertical * stroke.W) * glyphScale;
                MinaTellStroke(sb, a, b, 2.65f, chalk);
            }
        }
    }

    internal static void DrawMinaRefugeRim(SpriteBatch sb, Vector2 center, float radius, float urgency, float presence)
    {
        if (presence <= 0.01f) return;
        float width = MathHelper.Lerp(1.35f, 2.25f, urgency);
        Color ink = Surface(new Color(18, 8, 20), presence * MathHelper.Lerp(0.65f, 0.98f, urgency));
        Color chalk = Surface(Color.White, presence * MathHelper.Lerp(0.72f, 1f, urgency));
        const int segments = 112;
        Vector2 previous = center + new Vector2(radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = center + (i * MathHelper.TwoPi / segments).ToRotationVector2() * radius;
            Vector2 overlap = (next - previous).SafeNormalize(Vector2.UnitX) * 0.5f;
            MinaTellStroke(sb, previous - overlap, next + overlap, width + 2.8f, ink);
            previous = next;
        }
        previous = center + new Vector2(radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = center + (i * MathHelper.TwoPi / segments).ToRotationVector2() * radius;
            Vector2 overlap = (next - previous).SafeNormalize(Vector2.UnitX) * 0.5f;
            MinaTellStroke(sb, previous - overlap, next + overlap, width, chalk);
            previous = next;
        }

        for (int i = 0; i < 8; i++)
        {
            Vector2 outward = ((i + 0.5f) * MathHelper.PiOver4).ToRotationVector2();
            Vector2 tip = center + outward * (radius + 5f);
            DrawMinaRefugeChevron(sb, tip, -outward, 6f + 3f * urgency, presence * (0.48f + 0.40f * urgency));
        }
    }

    internal static void DrawMinaRefugeChevron(SpriteBatch sb, Vector2 tip, Vector2 direction, float length, float alpha)
    {
        Color outline = Surface(new Color(18, 8, 20), 0.94f * alpha);
        Color white = Surface(Color.White, alpha);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 tail = tip - direction.RotatedBy(0.53f * i) * length;
            MinaTellStroke(sb, tail, tip, 4.4f, outline);
            MinaTellStroke(sb, tail, tip, 1.8f, white);
        }
    }
}
