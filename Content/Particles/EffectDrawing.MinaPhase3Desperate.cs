#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    /// <summary>
    /// Фирменная сапфирово-лазурно-белая палитра рывков и PalmHit-взрывов игрока в Акте 1 Desperate
    /// (передаётся напрямую в `DrawMinaDashLaunchPortal` и зеркальный `DrawDesperateAzureThroughPierceEruption`).
    /// </summary>
    public static MinaBossPalette DesperateAzurePalette { get; } = new(
        ObsidianVoid: new Color(6, 16, 48),
        DeepViolet: new Color(12, 52, 158),
        ArcaneViolet: new Color(24, 152, 255),
        AmuletRuby: new Color(16, 112, 255),
        AmuletGold: new Color(92, 228, 255),
        EyeAmber: new Color(168, 242, 255),
        HotCore: new Color(245, 252, 255)
    );

    public readonly record struct DesperateAct1BgSnapshot(
        Vector2 ArenaCenterWorld,
        float HalfWidthWorld,
        float HalfHeightWorld,
        Vector2 PlayerWorld,
        Vector2 MinaWorld,
        float GlyphRevealRatio,   // 0..1: проявляет лазурные глифы по мере 5 атак игрока!
        int GlyphCharOffset,      // Перещёлкивает символы всех проявленных глифов на каждой атаке игрока
        float AzureGlyphFlash     // 0..1 вспышка лазурных глифов при каждой атаке игрока!
    );

    public readonly record struct DesperateAct1CompassSnapshot(
        bool Visible,
        Vector2 PlayerWorld,
        int TargetSector,         // 0..7 живой сектор, где прямо сейчас находится Мина (подсвечивается сапфировым!)
        int PlayerHeldSector,     // 0..7 текущее зажатое WASD игрока
        float DashReady01,        // 0..1 готовность следующего рывка игрока
        float Alpha,
        int HitsCompleted,
        int HitsTarget,
        float HitPop01,
        Vector2 ArenaCenterWorld,
        float HalfWidthWorld,
        float HalfHeightWorld
    );

    public readonly record struct DesperatePlayerSlashSnapshot(
        Vector2 StartWorld,
        Vector2 EndWorld,
        Vector2 ImpactWorld,
        bool ConnectedHit,
        float Age01               // 0 = свежий рывок игрока, 1 = растворился
    );

    public readonly record struct DesperateLaunchPortalSnapshot(
        Vector2 OriginWorld,
        float DashAngle,
        float Progress01,
        float Seed
    );

    public readonly record struct DesperatePierceEruptionSnapshot(
        Vector2 ExitWorldPos,
        Vector2 DashHitOriginWorld,
        float ExitAngle,
        int AgeTicks,
        int ImpactChargeTicks,
        int MaxLifeTicks,
        float Seed
    );

    // =========================================================================
    // 1. OVER-HUD БАННЕР ("THE GODS ARE WATCHING" / "GET READY" / БЕЛАЯ ЗАЛИВКА)
    // =========================================================================
    public static void DrawPhase3DesperateOverHudBanner(
        SpriteBatch sb,
        float whiteAlpha,
        string? titleText,
        float textAlpha,
        float tremorAmount = 0.65f,
        bool darkTheme = false)
    {
        if (Main.dedServ)
            return;

        float wa = Math.Clamp(whiteAlpha, 0f, 1f);
        float ta = Math.Clamp(textAlpha, 0f, 1f);
        if (wa <= 0.005f && ta <= 0.005f)
            return;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw <= 0 || sh <= 0)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float time = Main.GlobalTimeWrappedHourly;

        if (wa > 0.005f)
            sb.Draw(pixel, new Rectangle(0, 0, sw, sh), (darkTheme ? Color.Black : Color.White) * wa);

        if (ta > 0.01f && !string.IsNullOrEmpty(titleText))
        {
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            Vector2 rawSize = font.MeasureString(titleText);
            float scale = Math.Clamp((sw * 0.68f) / Math.Max(1f, rawSize.X), 0.72f, 1.55f);
            Vector2 center = new(sw * 0.5f, sh * 0.5f);
            Color ink = darkTheme ? Color.White : new Color(8, 12, 22);
            Color sapphAccent = darkTheme ? new Color(255, 28, 62) : new Color(18, 92, 214);

            float step = MathF.Floor(time * 42f);
            float jx = (Hash01(step * 11.3f + 2.1f) * 2f - 1f) * tremorAmount * 1.4f;
            float jy = (Hash01(step * 17.9f + 6.7f) * 2f - 1f) * tremorAmount * 1.4f;
            Vector2 textPos = center + new Vector2(jx, jy);
            Vector2 origin = rawSize * 0.5f;

            sb.DrawString(font, titleText, textPos + new Vector2(2.2f, 0f), sapphAccent * (0.28f * ta), 0f, origin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, titleText, textPos + new Vector2(-2.2f, 0f), new Color(180, 18, 48) * (0.18f * ta), 0f, origin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, titleText, textPos, ink * ta, 0f, origin, scale, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 2. КРИСТАЛЬНО-БЕЛЫЙ ФОН АКТА 1 + ПРОЯВЛЯЮЩИЕСЯ ЛАЗУРНЫЕ ГЛИФЫ
    // =========================================================================
    public static void DrawPhase3DesperateAct1Background(
        SpriteBatch sb,
        float opacity,
        in DesperateAct1BgSnapshot bg,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        EnsurePhase3VoidGlyphField();
        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White * op);

        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        float azureFlash = Math.Clamp(bg.AzureGlyphFlash, 0f, 1f);

        if (azureFlash > 0.02f)
        {
            float maxDim = Math.Max(viewportWidth, viewportHeight);
            sb.Draw(bloom, vpCenter, null, Surface(new Color(172, 224, 255), 0.24f * azureFlash * op),
                0f, bloomOrig, (maxDim * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        }

        float reveal = Math.Clamp(bg.GlyphRevealRatio, 0f, 1f);
        if (reveal <= 0.005f)
            return;

        var glyphs = _p3VoidGlyphs!;
        int libCount = AbyssGlyphs.Length;
        int charOffset = bg.GlyphCharOffset;

        Vector2 playerNorm = new(
            Math.Clamp((bg.PlayerWorld.X - bg.ArenaCenterWorld.X) / Math.Max(1f, bg.HalfWidthWorld), -1f, 1f),
            Math.Clamp((bg.PlayerWorld.Y - bg.ArenaCenterWorld.Y) / Math.Max(1f, bg.HalfHeightWorld), -1f, 1f)
        );
        Vector2 minaNorm = new(
            Math.Clamp((bg.MinaWorld.X - bg.ArenaCenterWorld.X) / Math.Max(1f, bg.HalfWidthWorld), -1f, 1f),
            Math.Clamp((bg.MinaWorld.Y - bg.ArenaCenterWorld.Y) / Math.Max(1f, bg.HalfHeightWorld), -1f, 1f)
        );
        Vector2 combinedParallax = playerNorm * 0.65f + minaNorm * 0.35f;

        Color deepSapphire = new(10, 48, 138);
        Color electricAzure = new(14, 152, 255);
        Color brightCyan = new(78, 214, 255);

        for (int i = 0; i < glyphs.Length; i++)
        {
            float unlockThreshold = Hash01(i * 19.73f + 4.11f);
            float localReveal = MathHelper.SmoothStep(0f, 1f, Math.Clamp((reveal - unlockThreshold * 0.86f) / 0.14f, 0f, 1f));
            if (localReveal <= 0.015f)
                continue;

            ref readonly Phase3VoidGlyphNode g = ref glyphs[i];
            float z = g.DepthZ;
            float invZ = 1f / Math.Max(0.45f, z);
            float nearness = Math.Clamp(1f - (z - 0.85f) / 10.65f, 0f, 1f);
            float perspPower = MathF.Pow(invZ, 0.90f);

            Vector2 drift = new(
                MathF.Sin(time * (0.18f + 0.18f * nearness) + g.Phase) * (24f * invZ),
                MathF.Cos(time * (0.15f + 0.15f * nearness) + g.Phase * 1.3f) * (18f * invZ)
            );
            Vector2 parallax = -combinedParallax * (68f * invZ);
            Vector2 sc = vpCenter + new Vector2(g.NormPos.X * vpCenter.X, g.NormPos.Y * vpCenter.Y) + drift + parallax;

            if (sc.X < -150f || sc.X > vpSize.X + 150f || sc.Y < -150f || sc.Y > vpSize.Y + 150f)
                continue;

            int glyphIdx = ((g.BaseGlyph + charOffset * g.OffsetStride) % libCount + libCount) % libCount;
            float twinkle = 0.74f + 0.26f * MathF.Sin(time * (0.90f + 0.70f * nearness) + g.Phase);
            float baseA = MathHelper.Lerp(0.16f, 0.72f, MathF.Pow(perspPower, 0.88f));
            float a = Math.Clamp((baseA * twinkle + azureFlash * (0.28f + 0.36f * perspPower)) * localReveal * op, 0f, 0.95f);
            if (a <= 0.015f)
                continue;

            Color col = Color.Lerp(deepSapphire, electricAzure, nearness * 0.78f + azureFlash * 0.45f);
            if (azureFlash > 0.10f)
                col = Color.Lerp(col, brightCyan, azureFlash * 0.45f * nearness);

            float scaleKick = 1f + 0.16f * azureFlash;
            float gScale = Math.Clamp(3.65f * g.SizeScale * invZ * scaleKick, 0.36f, 5.2f);
            float rot = g.RotOffset + time * g.RotSpeed;
            float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
            float strokeW = Math.Clamp(2.15f * invZ * (1f + 0.32f * azureFlash), 0.82f, 3.8f);

            if (azureFlash > 0.08f || z < 2.8f)
            {
                float haloA = (z < 2.8f ? 0.10f : 0.03f) + 0.22f * azureFlash;
                sb.Draw(bloom, sc, null, Surface(brightCyan, haloA * a),
                    0f, bloomOrig, (20f * gScale * (1f + 0.35f * azureFlash)) / bloom.Width, SpriteEffects.None, 0f);
            }

            DrawDesperateWhiteBgGlyphStrokes(sb, sc, glyphIdx, gScale, cRot, sRot, strokeW, col, a, azureFlash);
        }
    }

    private static void DrawDesperateWhiteBgGlyphStrokes(
        SpriteBatch sb,
        Vector2 center,
        int glyphIndex,
        float scale,
        float cosR,
        float sinR,
        float strokeWidth,
        Color color,
        float alpha,
        float azureFlash)
    {
        Vector4[] strokes = AbyssGlyphs[glyphIndex];
        Color mainInk = Surface(color, alpha);
        Color flashRim = Surface(new Color(42, 198, 255), alpha * 0.55f * azureFlash);

        for (int s = 0; s < strokes.Length; s++)
        {
            Vector4 st = strokes[s];
            Vector2 a = center + new Vector2((st.X * cosR - st.Y * sinR) * scale, (st.X * sinR + st.Y * cosR) * scale);
            Vector2 b = center + new Vector2((st.Z * cosR - st.W * sinR) * scale, (st.Z * sinR + st.W * cosR) * scale);
            if (azureFlash > 0.12f)
                MinaTellStroke(sb, a, b, strokeWidth * 2.1f, flashRim);
            MinaTellStroke(sb, a, b, strokeWidth, mainInk);
        }
    }

    // =========================================================================
    // 3. WORLD-SPACE 1-В-1 МИНА VFX ДЛЯ ИГРОКА (ПОРТАЛ ЗАПУСКА + PALMHIT ERUPTION!)
    //    Рисуется в `MinaScenePass.DrawColoredOverWorld` с точным `targetTransform`!
    // =========================================================================
    public static void DrawPhase3DesperateWorldVfx(
        SpriteBatch sb,
        Matrix targetTransform,
        ReadOnlySpan<DesperateLaunchPortalSnapshot> portals,
        ReadOnlySpan<DesperatePierceEruptionSnapshot> eruptions)
    {
        if (Main.dedServ)
            return;

        // 1. 1-в-1 порталы запуска рывка Мины для КАЖДОГО рывка игрока (и при попадании, и при промахе!)
        for (int i = 0; i < portals.Length; i++)
        {
            ref readonly DesperateLaunchPortalSnapshot p = ref portals[i];
            if (p.Progress01 < 0f || p.Progress01 >= 1f)
                continue;

            // Оригинальный DrawMinaDashLaunchPortal в сапфирово-лазурно-белой палитре:
            // AbyssWindow, AccretionVortex, 2x SapphireRays, 3D Gyroscope, 2.5D Pentagram, RunicArc,
            // 16 лучей отдачи назад, 4 каскадных 2.5D shockwave назад, CrimsonLightning + 3 UltraHDLightning из спины!
            DrawMinaDashLaunchPortal(
                sb: sb,
                worldOrigin: p.OriginWorld,
                dashAngle: p.DashAngle,
                progress: p.Progress01,
                seed: p.Seed,
                isSuddenStrike: true,
                transformMatrix: targetTransform,
                palette: DesperateAzurePalette
            );

            // Дополнительный высококонтрастный чернильно-сапфировый контур молний из спины игрока для кристально-белого фона!
            DrawDesperateWhiteContrastLaunchRecoil(sb, p.OriginWorld, p.DashAngle, p.Progress01, p.Seed);
        }

        // 2. 1-в-1 ПОЛНЫЙ НАБОР `palmHit` / `ThroughPierceEruption` ПРИ ПОПАДАНИИ ИГРОКА ПО МИНЕ!
        //    (DrawPalmFracture + DrawMinaDashHitRays + 8-тиковая DrawCompression + DrawMinaThroughPierceEruption:
        //    вспышка, лазеры GodRayPillar + AlchemicalBeam, 17 лезвий, молнии из спины, 8 shockwave-колец!)
        for (int i = 0; i < eruptions.Length; i++)
        {
            ref readonly DesperatePierceEruptionSnapshot e = ref eruptions[i];
            if (e.AgeTicks < 0 || e.AgeTicks >= e.MaxLifeTicks)
                continue;

            float totalProgress = Math.Clamp(e.AgeTicks / (float)Math.Max(1, e.MaxLifeTicks), 0f, 1f);

            DrawDesperateAzurePalmFracture(sb, e.ExitWorldPos, e.ExitAngle, e.AgeTicks, totalProgress);

            if (e.AgeTicks < MinaDashHitRayTicks)
                DrawDesperateAzureDashHitRays(sb, e.DashHitOriginWorld, e.ExitAngle, e.AgeTicks);

            if (e.AgeTicks < e.ImpactChargeTicks)
            {
                DrawDesperateAzureCompression(sb, e.ExitWorldPos, e.ExitAngle, e.AgeTicks, e.ImpactChargeTicks);
                continue;
            }

            float eruptionProgress = Math.Clamp((e.AgeTicks - e.ImpactChargeTicks) / (float)Math.Max(1, e.MaxLifeTicks - e.ImpactChargeTicks), 0f, 1f);
            DrawDesperateAzureThroughPierceEruption(sb, e.ExitWorldPos, e.ExitAngle, eruptionProgress, e.Seed, targetTransform);
        }
    }

    private static void DrawDesperateWhiteContrastLaunchRecoil(
        SpriteBatch sb,
        Vector2 worldOrigin,
        float dashAngle,
        float progress,
        float seed)
    {
        float fade = MathF.Pow(1f - progress, 1.25f);
        if (fade <= 0.02f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldOrigin - Main.screenPosition;
        float backAngle = dashAngle + MathHelper.Pi;
        float recoilEase = 1f - MathF.Pow(1f - progress, 2.5f);

        Color deepInk = new(6, 18, 56);
        Color royalBlue = new(16, 102, 250);
        Color iceWhite = new(240, 252, 255);

        Texture2D needle = ElongatedNeedleRay;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);

        // 10 контрастных сапфировых лучей отдачи позади спины игрока (читаются как лезвия на чистом белом!)
        for (int r = 0; r < 10; r++)
        {
            float frac = (r / 9f) * 2f - 1f;
            float hLen = Hash01(seed + r * 17.3f);
            float rayAng = backAngle + frac * 0.56f;
            float len = 340f * (1f - MathF.Abs(frac) * 0.34f) * (0.72f + 0.36f * hLen) * MathHelper.Lerp(0.45f, 1f, recoilEase);
            float thick = MathHelper.Lerp(17f, 6f, MathF.Abs(frac)) * fade;
            Vector2 root = screenCenter + rayAng.ToRotationVector2() * (6f + 68f * recoilEase * (0.5f + 0.5f * hLen));

            sb.Draw(needle, root, null, Surface(deepInk, 0.72f * fade),
                rayAng, needleOrig, new Vector2((len * 1.03f) / needle.Width, (thick * 1.38f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root, null, Surface(royalBlue, 0.90f * fade),
                rayAng, needleOrig, new Vector2(len / needle.Width, thick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root, null, Surface(iceWhite, 0.85f * fade),
                rayAng, needleOrig, new Vector2((len * 0.65f) / needle.Width, (thick * 0.30f) / needle.Height), SpriteEffects.None, 0f);
        }

        // 3 мощные молнии, вырывающиеся прямо из спины игрока на белом фоне!
        float boltTick = MathF.Floor(time * 28f);
        for (int b = -1; b <= 1; b++)
        {
            float bLen = MathHelper.Lerp(85f, 340f, recoilEase);
            Vector2 bEnd = screenCenter + (backAngle + b * 0.38f).ToRotationVector2() * bLen;
            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: screenCenter,
                endScreenPos: bEnd,
                seed: boltTick * 4.7f + seed + b * 21.1f,
                thicknessPx: b == 0 ? 5.0f : 3.4f,
                maxDisplacementPx: 28f,
                opacity: 0.96f * fade,
                darkShadowColor: deepInk,
                primaryGlowColor: royalBlue,
                coreColor: iceWhite,
                spawnBranches: true
            );
        }
    }

    private static void DrawDesperateAzurePalmFracture(SpriteBatch sb, Vector2 exitWorld, float angle, int age, float progress)
    {
        Vector2 center = exitWorld - Main.screenPosition;
        Vector2 axis = angle.ToRotationVector2();
        Vector2 normal = new(-axis.Y, axis.X);
        float fade = 1f - progress;
        float open = Math.Clamp(age / 5f, 0f, 1f);

        Color ink = Surface(new Color(8, 22, 62), 0.92f * fade);
        Color azure = Surface(new Color(22, 152, 255), 0.96f * fade);
        Color ice = Surface(new Color(224, 248, 255), 0.96f * fade);

        Texture2D diamond = SoftSharpDiamond;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        for (int i = -2; i <= 2; i++)
        {
            Vector2 root = center + normal * (i * 3.2f);
            Vector2 finger = center + axis * (30f - i * i * 3.5f) + normal * (i * 8.5f);
            Vector2 seg = finger - root;
            float segLen = seg.Length();
            if (segLen > 1f)
            {
                float segRot = seg.ToRotation();
                Vector2 mid = (root + finger) * 0.5f;
                sb.Draw(diamond, mid, null, ink, segRot, diamOrig,
                    new Vector2(segLen / diamond.Width, 6.4f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, mid, null, azure, segRot, diamOrig,
                    new Vector2(segLen / diamond.Width, 4.2f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, mid, null, ice, segRot, diamOrig,
                    new Vector2((segLen * 0.86f) / diamond.Width, 1.9f / diamond.Height), SpriteEffects.None, 0f);
            }

            Vector2 prev = finger;
            for (int j = 1; j <= 6; j++)
            {
                Vector2 next = finger + axis.RotatedBy(i * 0.46f) * (open * j * 22f)
                    + normal * (MathF.Sin(i * 17f + j * 9f) * 11f * open);
                MinaTellStroke(sb, prev, next, 4.4f - j * 0.42f, ink);
                MinaTellStroke(sb, prev, next, 2.8f - j * 0.34f, azure);
                if (j == 3)
                    MinaTellStroke(sb, next, next + (next - prev).RotatedBy(0.8f) * 1.6f, 1.4f, ice);
                prev = next;
            }
        }

        for (int ring = 0; ring < 3; ring++)
        {
            float t = (age - 3f - ring * 3f) / 15f;
            if (t < 0f || t > 1f) continue;
            Vector2 origin = center + axis * (t * 175f);
            Vector2 Point(float a) => origin + (axis * (MathF.Cos(a) * 0.24f) + normal * MathF.Sin(a)) * (12f + 94f * t);
            float rf = 1f - t;
            for (int k = 0; k < 36; k++)
            {
                Vector2 p0 = Point(k * MathHelper.TwoPi / 36f);
                Vector2 p1 = Point((k + 1) * MathHelper.TwoPi / 36f);
                MinaTellStroke(sb, p0, p1, 4.5f * rf, Surface(new Color(8, 24, 68), 0.85f * rf));
                MinaTellStroke(sb, p0, p1, 2.4f * rf, Surface(new Color(52, 206, 255), rf));
            }
        }
    }

    private static void DrawDesperateAzureDashHitRays(SpriteBatch sb, Vector2 center, float angle, int age)
    {
        float t = age / (float)MinaDashHitRayTicks;
        float alpha = 1f - MathHelper.SmoothStep(0f, 1f, t);
        float extent = MathHelper.SmoothStep(0.72f, 1f, Math.Min(age / 4f, 1f));
        Vector2 origin = center - Main.screenPosition;
        Color ink = Surface(new Color(8, 22, 64), alpha * 0.96f);
        Color azure = Surface(new Color(22, 168, 255), alpha * 0.96f);
        Color core = Surface(new Color(236, 250, 255), alpha);
        float root = 24f + 42f * t * t;

        void LightningSegment(Vector2 a, Vector2 b, float width)
        {
            MinaTellStroke(sb, a, b, width + 2.2f, ink);
            MinaTellStroke(sb, a, b, width, azure);
            MinaTellStroke(sb, a, b, width * 0.45f, core);
        }

        ReadOnlySpan<(float Angle, float Length, bool Forked)> rays = stackalloc[]
        {
            (-0.43f, 228f, false), (0.54f, 206f, true), (0.13f, 179f, false),
            (-1.08f, 150f, true), (1.23f, 126f, false), (-1.97f, 92f, false),
            (2.34f, 130f, true), (-2.82f, 118f, false), (2.95f, 81f, false)
        };

        for (int i = 0; i < rays.Length; i++)
        {
            var ray = rays[i];
            Vector2 axis = (angle + ray.Angle).ToRotationVector2();
            Vector2 start = origin + axis * root;
            Vector2 end = origin + axis * (ray.Length * extent + 38f * t);
            if (!ray.Forked)
            {
                DrawBeamSegment(sb, start, end, 4.8f, ink);
                DrawBeamSegment(sb, start, end, 3.1f, azure);
                DrawBeamSegment(sb, start, Vector2.Lerp(start, end, 0.86f), 1.65f, core);
                continue;
            }

            Vector2 normal = new(-axis.Y, axis.X);
            float side = MathF.Sign(ray.Angle);
            Vector2 a = Vector2.Lerp(start, end, 0.33f) + normal * (8f * side);
            Vector2 b = Vector2.Lerp(start, end, 0.55f) - normal * (5f * side);
            Vector2 c = Vector2.Lerp(start, end, 0.78f) + normal * (5f * side);
            LightningSegment(start, a, 2.35f);
            LightningSegment(a, b, 2.0f);
            LightningSegment(b, c, 1.75f);
            LightningSegment(c, end, 1.3f);
            Vector2 fork = a + axis * 19f + normal * (17f * side);
            LightningSegment(a, fork, 1.35f);
            MinaTellStroke(sb, fork, fork + axis * 16f + normal * (9f * side), 1.4f, azure);
        }
    }

    private static void DrawDesperateAzureCompression(SpriteBatch sb, Vector2 exitWorld, float angle, int age, int impactCharge)
    {
        float t = age / (float)Math.Max(1, impactCharge);
        Vector2 p = exitWorld - Main.screenPosition;
        Vector2 axis = angle.ToRotationVector2();
        Vector2 side = new(-axis.Y, axis.X);
        Texture2D ring = SoftShockwaveRing;
        float size = 146f - 118f * t;

        sb.Draw(ring, p, null, Surface(new Color(8, 22, 62), 0.90f), angle, ring.Size() * 0.5f,
            new Vector2(size * 0.31f / ring.Width, (size * 1.04f) / ring.Height), SpriteEffects.None, 0f);
        sb.Draw(ring, p, null, Surface(new Color(32, 186, 255), 0.95f), angle, ring.Size() * 0.5f,
            new Vector2(size * 0.28f / ring.Width, size / ring.Height), SpriteEffects.None, 0f);

        for (int i = -4; i <= 4; i++)
        {
            Vector2 d = axis + side * (i * 0.33f);
            MinaTellStroke(sb, p + d * (size * 0.23f), p + d * (size * 0.46f), 3.4f, Surface(new Color(8, 22, 62), 0.88f));
            MinaTellStroke(sb, p + d * (size * 0.23f), p + d * (size * 0.46f), 1.85f, Surface(new Color(82, 224, 255), 0.96f));
        }

        DrawSharpCrossFlare(
            screenPos: p,
            forwardRotation: angle,
            progress: 0.16f,
            maxLengthPx: 57f + 83f * t,
            maxThicknessPx: 8f + 6f * t,
            darkColor: new Color(6, 16, 48),
            glowColor: new Color(18, 128, 255),
            coreColor: Color.White,
            opacity: 1f,
            crossRatio: 0.45f
        );
    }

    /// <summary>
    /// 1-в-1 зеркало `DrawMinaThroughPierceEruption` в сапфирово-лазурно-белой палитре:
    /// лазеры (GodRayPillar + AlchemicalBeam), 17 языков пламени, CrimsonLightning + 5 гигантских
    /// ветвистых UltraHDLightning из спины, SeraphicRiftSlash, 8 2.5D shockwave-колец и SharpCrossFlare!
    /// </summary>
    private static void DrawDesperateAzureThroughPierceEruption(
        SpriteBatch sb,
        Vector2 exitWorldPos,
        float exitAngle,
        float progress,
        float seed,
        Matrix transformMatrix)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 exitScreen = exitWorldPos - Main.screenPosition;
        Vector2 dir = exitAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        float surgeEase = 1f - MathF.Pow(1f - Math.Clamp(progress / 0.24f, 0f, 1f), 3.2f);
        float dissipate = MathF.Pow(1f - progress, 1.25f);
        if (dissipate <= 0.01f)
            return;

        Color obsidianInk = new(6, 16, 48);
        Color deepSapphire = new(12, 56, 178);
        Color electricAzure = new(20, 148, 255);
        Color brightCyan = new(96, 232, 255);
        Color whiteIce = new(244, 252, 255);

        Vector2 visible = new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom;
        float reach = Math.Clamp(visible.Length() * 0.77f, 1040f, 3200f);
        float plumeLength = MathHelper.Lerp(185f, reach, surgeEase);
        float plumeWidth = MathHelper.Lerp(96f, 346f, surgeEase) * (0.55f + 0.45f * dissipate);

        // 1. Пространственный разлом + радиальные лучи + столб лучей (GodRayPillar) + гигантский лазер (AlchemicalBeam)!
        DrawDimensionalTear(
            worldCenter: exitWorldPos,
            rotation: exitAngle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(105f, 345f, surgeEase),
            widthPx: 54f * dissipate,
            openProgress: dissipate,
            seed: seed,
            abyssColor: obsidianInk,
            nebulaColor: deepSapphire,
            rimColor: electricAzure,
            intensity: 1.50f * dissipate,
            transformMatrix: transformMatrix
        );

        DrawSapphireRays(
            sb, exitScreen + dir * (plumeLength * 0.29f),
            diameterPx: plumeLength * 0.54f,
            rotation: exitAngle + progress * 1.8f,
            outerColor: obsidianInk,
            innerColor: electricAzure,
            coreColor: whiteIce,
            intensity: 1.55f * dissipate,
            rayDensity: 1.75f,
            coreRadius: 0.14f,
            transformMatrix: transformMatrix
        );

        DrawGodRayPillar(
            worldBasePos: exitWorldPos,
            heightPx: plumeLength,
            baseWidthPx: plumeWidth * 0.82f,
            directionAngle: exitAngle,
            spreadAngle: 0.50f,
            rayDensity: 18f,
            darkColor: obsidianInk,
            primaryColor: electricAzure,
            coreColor: brightCyan,
            intensity: 1.60f * dissipate,
            transformMatrix: transformMatrix
        );

        DrawAlchemicalBeam(
            sb: sb,
            startWorld: exitWorldPos,
            directionAngle: exitAngle,
            lengthPx: plumeLength * 0.86f,
            widthPx: MathHelper.Lerp(115f, 22f, progress) * dissipate,
            time: time,
            seed: seed * 1.7f,
            darkColor: obsidianInk,
            primaryColor: electricAzure,
            coreColor: whiteIce,
            opacity: 0.96f * dissipate,
            scrollSpeed: 14.0f,
            drawNozzleBloom: true,
            transformMatrix: transformMatrix
        );

        // 2. 17 острых сапфирово-лазурных лезвий-языков пламени (с тёмно-сапфировой подложкой для белого фона!)
        Texture2D needle = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        const int tongueCount = 17;

        for (int i = 0; i < tongueCount; i++)
        {
            float frac = (i / (float)(tongueCount - 1)) * 2f - 1f;
            float spreadAng = exitAngle + frac * 0.56f + MathF.Sin(seed + i * 3.7f) * 0.08f;
            float lenMul = (1f - MathF.Abs(frac) * 0.34f) * (0.78f + 0.22f * Hash01(seed + i * 11.3f));
            float travelDrift = progress * (95f + (i % 3) * 38f);
            float tLen = plumeLength * 0.94f * lenMul * (1f - progress * 0.25f);
            float tThick = MathHelper.Lerp(51f, 15f, MathF.Abs(frac)) * dissipate;

            Vector2 tongueStart = exitScreen + spreadAng.ToRotationVector2() * travelDrift;
            sb.Draw(needle, tongueStart, null, Surface(obsidianInk, 0.78f * dissipate),
                spreadAng, needleOrig, new Vector2((tLen * 1.04f) / needle.Width, (tThick * 1.48f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, tongueStart, null, Surface(i % 2 == 0 ? deepSapphire : electricAzure, 0.94f * dissipate),
                spreadAng, needleOrig, new Vector2(tLen / needle.Width, tThick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, tongueStart, null, Surface(i % 2 == 0 ? brightCyan : whiteIce, 0.88f * dissipate),
                spreadAng, needleOrig, new Vector2((tLen * 0.65f) / needle.Width, (tThick * 0.36f) / needle.Height), SpriteEffects.None, 0f);
        }

        // 3. Главный разряд `DrawCrimsonLightning` (в ледяном циане) + 5 гигантских ветвистых `DrawUltraHDLightning`!
        Vector2 endCenterWorld = exitWorldPos + dir * (plumeLength * 0.95f);
        DrawCrimsonLightning(
            startWorldPos: exitWorldPos,
            endWorldPos: endCenterWorld,
            progress: progress,
            seed: seed + 4.1f,
            intensity: 1.65f * dissipate,
            blackMode: false,
            tint: brightCyan,
            transformMatrix: transformMatrix
        );

        float lightningSnap = MathF.Floor(time * 26f);
        for (int b = -2; b <= 2; b++)
        {
            float bAng = exitAngle + b * 0.275f + MathF.Sin(lightningSnap + b * 5.3f + seed) * 0.09f;
            float bLen = plumeLength * (b == 0 ? 1.08f : 0.85f) * (0.75f + 0.25f * surgeEase);
            Vector2 bEndScreen = exitScreen + bAng.ToRotationVector2() * bLen;

            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: exitScreen + perp * (b * 6f),
                endScreenPos: bEndScreen,
                seed: lightningSnap * 4.3f + seed + b * 19.1f,
                thicknessPx: b == 0 ? 7.8f : 4.2f,
                maxDisplacementPx: 48f,
                opacity: 0.96f * dissipate,
                darkShadowColor: obsidianInk,
                primaryGlowColor: b == 0 ? electricAzure : brightCyan,
                coreColor: whiteIce,
                spawnBranches: true
            );
        }

        // 4. Серафический срез разлома
        DrawSeraphicRiftSlash(
            screenCenter: exitScreen + dir * (plumeLength * 0.46f),
            rotation: exitAngle,
            progress: progress,
            lengthPx: plumeLength * 0.86f,
            thicknessPx: 138f * dissipate,
            darkColor: obsidianInk,
            primaryColor: electricAzure,
            secondaryColor: brightCyan,
            coreColor: whiteIce,
            intensity: 1.40f * dissipate
        );

        // 5. 2 ближних компрессионных фронта + 6 разгоняющихся 2.5D shockwave-колец (контрастные Surface-кольца!)
        Texture2D shock = SoftShockwaveRing;
        Vector2 shockOrig = shock.Size() * 0.5f;
        for (int k = 0; k < 2; k++)
        {
            float t = (progress - k * 0.075f) / 0.44f;
            if (t < 0f || t >= 1f) continue;
            float travel = 1f - MathF.Pow(1f - t, 2.1f);
            float diameter = 60f + travel * (k == 0 ? 314f : 226f);
            Vector2 pos = exitScreen + dir * (16f + (k == 0 ? 244f : 152f) * travel);
            Vector2 size = new(diameter * (0.24f + 0.12f * t) / shock.Width, diameter / shock.Height);
            float alpha = Math.Clamp((1f - t) * (1f - t) * 1.4f, 0f, 1f);
            sb.Draw(shock, pos, null, Surface(obsidianInk, alpha * 0.90f), exitAngle, shockOrig, size * 1.12f, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Surface(electricAzure, alpha), exitAngle, shockOrig, size, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Surface(whiteIce, alpha * 0.90f), exitAngle, shockOrig, size * 0.92f, SpriteEffects.None, 0f);
        }
        for (int s = 0; s < 6; s++)
        {
            float local = (progress - 0.049f * s) / (0.52f + 0.024f * s);
            if (local < 0f || local >= 1f) continue;
            float front = 1f - MathF.Pow(1f - local, 2.6f);
            float swTravel = 18f + front * reach * (0.87f - 0.086f * s);
            float swDiam = 52f + front * (740f - 54f * s);
            float ringFade = (1f - local) * (1f - local);
            Vector2 swPos = exitScreen + dir * swTravel;
            Vector2 scale25D = new((swDiam * 0.36f) / shock.Width, swDiam / shock.Height);

            sb.Draw(shock, swPos, null, Surface(obsidianInk, 0.78f * ringFade), exitAngle, shockOrig, scale25D * 1.08f, SpriteEffects.None, 0f);
            sb.Draw(shock, swPos, null, Surface(s == 0 ? deepSapphire : electricAzure, 0.96f * ringFade), exitAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
            sb.Draw(shock, swPos, null, Surface(brightCyan, 0.84f * ringFade), exitAngle, shockOrig, scale25D * 0.92f, SpriteEffects.None, 0f);
        }

        // 6. Ядро вспышки + острый крест в точке пробития!
        sb.Draw(bloom, exitScreen, null, Surface(electricAzure, 0.65f * dissipate),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(110f, 285f, surgeEase) / bloom.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: exitScreen,
            forwardRotation: exitAngle,
            progress: progress,
            maxLengthPx: 340f,
            maxThicknessPx: 28f,
            darkColor: obsidianInk,
            glowColor: electricAzure,
            coreColor: whiteIce,
            opacity: 1f,
            crossRatio: 0.65f
        );
    }

    // =========================================================================
    // 4. ПЕРЕДНИЙ ПЛАН АКТА 1 (КОМПАС + РОСЧЕРКИ РЫВКОВ ИГРОКА + СЧЁТЧИК 0/5)
    // =========================================================================
    public static void DrawPhase3DesperateAct1Foreground(
        SpriteBatch sb,
        float opacity,
        in DesperateAct1CompassSnapshot compass,
        ReadOnlySpan<DesperatePlayerSlashSnapshot> playerSlashes,
        ReadOnlySpan<string> sectorLabels,
        int canvasWidth,
        int canvasHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || canvasWidth <= 0 || canvasHeight <= 0)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 canvasSize = new(canvasWidth, canvasHeight);
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (canvasSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        // 1. Аккуратная сапфировая рамка границ 80%-экрана (чтобы игрок и Мина чувствовали простор арены)
        DrawDesperateArenaBarrier(sb, in compass, view, pad, op);

        // 2. 8-секторный сапфировый компас, живьём отслеживающий сектор убегающей Мины!
        if (compass.Visible && compass.Alpha > 0.01f)
            DrawDesperateSapphireSectorCompass(sb, in compass, sectorLabels, view, pad, op * compass.Alpha, time);

        // 3. Росчерки и молнии вдоль самих рывков игрока (и при попадании, и при промахе!)
        if (playerSlashes.Length > 0)
            DrawDesperatePlayerAzureSlashes(sb, playerSlashes, view, pad, op, time);

        // 4. Счётчик `N / 5` над головой игрока
        if (compass.HitsTarget > 0)
            DrawDesperateAct1Counter(sb, in compass, view, pad, op);
    }

    private static void DrawDesperateArenaBarrier(
        SpriteBatch sb,
        in DesperateAct1CompassSnapshot c,
        Matrix view,
        Vector2 pad,
        float opacity)
    {
        if (c.HalfWidthWorld <= 10f || c.HalfHeightWorld <= 10f)
            return;

        Vector2 tl = Vector2.Transform(c.ArenaCenterWorld + new Vector2(-c.HalfWidthWorld, -c.HalfHeightWorld) - Main.screenPosition, view) + pad;
        Vector2 tr = Vector2.Transform(c.ArenaCenterWorld + new Vector2(c.HalfWidthWorld, -c.HalfHeightWorld) - Main.screenPosition, view) + pad;
        Vector2 br = Vector2.Transform(c.ArenaCenterWorld + new Vector2(c.HalfWidthWorld, c.HalfHeightWorld) - Main.screenPosition, view) + pad;
        Vector2 bl = Vector2.Transform(c.ArenaCenterWorld + new Vector2(-c.HalfWidthWorld, c.HalfHeightWorld) - Main.screenPosition, view) + pad;

        Color borderCol = Surface(new Color(14, 78, 212), 0.34f * opacity);
        MinaTellStroke(sb, tl, tr, 2.5f, borderCol);
        MinaTellStroke(sb, tr, br, 2.5f, borderCol);
        MinaTellStroke(sb, br, bl, 2.5f, borderCol);
        MinaTellStroke(sb, bl, tl, 2.5f, borderCol);
    }

    private static void DrawDesperateSapphireSectorCompass(
        SpriteBatch sb,
        in DesperateAct1CompassSnapshot c,
        ReadOnlySpan<string> labels,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Vector2 center = Vector2.Transform(c.PlayerWorld - Main.screenPosition, view) + pad;
        float ready = Math.Clamp(c.DashReady01, 0f, 1f);
        float pulse = 0.86f + 0.14f * MathF.Sin(time * 12f);

        Texture2D rayTex = ElongatedNeedleRay;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 rayOrig = new(0f, rayTex.Height * 0.5f);
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color deepNavy = new(8, 22, 58);
        Color royalSapphire = new(16, 86, 232);
        Color vividAzure = new(24, 174, 255);
        Color iceCore = new(236, 250, 255);
        Color idleSlate = new(36, 62, 108);
        Color heldCyan = new(10, 148, 255);

        const float innerRadius = 36f;
        const float idleLineLen = 340f;
        const float activeLineLen = 490f;
        const float halfSector = MathHelper.Pi / 8f;

        // 1. Живая сапфировая подсветка сектора, где сейчас находится убегающая Мина!
        if ((uint)c.TargetSector < 8)
        {
            float midAngle = -MathHelper.PiOver2 + c.TargetSector * MathHelper.PiOver4;
            Vector2 midDir = midAngle.ToRotationVector2();

            sb.Draw(bloom, center + midDir * 118f, null,
                Surface(vividAzure, 0.28f * pulse * opacity),
                midAngle, bloomOrig, new Vector2(240f / bloom.Width, 148f / bloom.Height),
                SpriteEffects.None, 0f);

            const int rayCount = 11;
            for (int r = 0; r < rayCount; r++)
            {
                float frac = (r / (float)(rayCount - 1)) * 2f - 1f;
                float flutter = MathF.Sin(time * (8.5f + (r % 3) * 2.4f) + r * 1.9f);
                float a = midAngle + frac * (halfSector * 0.88f) + flutter * 0.015f;
                Vector2 rDir = a.ToRotationVector2();

                float edgeTaper = 1f - 0.28f * MathF.Abs(frac);
                float waveLen = 0.78f + 0.22f * MathF.Sin(time * (11f + (r % 4) * 2f) + r * 2.1f);
                float rLen = 210f * edgeTaper * waveLen;
                float rWidth = 14f * edgeTaper;
                float rAlpha = 0.42f * edgeTaper * pulse * opacity;

                Vector2 rStart = center + rDir * (innerRadius + 4f);
                sb.Draw(ribbon, rStart, null, Surface(royalSapphire, rAlpha * 0.82f),
                    a, ribOrig, new Vector2(rLen / ribbon.Width, (rWidth * 1.4f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, rStart, null, Surface(vividAzure, rAlpha * 0.92f),
                    a, rayOrig, new Vector2((rLen * 0.86f) / rayTex.Width, (rWidth * 0.54f) / rayTex.Height), SpriteEffects.None, 0f);
            }

            for (int k = 0; k < 3; k++)
            {
                float u = (time * 2.4f + k / 3f) % 1f;
                float chevDist = MathHelper.Lerp(innerRadius + 26f, 320f, u);
                float chevFade = MathF.Sin(u * MathHelper.Pi) * 0.72f * opacity;
                Vector2 chevTip = center + midDir * chevDist;
                DrawDesperateSapphireChevron(sb, chevTip, midDir, 14f, chevFade, deepNavy, vividAzure);
            }
        }

        // 2. Разделители остальных секторов
        int activeEdgeA = (uint)c.TargetSector < 8 ? c.TargetSector : -1;
        int activeEdgeB = (uint)c.TargetSector < 8 ? ((c.TargetSector + 1) & 7) : -1;

        for (int e = 0; e < 8; e++)
        {
            if (e == activeEdgeA || e == activeEdgeB) continue;
            float edgeAngle = -MathHelper.PiOver2 - halfSector + e * MathHelper.PiOver4;
            Vector2 dir = edgeAngle.ToRotationVector2();
            Vector2 start = center + dir * innerRadius;
            MinaTellStroke(sb, start, start + dir * idleLineLen, 1.6f, Surface(idleSlate, 0.24f * opacity));
        }

        // 3. Яркие сапфировые рельсы живого сектора Мины
        if ((uint)c.TargetSector < 8)
        {
            float midAngle = -MathHelper.PiOver2 + c.TargetSector * MathHelper.PiOver4;
            float lineW = 6.2f * pulse;
            float a = Math.Clamp(0.92f * opacity, 0f, 1f);

            for (int side = -1; side <= 1; side += 2)
            {
                float edgeAngle = midAngle + side * halfSector;
                Vector2 dir = edgeAngle.ToRotationVector2();
                Vector2 start = center + dir * innerRadius;

                sb.Draw(ribbon, start, null, Surface(vividAzure, 0.44f * a),
                    edgeAngle, ribOrig, new Vector2(activeLineLen / ribbon.Width, (lineW * 2.8f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Surface(deepNavy, 0.86f * a),
                    edgeAngle, rayOrig, new Vector2(activeLineLen / rayTex.Width, (lineW * 1.48f) / rayTex.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Surface(royalSapphire, 0.96f * a),
                    edgeAngle, rayOrig, new Vector2(activeLineLen / rayTex.Width, lineW / rayTex.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Surface(iceCore, 0.94f * a),
                    edgeAngle, rayOrig, new Vector2((activeLineLen * 0.84f) / rayTex.Width, (lineW * 0.34f) / rayTex.Height), SpriteEffects.None, 0f);
            }
        }

        // 4. Внутреннее кольцо + круговой индикатор готовности рывка (мгновенно заполняется за ~0.18 с!)
        float ringDiam = innerRadius * 2f / 0.84f;
        sb.Draw(shock, center, null, Surface(deepNavy, 0.56f * opacity),
            0f, shock.Size() * 0.5f, (ringDiam * 1.03f) / shock.Width, SpriteEffects.None, 0f);

        if (ready > 0.02f)
        {
            const float timerRadius = innerRadius + 9f;
            const int totalSegs = 36;
            int litSegs = Math.Max(1, (int)MathF.Ceiling(totalSegs * ready));
            Color col = ready >= 0.99f ? vividAzure : royalSapphire;
            float startA = -MathHelper.PiOver2;
            Vector2 prev = center + startA.ToRotationVector2() * timerRadius;
            for (int s = 1; s <= litSegs; s++)
            {
                float a = startA + (s / (float)totalSegs) * MathHelper.TwoPi;
                Vector2 cur = center + a.ToRotationVector2() * timerRadius;
                MinaTellStroke(sb, prev, cur, 4.4f, Surface(deepNavy, 0.72f * opacity));
                MinaTellStroke(sb, prev, cur, 2.2f, Surface(col, 0.96f * opacity));
                prev = cur;
            }
        }

        // 5. Индикатор текущего зажатого WASD игрока на кольце
        if ((uint)c.PlayerHeldSector < 8)
        {
            bool matched = c.PlayerHeldSector == c.TargetSector;
            float heldMid = -MathHelper.PiOver2 + c.PlayerHeldSector * MathHelper.PiOver4;
            Vector2 pinPos = center + heldMid.ToRotationVector2() * (innerRadius + 2f);
            sb.Draw(diamond, pinPos, null, Surface(deepNavy, 0.96f * opacity),
                heldMid, diamOrig, new Vector2((matched ? 24f : 16f) / diamond.Width, (matched ? 11f : 7.5f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, pinPos, null, Surface(matched ? new Color(76, 232, 255) : vividAzure, 0.98f * opacity),
                heldMid, diamOrig, new Vector2((matched ? 18f : 11f) / diamond.Width, (matched ? 6.5f : 4.2f) / diamond.Height), SpriteEffects.None, 0f);
        }

        // 6. Чёткие подписи 8 направлений (`W + DASH`, `W+D + DASH`, ...)
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        int labelCount = Math.Min(8, labels.Length);
        for (int i = 0; i < labelCount; i++)
        {
            string text = labels[i];
            bool isActive = i == c.TargetSector;
            bool isHeld = i == c.PlayerHeldSector;
            bool isDiagonal = (i & 1) == 1;

            float midAngle = -MathHelper.PiOver2 + i * MathHelper.PiOver4;
            float dist = isDiagonal ? 174f : 154f;
            Vector2 pos = center + midAngle.ToRotationVector2() * dist;

            Vector2 textSize = font.MeasureString(text);
            Vector2 textOrigin = textSize * 0.5f;
            float scale = isActive ? 1.02f : (isHeld ? 0.84f : 0.72f);

            if (isActive)
            {
                sb.Draw(bloom, pos, null, Surface(deepNavy, 0.78f * opacity),
                    0f, bloomOrig, new Vector2((textSize.X * scale + 44f) / bloom.Width, (textSize.Y * scale + 22f) / bloom.Height),
                    SpriteEffects.None, 0f);

                Color fg = Color.Lerp(isHeld ? new Color(118, 244, 255) : Color.White, Color.White, 0.45f) * opacity;
                Color outCol = deepNavy * (0.98f * opacity);
                sb.DrawString(font, text, pos + new Vector2(-1.8f, 0f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos + new Vector2(1.8f, 0f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos + new Vector2(0f, -1.8f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos + new Vector2(0f, 1.8f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos, fg, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            }
            else
            {
                Color fg = (isHeld ? heldCyan : idleSlate) * ((isHeld ? 0.86f : 0.42f) * opacity);
                sb.DrawString(font, text, pos, fg, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawDesperateSapphireChevron(
        SpriteBatch sb,
        Vector2 tip,
        Vector2 direction,
        float length,
        float alpha,
        Color outlineCol,
        Color fillCol)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 tail = tip - direction.RotatedBy(0.56f * i) * length;
            MinaTellStroke(sb, tail, tip, 5.2f, Surface(outlineCol, 0.92f * alpha));
            MinaTellStroke(sb, tail, tip, 2.2f, Surface(fillCol, alpha));
        }
    }

    private static void DrawDesperatePlayerAzureSlashes(
        SpriteBatch sb,
        ReadOnlySpan<DesperatePlayerSlashSnapshot> slashes,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        Color deepNavy = new(8, 24, 66);
        Color royalSapphire = new(16, 94, 244);
        Color electricAzure = new(44, 198, 255);
        Color whiteCore = Color.White;

        for (int i = 0; i < slashes.Length; i++)
        {
            ref readonly DesperatePlayerSlashSnapshot s = ref slashes[i];
            float p = Math.Clamp(s.Age01, 0f, 1f);
            if (p >= 0.995f)
                continue;

            float fade = MathF.Pow(1f - p, 1.38f) * opacity;
            if (fade <= 0.015f)
                continue;

            Vector2 pA = Vector2.Transform(s.StartWorld - Main.screenPosition, view) + pad;
            Vector2 pB = Vector2.Transform(s.EndWorld - Main.screenPosition, view) + pad;
            Vector2 delta = pB - pA;
            float len = delta.Length();

            if (len > 8f && len < 3600f)
            {
                float rot = delta.ToRotation();
                float w = MathHelper.Lerp(s.ConnectedHit ? 32f : 24f, 5f, p);

                sb.Draw(ribbon, pA, null, Surface(deepNavy, 0.78f * fade),
                    rot, ribOrig, new Vector2(len / ribbon.Width, (w * 2.0f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, pA, null, Surface(royalSapphire, 0.90f * fade),
                    rot, ribOrig, new Vector2(len / ribbon.Width, (w * 1.22f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, pA, null, Surface(electricAzure, 0.96f * fade),
                    rot, rayOrig, new Vector2(len / ray.Width, (w * 0.62f) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, pA, null, Surface(whiteCore, 0.98f * fade),
                    rot, rayOrig, new Vector2((len * 0.94f) / ray.Width, (w * 0.26f) / ray.Height), SpriteEffects.None, 0f);

                if (p < 0.70f)
                {
                    DrawUltraHDLightning(
                        sb: sb,
                        startScreenPos: pA,
                        endScreenPos: pB,
                        seed: MathF.Floor(time * 32f) * 3.7f + i * 19.3f,
                        thicknessPx: MathHelper.Lerp(s.ConnectedHit ? 4.0f : 3.0f, 1.3f, p / 0.70f),
                        maxDisplacementPx: MathHelper.Lerp(24f, 10f, p / 0.70f),
                        opacity: fade * 0.94f,
                        darkShadowColor: deepNavy,
                        primaryGlowColor: electricAzure,
                        coreColor: whiteCore,
                        spawnBranches: s.ConnectedHit || p < 0.35f
                    );
                }
            }
        }
    }

    private static void DrawDesperateAct1Counter(
        SpriteBatch sb,
        in DesperateAct1CompassSnapshot c,
        Matrix view,
        Vector2 pad,
        float opacity)
    {
        Vector2 pSc = Vector2.Transform(c.PlayerWorld - Main.screenPosition, view) + pad;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color deepNavy = new(8, 22, 58);
        Color royalSapphire = new(16, 94, 244);
        Color vividAzure = new(32, 186, 255);

        string text = $"{c.HitsCompleted} / {c.HitsTarget}";
        Vector2 sz = font.MeasureString(text);
        float pop = Math.Clamp(c.HitPop01, 0f, 1f);
        float scale = 1.10f + 0.36f * pop;
        Vector2 pos = pSc + new Vector2(0f, -66f - pop * 8f);
        Vector2 orig = sz * 0.5f;

        Color fill = Color.Lerp(royalSapphire, vividAzure, pop * 0.75f) * opacity;
        Color outline = deepNavy * (0.98f * opacity);

        sb.DrawString(font, text, pos + new Vector2(-1.8f, 0f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(1.8f, 0f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(0f, -1.8f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(0f, 1.8f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos, fill, 0f, orig, scale, SpriteEffects.None, 0f);

        int total = c.HitsTarget;
        const float spacing = 16f;
        float startX = pos.X - ((total - 1) * spacing * 0.5f);
        float pipY = pos.Y + 18f;
        for (int i = 0; i < total; i++)
        {
            bool filled = i < c.HitsCompleted;
            Vector2 pipPos = new(startX + i * spacing, pipY);
            float pSz = filled ? 15f : 9f;
            sb.Draw(diamond, pipPos, null, Surface(deepNavy, (filled ? 0.96f : 0.42f) * opacity),
                0f, diamOrig, new Vector2(pSz / diamond.Width, (pSz * 0.48f) / diamond.Height), SpriteEffects.None, 0f);
            if (filled)
            {
                sb.Draw(diamond, pipPos, null, Surface(vividAzure, 0.98f * opacity),
                    0f, diamOrig, new Vector2((pSz * 0.72f) / diamond.Width, (pSz * 0.28f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // 5. ЭТАП 2 — АКТ 2 И ЧЕРВОТОЧИНА (v97: ЧИСТЫЙ +20% ЗРАЧОК БЕЗ РАДУЖКИ,
    //    ТОНКИЕ ВЕКИ, МАССИВНАЯ ЧЁРНАЯ КОСМИЧЕСКАЯ ПАУТИНА + ПАРАЛЛАКС,
    //    ГРАВИТАЦИОННАЯ ТРУБОЧКА ВОКРУГ НОРМАЛЬНОГО ПОРТАЛА, ГАРГАНТЮА В ЦВЕТЕ!)
    // =========================================================================
    public readonly record struct DesperateStarTrailPoint(
        Vector2 NormPos,   // -1..1 от центра экрана
        float DepthZ       // Z-глубина (0.2 = близко к камере, 6.0 = далеко в глубине)
    );

    public readonly record struct DesperateCosmicLaserSnapshot(
        Vector2 AnchorNorm,         // Точка прохождения 3D-лазера в плоскости XY (-1..1)
        Vector2 Dir2D,              // Направление луча в плоскости XY (единичный вектор)
        float DepthZ,               // Текущая 3D-глубина лазера (9.5 -> 0.10!)
        float ThicknessScale,       // Множитель толщины луча
        byte Kind,                  // 0 = алый луч Мины, 1 = огненно-золотой луч Гаргантюа, 2 = барьер-клетка
        float Seed
    );

    public readonly record struct DesperateAct2CosmicSnapshot(
        float FlightTime,           // Время полёта в секундах
        float GargantuaApproach01,  // 0..1 приближение к Гаргантюа
        float Dread01,              // 0..1 уровень тревожности (тряска, скорость, стретч)
        float TubeSuction01,        // 0..1 втягивание экрана в гравитационную трубочку к порталу!
        bool GargantuaInPostFx,     // true во время BLACK+RED/INVERT/WHITE+BLACK (Гаргантюа в цвете!), false при втягивании в портал!
        bool MinaVisible,
        Vector2 MinaNormPos,
        float MinaDepthZ,
        float MinaVanishFlash01,    // 1..0 алая вспышка исчезновения Мины
        Vector2 PlayerNormPos,
        float PlayerDepthZ,
        float PlayerDodgeFlash01,   // 0..1 вспышка-искра филигранного уворота от лазера
        float PlayerRollAngle,      // Крен синей звезды в сторону уворота
        bool WhitePortalActive,
        float WhitePortalZ,         // Реальная 3D-глубина стоячего белого портала
        float WhitePortalProgress01,// 0..1 прогресс приближения к белому порталу
        float ScreenSpinRad = 0f,   // Накопленный угол вращения экрана по часовой стрелке (рад)
        float ScreenSpinZoom = 1f   // Текущий масштаб вращения экрана (синхронизирует PostFx с ScreenTiltVortex!)
    );

    public readonly record struct DesperateWormholeSnapshot(
        float TunnelTime,           // Время полёта
        float TunnelTravelDist,     // Пройденная дистанция по Z вдоль червоточины
        Vector2 PlayerNormPos,
        float PlayerDepthZ,
        bool HasFiniteEnd,          // true когда началось приближение чёрного портала
        float WormholeEndWorldZ,    // Мировая Z-координата конца червоточины
        float BlackPortalZ,         // Реальная 3D-глубина чёрного портала
        float BlackPortalProgress01,// 0..1 прогресс приближения к чёрному порталу
        float TubeSuction01         // 0..1 сильнейшее натяжение экрана в трубочку при входе в чёрный портал!
    );

    // Шейдер объёмной 3D чёрной космической паутины (`Content/Effects/MinaCosmicWebTunnel.fx`, компилируется через easyXNB!)
    private const string MinaCosmicWebTunnelAsset = "helluvia01/Content/Effects/MinaCosmicWebTunnel";
    private const string MinaStarTrailRibbonAsset = "helluvia01/Content/Effects/MinaStarTrailRibbon";

    // 4 уникальных процедурных GPU-варианта нарисованных от руки скетч-глаз сущностей (в чёрной туши по референсу!)
    private const int SketchEyeVariantCount = 4;
    private static Texture2D[]? _despSketchEyeOutlineTex;
    private static Texture2D[]? _despSketchEyePupilTex;
    private static Texture2D[]? _despSketchEyeInnerVeilTex;

    private static readonly RasterizerState DesperateScissorCullNone = new()
    {
        CullMode = CullMode.None,
        ScissorTestEnable = true
    };

    private static float EvalSketchEyeCurve(float u, bool isUpper, int variant, int strokeIdx)
    {
        float clamped = Math.Clamp(u, -1f, 1f);
        float dome = Math.Max(0f, 1f - clamped * clamped);
        float power = (isUpper ? 0.76f : 0.82f) + (strokeIdx - 2) * 0.04f;
        float baseArch = MathF.Pow(dome, power);
        float seed = (variant + 1) * 37.3f;
        float asym = 1f + (variant == 3 ? 0.09f : 0.04f) * clamped * (isUpper ? -1f : 1f);
        float wobble = (MathF.Sin(clamped * (5.5f + strokeIdx * 1.7f) + seed + strokeIdx * 4.3f) * 0.065f
            + MathF.Cos(clamped * (11.2f + strokeIdx * 2.1f) - seed * 1.3f) * 0.032f) * (0.35f + 0.65f * dome);
        return (isUpper ? -1f : 1f) * (baseArch * asym + wobble);
    }

    private static void StampSketchSegment(float[] buf, int w, int h, float x0, float y0, float x1, float y1, float radius, float alphaStrength, float softness = 1.35f)
    {
        float dx = x1 - x0;
        float dy = y1 - y0;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist * 1.45f));
        int rCeil = (int)MathF.Ceiling(radius + softness);

        for (int s = 0; s <= steps; s++)
        {
            float t = s / (float)steps;
            float px = x0 + dx * t;
            float py = y0 + dy * t;
            int ix0 = Math.Max(0, (int)px - rCeil);
            int ix1 = Math.Min(w - 1, (int)px + rCeil);
            int iy0 = Math.Max(0, (int)py - rCeil);
            int iy1 = Math.Min(h - 1, (int)py + rCeil);

            for (int iy = iy0; iy <= iy1; iy++)
            {
                float ddy = iy - py;
                int row = iy * w;
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float ddx = ix - px;
                    float d = MathF.Sqrt(ddx * ddx + ddy * ddy);
                    if (d < radius + softness)
                    {
                        float cov = Math.Clamp((radius + softness - d) / (softness + 0.35f), 0f, 1f);
                        cov = cov * cov * (3f - 2f * cov) * alphaStrength;
                        int idx = ix + row;
                        buf[idx] = Math.Min(1f, buf[idx] + cov * (1f - buf[idx] * 0.52f));
                    }
                }
            }
        }
    }

    /// <summary>
    /// Генерирует 4 уникальных варианта атмосферных угольно-тушевых скетч-глаз:
    /// - Двухслойный угольный контур (мягкая дымчатая подложка-растушёвка + живые рваные штрихи тушью) —
    ///   органично сливается с объёмным туманом червоточины вместо «наклеенного стикера»!
    /// - Мягко размытая внутренняя вуаль (плавно тает к краям, без резкой белой вырезки!)
    /// - Выразительный вертикальный зрачок с тонкими светлыми процарапанными волокнами внутри (как на референсе!).
    /// </summary>
    private static void EnsureNaturalEyeTextures()
    {
        if (_despSketchEyeOutlineTex != null
            && _despSketchEyePupilTex != null
            && _despSketchEyeInnerVeilTex != null
            && !_despSketchEyeOutlineTex[0].IsDisposed
            && !_despSketchEyePupilTex[0].IsDisposed
            && !_despSketchEyeInnerVeilTex[0].IsDisposed)
            return;

        GraphicsDevice gd = Main.instance.GraphicsDevice;
        _despSketchEyeOutlineTex = new Texture2D[SketchEyeVariantCount];
        _despSketchEyePupilTex = new Texture2D[SketchEyeVariantCount];
        _despSketchEyeInnerVeilTex = new Texture2D[SketchEyeVariantCount];

        const int ew = 192;
        const int eh = 116;
        const int ps = 96;
        ReadOnlySpan<float> heightFracs = [0.33f, 0.27f, 0.37f, 0.32f];

        for (int v = 0; v < SketchEyeVariantCount; v++)
        {
            float seed = (v + 1) * 37.3f;
            float cx = ew * 0.5f;
            float cy = eh * 0.5f;
            float halfW = ew * (v == 1 ? 0.42f : 0.39f);
            float halfH = eh * heightFracs[v];

            // 1. Выразительный угольный контур: мягкая дымчатая растушёвка + 6 перекрывающихся живых штрихов тушью!
            float[] outBuf = new float[ew * eh];
            for (int side = 0; side < 2; side++)
            {
                bool isUpper = side == 0;
                // Мягкий дымчатый подмалёвок по дуге века (убирает ощущение жёсткого проволочного стикера!)
                {
                    const int segs = 24;
                    float prevX = 0f, prevY = 0f;
                    for (int k = 0; k <= segs; k++)
                    {
                        float u = -1f + 2f * (k / (float)segs);
                        float ny = EvalSketchEyeCurve(u, isUpper, v, 2);
                        float x = cx + u * halfW;
                        float y = cy + ny * halfH;
                        if (k > 0)
                            StampSketchSegment(outBuf, ew, eh, prevX, prevY, x, y, isUpper ? 3.8f : 3.2f, 0.22f, softness: 4.2f);
                        prevX = x;
                        prevY = y;
                    }
                }

                // 6 живых рваных штрихов углём/тушью с переменным нажимом
                for (int s = 0; s < 6; s++)
                {
                    const int segs = 22;
                    float uMin = -1f - 0.045f * Hash01(seed + s * 7.1f + (isUpper ? 0f : 50f));
                    float uMax = +1f + 0.045f * Hash01(seed + s * 11.3f + (isUpper ? 0f : 50f));
                    float thick = 1.25f + 0.90f * Hash01(seed + s * 19.7f + (isUpper ? 0f : 31f));
                    float strA = 0.46f + 0.38f * Hash01(seed + s * 23.1f);

                    float prevX = 0f, prevY = 0f;
                    for (int k = 0; k <= segs; k++)
                    {
                        float u = uMin + (uMax - uMin) * (k / (float)segs);
                        float ny = EvalSketchEyeCurve(u, isUpper, v, s);
                        float jx = (Hash01(seed + s * 41.3f + k * 5.7f + (isUpper ? 0f : 99f)) - 0.5f) * 3.2f;
                        float jy = (Hash01(seed + s * 53.9f + k * 9.1f + (isUpper ? 0f : 99f)) - 0.5f) * 3.2f;
                        float x = cx + u * halfW + jx;
                        float y = cy + ny * halfH + jy;
                        if (k > 0)
                            StampSketchSegment(outBuf, ew, eh, prevX, prevY, x, y, thick, strA, softness: 1.85f);
                        prevX = x;
                        prevY = y;
                    }
                }
            }

            // Мягкая угловая штриховка по нижне-левому и внешнему краям
            for (int h = 0; h < 7; h++)
            {
                float u0 = -0.92f + h * 0.14f;
                float u1 = u0 + 0.18f;
                float y0 = EvalSketchEyeCurve(u0, false, v, h % 4) + 0.02f;
                float y1 = EvalSketchEyeCurve(u1, false, v, (h + 1) % 4) + 0.14f;
                StampSketchSegment(outBuf, ew, eh,
                    cx + u0 * halfW, cy + y0 * halfH,
                    cx + u1 * halfW, cy + y1 * halfH,
                    1.25f, 0.48f, softness: 2.0f);
            }

            var outColors = new Color[ew * eh];
            for (int i = 0; i < outBuf.Length; i++)
            {
                float a = outBuf[i];
                if (a <= 0.01f) continue;
                byte alpha = (byte)Math.Clamp((int)(a * 255f), 0, 255);
                byte ink = (byte)Math.Clamp((int)(a * 10f), 0, 255);
                outColors[i] = new Color(ink, ink, ink, alpha);
            }
            var oTex = new Texture2D(gd, ew, eh);
            oTex.SetData(outColors);
            _despSketchEyeOutlineTex[v] = oTex;

            // 2. СИЛЬНО РАЗМЫТАЯ внутренняя дымчатая вуаль (плавно тает к векам, чтобы не выглядеть как белая наклейка!)
            var veilColors = new Color[ew * eh];
            for (int y = 0; y < eh; y++)
            {
                float nv = (y - cy) / halfH;
                for (int x = 0; x < ew; x++)
                {
                    float nu = (x - cx) / halfW;
                    if (MathF.Abs(nu) >= 0.90f) continue;
                    float yTop = EvalSketchEyeCurve(nu, true, v, 2);
                    float yBot = EvalSketchEyeCurve(nu, false, v, 2);
                    float inside = Math.Min(nv - yTop, yBot - nv);
                    if (inside <= 0.12f) continue;

                    // Плавное сферическое затухание к краям прорези (нет жёсткого края!)
                    float radial = Math.Clamp(1f - (nu * nu * 0.95f + nv * nv * 0.45f), 0f, 1f);
                    float feather = Math.Clamp((inside - 0.12f) / 0.46f, 0f, 1f);
                    float aa = feather * feather * (3f - 2f * feather) * MathF.Pow(radial, 0.75f);
                    byte c = (byte)Math.Clamp((int)(246f * aa), 0, 255);
                    byte a = (byte)Math.Clamp((int)(255f * aa), 0, 255);
                    veilColors[x + y * ew] = new Color(c, c, c, a);
                }
            }
            var vTex = new Texture2D(gd, ew, eh);
            vTex.SetData(veilColors);
            _despSketchEyeInnerVeilTex[v] = vTex;

            // 3. Процарапанный вертикальный угольный зрачок С ВНУТРЕННИМИ СВЕТЛЫМИ ПРОЖИЛКАМИ (живая фактура!)
            float[] pupBuf = new float[ps * ps];
            float[] scratchBuf = new float[ps * ps];
            float pc = ps * 0.5f;
            float pRx = ps * (v == 1 ? 0.19f : 0.23f);
            float pRy = ps * (v == 2 ? 0.42f : 0.38f);

            // Мягкая угольная тень под зрачком
            StampSketchSegment(pupBuf, ps, ps, pc, pc - pRy * 0.55f, pc, pc + pRy * 0.55f, pRx * 0.92f, 0.38f, softness: 5.5f);

            for (int s = 0; s < 15; s++)
            {
                float frac = (s / 14f) * 2f - 1f;
                float xBase = pc + frac * pRx + (Hash01(seed + s * 13.7f) - 0.5f) * 3.2f;
                float colH = MathF.Sqrt(Math.Max(0.05f, 1f - frac * frac * 0.92f)) * pRy;
                float tilt = (Hash01(seed + s * 29.3f) - 0.5f) * 4.2f + (v == 3 ? 2.2f : 0f);
                float yTop = pc - colH * (0.85f + 0.22f * Hash01(seed + s * 17.1f));
                float yBot = pc + colH * (0.85f + 0.22f * Hash01(seed + s * 23.9f));
                float thick = 1.45f + 1.10f * (1f - MathF.Abs(frac));
                float strA = 0.68f + 0.28f * (1f - MathF.Abs(frac));

                float xm1 = xBase + tilt * 0.30f + (Hash01(seed + s * 7.3f) - 0.5f) * 2.2f;
                float xm2 = xBase - tilt * 0.20f + (Hash01(seed + s * 11.9f) - 0.5f) * 2.2f;
                float ym1 = MathHelper.Lerp(yTop, yBot, 0.35f);
                float ym2 = MathHelper.Lerp(yTop, yBot, 0.70f);
                StampSketchSegment(pupBuf, ps, ps, xBase - tilt * 0.4f, yTop, xm1, ym1, thick, strA, softness: 1.65f);
                StampSketchSegment(pupBuf, ps, ps, xm1, ym1, xm2, ym2, thick * 1.08f, strA, softness: 1.65f);
                StampSketchSegment(pupBuf, ps, ps, xm2, ym2, xBase + tilt * 0.4f, yBot, thick, strA, softness: 1.65f);
            }

            // 3 тонкие светлые процарапанные вертикальные нити внутри зрачка (создают живую глубину вместо чёрного пятна!)
            for (int f = 0; f < 3; f++)
            {
                float fx = pc + (f - 1) * (pRx * 0.34f) + (Hash01(seed + f * 17.3f) - 0.5f) * 2.5f;
                float fy0 = pc - pRy * (0.52f + 0.14f * Hash01(seed + f * 7.7f));
                float fy1 = pc + pRy * (0.48f + 0.14f * Hash01(seed + f * 11.1f));
                StampSketchSegment(scratchBuf, ps, ps, fx, fy0, fx + (v == 3 ? 2.5f : 0f), fy1, 0.85f, 0.58f, softness: 1.25f);
            }

            var pupColors = new Color[ps * ps];
            for (int i = 0; i < pupBuf.Length; i++)
            {
                float a = pupBuf[i];
                if (a <= 0.01f) continue;
                float scLight = Math.Clamp(scratchBuf[i] * a, 0f, 1f);
                float lum = MathHelper.Lerp(0.025f, 0.62f, scLight);
                byte c = (byte)Math.Clamp((int)(lum * 255f * a), 0, 255);
                byte alpha = (byte)Math.Clamp((int)(a * 255f), 0, 255);
                pupColors[i] = new Color(c, c, c, alpha);
            }
            var pTex = new Texture2D(gd, ps, ps);
            pTex.SetData(pupColors);
            _despSketchEyePupilTex[v] = pTex;
        }
    }

    /// <summary>
    /// Рисует скетчевый чёрно-тушевый глаз сущности (4 варианта × зеркало = 8 уникальных силуэтов!).
    /// `innerVeilAlpha > 0` добавляет мягкую белую подложку строго внутри глаза для идеальной читаемости поверх тёмной 3D-паутины.
    /// </summary>
    private static void DrawNaturalBlackEye(
        SpriteBatch sb,
        Vector2 center,
        float scale,
        float tiltRad,
        Vector2 lookTargetScreen,
        float alpha,
        float openRatio = 1f,
        int variant = 0,
        bool flipHorizontal = false,
        float innerVeilAlpha = 0f)
    {
        if (alpha <= 0.015f || scale <= 0.04f || openRatio <= 0.04f)
            return;

        EnsureNaturalEyeTextures();
        int vIdx = ((variant % SketchEyeVariantCount) + SketchEyeVariantCount) % SketchEyeVariantCount;
        Texture2D outlineTex = _despSketchEyeOutlineTex![vIdx];
        Texture2D pupilTex = _despSketchEyePupilTex![vIdx];
        Texture2D veilTex = _despSketchEyeInnerVeilTex![vIdx];

        float a = Math.Clamp(alpha, 0f, 1f);
        float openY = Math.Clamp(openRatio, 0.06f, 1.15f);
        SpriteEffects fx = flipHorizontal ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        // Аккуратный масштаб (88×53 px при scale = 1.0 — выразительно, но не гигантские блины!)
        float eyeW = 88f * scale;
        float eyeH = 53f * scale * openY;
        Vector2 eyeScale = new(eyeW / outlineTex.Width, eyeH / outlineTex.Height);
        Vector2 eyeOrig = new(outlineTex.Width * 0.5f, outlineTex.Height * 0.5f);

        Vector2 worldDelta = lookTargetScreen - center;
        float dist = worldDelta.Length();
        Vector2 localDir = dist > 2f ? (worldDelta / dist).RotatedBy(-tiltRad) : Vector2.Zero;
        float lookFrac = Math.Clamp(dist / 290f, 0f, 1f);
        Vector2 localOffset = new(
            localDir.X * (eyeW * 0.115f * lookFrac),
            localDir.Y * (eyeH * 0.055f * lookFrac)
        );
        Vector2 pupilScreenPos = center + localOffset.RotatedBy(tiltRad);

        float pupilDiam = Math.Min(eyeW * 0.50f, eyeH * 0.68f);
        Vector2 pupilScale = new(pupilDiam / pupilTex.Width, pupilDiam / pupilTex.Height);
        Vector2 pupilOrig = new(pupilTex.Width * 0.5f, pupilTex.Height * 0.5f);

        // 0. Мягкая дымчатая тень-вживление в туман червоточины (убирает эффект «наклейки»!)
        if (innerVeilAlpha > 0.01f)
        {
            Texture2D bloom = SoftBloomCircle;
            sb.Draw(bloom, center, null, Surface(new Color(14, 15, 20), a * 0.24f),
                tiltRad, bloom.Size() * 0.5f, new Vector2((eyeW * 1.48f) / bloom.Width, (eyeH * 1.55f) / bloom.Height), SpriteEffects.None, 0f);
            // Очень деликатная растушёванная светлая дымка в центре прорези (НЕ жёсткий белый стикер!)
            sb.Draw(veilTex, center, null, Color.White * (a * Math.Clamp(innerVeilAlpha, 0f, 0.52f)), tiltRad, eyeOrig, eyeScale, fx, 0f);
        }

        // 1. Процарапанный вертикальный угольный зрачок с живыми прожилками
        sb.Draw(pupilTex, pupilScreenPos, null, Color.White * a, tiltRad, pupilOrig, pupilScale, fx, 0f);

        // 2. Двухслойный угольно-тушевый скетчевый контур глаза
        sb.Draw(outlineTex, center, null, Color.White * a, tiltRad, eyeOrig, eyeScale, fx, 0f);
    }

    /// <summary>
    /// Вспышки скетчевых чёрных глаз на кристально-белом фоне перед Актом 2:
    /// - Большой разброс по Z-глубине и 3D-параллакс (`parallaxNorm / z`);
    /// - Волна 1: очень глубоко и мелко (z = 2.6..6.5);
    /// - Волна 2: ближе со средним разбросом (z = 1.45..4.5);
    /// - Волна 3: совсем близко + глубокий фон (z = 0.88..3.1)!
    /// </summary>
    public static void DrawDesperateWhiteEyeFlashOverlay(
        SpriteBatch sb,
        float flashAlpha,
        int flashWaveIndex,
        Vector2 parallaxNorm,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || flashAlpha <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float a = Math.Clamp(flashAlpha, 0f, 1f);
        Vector2 vpCenter = new(viewportWidth * 0.5f, viewportHeight * 0.5f);
        Vector2 focusPx = vpCenter + new Vector2(parallaxNorm.X * vpCenter.X, parallaxNorm.Y * vpCenter.Y);

        int wave = Math.Clamp(flashWaveIndex, 1, 3);
        // С каждой вспышкой глаза приближаются из далёкой глубины, сохраняя огромный разброс по Z!
        float zMin = wave switch { 1 => 2.55f, 2 => 1.45f, _ => 0.88f };
        float zMax = wave switch { 1 => 6.40f, 2 => 4.45f, _ => 3.10f };
        int eyeCount = wave switch { 1 => 22, 2 => 20, _ => 18 };

        // Сортируем от дальних к ближним через 3 глубинных прохода (дальние бледнее, ближние — жёсткая чёрная тушь!)
        for (int i = 0; i < eyeCount; i++)
        {
            float seed = i * 29.71f + wave * 53.3f;
            float depthFrac = i / (float)Math.Max(1, eyeCount - 1); // 0 = самый дальний, 1 = самый ближний
            float z = MathHelper.Lerp(zMax, zMin, MathF.Pow(depthFrac, 0.88f));
            float invZ = 1f / Math.Max(0.45f, z);

            float hx = Hash01(seed + 1.3f) * 2f - 1f;
            float hy = Hash01(seed + 4.7f) * 2f - 1f;

            // Реальный 3D-параллакс пропорционально 1 / z!
            Vector2 parallaxPx = -parallaxNorm * (128f * invZ);
            Vector2 pos = vpCenter + new Vector2(hx * vpCenter.X * 0.88f, hy * vpCenter.Y * 0.86f) + parallaxPx;
            if (pos.X < -120f || pos.X > viewportWidth + 120f || pos.Y < -120f || pos.Y > viewportHeight + 120f)
                continue;

            float scale = Math.Clamp(1.08f * invZ * (0.82f + 0.36f * Hash01(seed + 9.1f)), 0.16f, 1.32f);
            float tilt = (Hash01(seed + 13.7f) - 0.5f) * 0.42f;
            float depthAlpha = MathHelper.Lerp(0.32f, 0.98f, Math.Clamp((invZ - 0.14f) / 0.88f, 0f, 1f));
            float openRatio = 0.78f + 0.30f * Hash01(seed + 17.9f);
            int variant = (i + wave) & 3;
            bool flip = Hash01(seed + 23.3f) > 0.5f;

            DrawNaturalBlackEye(
                sb, pos, scale, tilt, focusPx,
                alpha: a * depthAlpha,
                openRatio: openRatio,
                variant: variant,
                flipHorizontal: flip,
                innerVeilAlpha: 0f
            );
        }
    }

    /// <summary>
    /// Рисует полноценный объёмный 3D-шейдер чёрной космической паутины (`MinaCosmicWebTunnel.fx`)
    /// с 3 глубинами параллакса, органическими филаментами и физическим обрывом перед чёрным порталом!
    /// </summary>
    private static bool DrawDesperateCosmicWebTunnelShader(
        SpriteBatch sb,
        in DesperateWormholeSnapshot snap,
        float bendScale,
        float opacity,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || viewportWidth < 1 || viewportHeight < 1)
            return false;

        if (GetShader(MinaCosmicWebTunnelAsset) is not { } shader)
            return false;

        shader.CurrentTechnique = shader.Techniques[0];
        shader.Parameters["uAspect"]?.SetValue(viewportWidth / (float)viewportHeight);
        shader.Parameters["uTime"]?.SetValue(snap.TunnelTime);
        shader.Parameters["uTravel"]?.SetValue(snap.TunnelTravelDist);
        shader.Parameters["uParallax"]?.SetValue(snap.PlayerNormPos);
        shader.Parameters["uBendScale"]?.SetValue(bendScale);
        shader.Parameters["uTubeSuction"]?.SetValue(Math.Clamp(snap.TubeSuction01, 0f, 1f));
        shader.Parameters["uHasFiniteEnd"]?.SetValue(snap.HasFiniteEnd ? 1f : 0f);
        shader.Parameters["uEndWorldZ"]?.SetValue(snap.WormholeEndWorldZ);
        shader.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));

        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            shader,
            Matrix.Identity
        );
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White);
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        return true;
    }

    /// <summary>
    /// Мягкое бесшовное релятивистское свечение по краям Гаргантюа (БЕЗ ломаных полигональных дуг и резких колец!).
    /// Настоящее оптическое искажение звёзд и туманности выполняет `RequestWorldSpaceWarp` + `MinaGargantuaBlackHole.fxb`.
    /// </summary>
    private static void DrawDesperateGargantuaHorizonLensing(
        SpriteBatch sb,
        Vector2 bhCenter,
        float gDiameter,
        float diskTilt,
        float time,
        float gProg,
        float dread,
        float op)
    {
        if (gDiameter <= 40f || op <= 0.01f)
            return;

        float lensing01 = Math.Clamp(0.24f + 0.76f * gProg + 0.22f * dread, 0f, 1.15f);
        Texture2D bloom = SoftBloomCircle;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        float pulse = 0.97f + 0.03f * MathF.Sin(time * 7.5f);

        // Тёплый янтарный и едва заметный ледяной доплеровский ореол (идеально гладкий SoftBloomCircle, 0 полос!)
        sb.Draw(bloom, bhCenter, null, Emission(new Color(255, 174, 108), 0.17f * lensing01 * op),
            diskTilt, bloomOrig, new Vector2((gDiameter * 2.35f * pulse) / bloom.Width, (gDiameter * 1.48f * pulse) / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, bhCenter, null, Emission(new Color(142, 206, 255), 0.09f * lensing01 * op),
            diskTilt + 0.12f, bloomOrig, new Vector2((gDiameter * 2.75f) / bloom.Width, (gDiameter * 1.95f) / bloom.Height), SpriteEffects.None, 0f);
    }

    // Единый детерминированный расчёт центра/диаметра/наклона Гаргантюа (совпадает до пикселя между Background и PostFx слоями!)
    private static void ComputeDesperateGargantuaMetrics(
        Vector2 vpCenter,
        float maxDim,
        float viewportHeight,
        float time,
        float gProg,
        float dread,
        float tubeSuction,
        out Vector2 bhCenter,
        out float gDiameter,
        out float diskTilt)
    {
        Vector2 gCenter = vpCenter + new Vector2(0f, -viewportHeight * 0.02f);
        float approachCurve = MathF.Pow(Math.Clamp(gProg, 0f, 1.15f), 1.48f);
        float bhTremor01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp((gProg - 0.30f) / 0.70f, 0f, 1f));
        float bhStep = MathF.Floor(time * 54f);
        float bhJitterMag = (2.5f + 34f * bhTremor01 * bhTremor01) * (0.45f + 0.55f * dread);
        Vector2 bhShakeOffset = new(
            (Hash01(bhStep * 13.7f + 1.1f) * 2f - 1f) * bhJitterMag,
            (Hash01(bhStep * 29.3f + 4.7f) * 2f - 1f) * bhJitterMag
        );
        bhCenter = gCenter + bhShakeOffset;

        float unstablePulse = 1f + (Hash01(bhStep * 7.9f + 2.3f) * 2f - 1f) * (0.055f * bhTremor01);
        // При втягивании в трубочку чёрная дыра слегка сжимается к оси воронки, усиливая эффект схлопывания гравитации!
        float tubePull = 1f - 0.22f * Math.Clamp(tubeSuction, 0f, 1f);
        gDiameter = MathHelper.Lerp(165f, maxDim * 1.28f, approachCurve) * unstablePulse * tubePull;
        diskTilt = -0.34f + MathF.Sin(time * 0.45f) * 0.035f
            + (Hash01(bhStep * 19.1f + 8.3f) * 2f - 1f) * (0.085f * bhTremor01 * bhTremor01);
    }

    /// <summary>
    /// Втягивает экранную точку к центру гравитационной трубочки (`tubeSuction01`: 0..1) —
    /// чем сильнее гравитация перед порталом, тем яростнее всё вокруг сходится в узкую трубу!
    /// </summary>
    private static Vector2 ApplyGravityTubePinch(Vector2 pos, Vector2 center, float maxDim, float tubeSuction01)
    {
        if (tubeSuction01 <= 0.005f)
            return pos;

        Vector2 d = pos - center;
        float r = d.Length();
        if (r <= 1f)
            return pos;

        float rNorm = r / Math.Max(1f, maxDim * 0.55f);
        // Нелинейное радиальное сжатие: края затягиваются к центру в трубочку!
        float pinch = MathF.Pow(rNorm, 1f + 0.85f * tubeSuction01) * (1f - 0.34f * tubeSuction01);
        return center + (d / r) * (pinch * maxDim * 0.55f);
    }

    /// <summary>
    /// ПРОХОД 1 АКТА 2 (BEFORE ScreenPostProcessSystem):
    /// Туманность `MinaDeepSky`, 26 размытых космических объектов, 30 созвездий, 320 гиперскоростных белых звёзд,
    /// дальние 3D-лазеры, 68 спидлайнов — на этот проход ложатся `BLACK+RED`, `INVERT`, `WHITE+BLACK` И `Fisheye`!
    /// Когда `!snap.GargantuaInPostFx` (приближение к белому порталу), Гаргантюа тоже рисуется здесь,
    /// чтобы её вместе со всем космосом втянуло в гравитационную трубочку вокруг нормального портала!
    /// </summary>
    public static void DrawDesperateCosmicBackgroundPass(
        SpriteBatch sb,
        float opacity,
        in DesperateAct2CosmicSnapshot snap,
        ReadOnlySpan<DesperateCosmicLaserSnapshot> lasers,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = snap.FlightTime;
        float gProg = Math.Clamp(snap.GargantuaApproach01, 0f, 1.15f);
        float dread = Math.Clamp(snap.Dread01, 0f, 1f);
        float tube = Math.Clamp(snap.TubeSuction01, 0f, 1f);
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        float maxDim = Math.Max(viewportWidth, viewportHeight);
        Vector2 gCenter = vpCenter + new Vector2(0f, -viewportHeight * 0.02f);
        Vector2 playerScreen = ProjectDesperateStarPoint(vpCenter, vpSize, snap.PlayerNormPos, snap.PlayerDepthZ);

        // 1. НАСТОЯЩИЙ ФОН-ТУМАННОСТЬ (`MinaDeepSky` / `RubyDeepSky`)!
        Viewport vp = Main.instance.GraphicsDevice.Viewport;
        Vector2 visibleSize = new(Main.screenWidth, Main.screenHeight);
        float fullOpenRadius = MathF.Sqrt(viewportWidth * viewportWidth + viewportHeight * viewportHeight) * 1.65f;
        bool drewDeepSky = DrawMinaDeepSky(
            sb,
            origin: gCenter,
            radius: fullOpenRadius,
            target: vp,
            visibleSize: visibleSize,
            playerPixel: playerScreen,
            stretch: 0.014f + 0.052f * dread + 0.095f * tube,
            ivory: false,
            opacity: op
        );
        if (!drewDeepSky)
        {
            DrawMinaVioletEclipseBackdrop(sb, op);
            DrawMinaVioletStarfield(sb, Matrix.Identity, op, beginEndBatch: false);
        }

        // 2. Космические объекты, 30 созвездий и 320 гиперскоростных белых звёзд (с боковым размытием и втягиванием в трубочку!)
        DrawDesperateCosmicObjectsAndStars(sb, vpCenter, vpSize, maxDim, time, dread, tube, op);

        // 3. Если сейчас НЕ дуотон/инверт, а приближение к белому порталу — Гаргантюа рисуется В СЦЕНЕ,
        //    чтобы экстремальный Fisheye + гравитация втягивали в трубочку и саму чёрную дыру!
        if (!snap.GargantuaInPostFx)
        {
            ComputeDesperateGargantuaMetrics(vpCenter, maxDim, viewportHeight, time, gProg, dread, tube,
                out Vector2 bhCenter, out float gDiameter, out float diskTilt);

            DrawDesperateGargantuaHorizonLensing(sb, bhCenter, gDiameter, diskTilt, time, Math.Min(1f, gProg), dread, op);
            DrawGargantuaSuctionField(sb, bhCenter, gDiameter, diskTilt, op * (0.48f + 0.52f * Math.Min(1f, gProg)), 0.90f + 0.55f * Math.Min(1f, gProg));
            DrawGargantuaBlackHole(sb, bhCenter, gDiameter, diskTilt, op, 1.15f + 2.25f * Math.Min(1f, gProg), 1.00f + 0.48f * Math.Min(1f, gProg), centerClear: 0f);
        }

        // 4. Дальние 3D-лазеры (тоже ловят вспышки BLACK+RED / INVERT / WHITE+BLACK!)
        if (lasers.Length > 0)
            DrawDesperateCosmicLasers(sb, vpCenter, vpSize, lasers, minZ: snap.PlayerDepthZ, maxZ: 12.0f, op, time, tube);

        // 5. 68 боковых спидлайнов гиперскорости Z + гравитационные линии втягивания в трубочку!
        DrawDesperateWarpSpeedlines(sb, vpCenter, vpSize, maxDim, time, dread, Math.Min(1f, gProg), tube, op);
    }

    /// <summary>
    /// ПРОХОД 2 АКТА 2 (`ModifyInterfaceLayers` index 0 — СТРОГО ПОСЛЕ ALL ScreenPostProcessSystem, ПОД HUD!):
    /// - Во время уворота от лазеров (`GargantuaInPostFx == true`): рисует ГАРГАНТЮА В ПОЛНОМ ЦВЕТЕ поверх
    ///   вспышек BLACK+RED, INVERT и WHITE+BLACK + звёзды Мины/игрока + ближние лазеры!
    /// - При приближении к белому порталу (`WhitePortalActive == true`): рисует СТОЯЧИЙ БЕЛЫЙ ПОРТАЛ
    ///   идеально прямым и неискажённым поверх втягивающейся в трубочку Вселенной!
    /// </summary>
    public static void DrawDesperateCosmicPostFxPass(
        SpriteBatch sb,
        float opacity,
        in DesperateAct2CosmicSnapshot snap,
        ReadOnlySpan<DesperateStarTrailPoint> minaTrail,
        ReadOnlySpan<DesperateStarTrailPoint> playerTrail,
        ReadOnlySpan<DesperateCosmicLaserSnapshot> lasers,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = snap.FlightTime;
        float gProg = Math.Clamp(snap.GargantuaApproach01, 0f, 1.15f);
        float dread = Math.Clamp(snap.Dread01, 0f, 1f);
        float tube = Math.Clamp(snap.TubeSuction01, 0f, 1f);
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        float maxDim = Math.Max(viewportWidth, viewportHeight);
        Vector2 playerScreen = ProjectDesperateStarPoint(vpCenter, vpSize, snap.PlayerNormPos, snap.PlayerDepthZ);

        float spinRad = snap.ScreenSpinRad;
        float spinZoom = Math.Max(1f, snap.ScreenSpinZoom);
        bool hasSpin = MathF.Abs(spinRad) > 0.0005f;

        // 1. Во время уворотов от лазеров (BLACK+RED / INVERT / WHITE+BLACK): ГАРГАНТЮА ОСТАЁТСЯ В ЦВЕТЕ
        //    и синхронно вращается по часовой стрелке вместе с экраном!
        if (snap.GargantuaInPostFx)
        {
            ComputeDesperateGargantuaMetrics(vpCenter, maxDim, viewportHeight, time, gProg, dread, tube,
                out Vector2 bhCenter, out float gDiameter, out float diskTilt);

            if (hasSpin)
            {
                bhCenter = vpCenter + (bhCenter - vpCenter).RotatedBy(spinRad) * spinZoom;
                gDiameter *= MathHelper.Lerp(1f, spinZoom, 0.72f);
                diskTilt += spinRad;
            }

            DrawDesperateGargantuaHorizonLensing(sb, bhCenter, gDiameter, diskTilt, time, Math.Min(1f, gProg), dread, op);
            DrawGargantuaSuctionField(sb, bhCenter, gDiameter, diskTilt, op * (0.48f + 0.52f * Math.Min(1f, gProg)), 0.90f + 0.55f * Math.Min(1f, gProg));
            DrawGargantuaBlackHole(sb, bhCenter, gDiameter, diskTilt, op, 1.15f + 2.25f * Math.Min(1f, gProg), 1.00f + 0.48f * Math.Min(1f, gProg), centerClear: 0f);
        }

        // 2. Алая звезда Мины с длинным хвостом
        if (snap.MinaVisible)
        {
            DrawDesperateZStarAndTrail(
                sb, vpCenter, vpSize,
                snap.MinaNormPos, snap.MinaDepthZ,
                minaTrail,
                outerColor: new Color(255, 24, 62),
                midColor: new Color(255, 118, 86),
                coreColor: Color.White,
                opacity: op,
                time: time
            );
        }

        // 3. Алая вспышка исчезновения Мины
        if (snap.MinaVanishFlash01 > 0.01f)
        {
            Texture2D bloom = SoftBloomCircle;
            Texture2D shock = SoftShockwaveRing;
            Vector2 bloomOrig = bloom.Size() * 0.5f;
            Vector2 shockOrig = shock.Size() * 0.5f;

            float vf = Math.Clamp(snap.MinaVanishFlash01, 0f, 1f);
            Vector2 mSc = ProjectDesperateStarPoint(vpCenter, vpSize, snap.MinaNormPos, snap.MinaDepthZ);
            float vDiam = MathHelper.Lerp(540f, 60f, vf);
            sb.Draw(bloom, mSc, null, Emission(new Color(255, 22, 58), 0.92f * vf * op),
                0f, bloomOrig, (vDiam * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, mSc, null, Emission(new Color(255, 198, 152), 0.96f * vf * op),
                time * 4f, shockOrig, vDiam / shock.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(
                screenPos: mSc,
                forwardRotation: 0f,
                progress: 1f - vf,
                maxLengthPx: 520f,
                maxThicknessPx: 32f * vf,
                darkColor: new Color(24, 2, 10),
                glowColor: new Color(255, 24, 62),
                coreColor: Color.White,
                opacity: vf * op,
                crossRatio: 0.95f
            );
        }

        // 4. СТОЯЧИЙ БЕЛЫЙ ПОРТАЛ — РИСУЕТСЯ В POST-FX СЛОЕ, ОСТАЁТСЯ АБСОЛЮТНО НОРМАЛЬНЫМ И НЕИСКАЖЁННЫМ,
        //    ПОКА ВЕСЬ ЭКРАН ЗА НИМ ВТЯГИВАЕТСЯ В ТРУБОЧКУ!
        if (snap.WhitePortalActive && snap.WhitePortalZ > 0.04f)
        {
            DrawDesperateStandingPortal(
                sb, vpCenter, vpSize,
                depthZ: snap.WhitePortalZ,
                approachProgress01: snap.WhitePortalProgress01,
                isWhitePortal: true,
                lookTargetScreen: playerScreen,
                opacity: op,
                time: time,
                viewportWidth: viewportWidth,
                viewportHeight: viewportHeight
            );
        }

        // 5. Синяя звезда игрока с длинным хвостом + кольцо филигранного уворота
        DrawDesperateZStarAndTrail(
            sb, vpCenter, vpSize,
            snap.PlayerNormPos, snap.PlayerDepthZ,
            playerTrail,
            outerColor: new Color(18, 118, 255),
            midColor: new Color(82, 222, 255),
            coreColor: Color.White,
            opacity: op,
            time: time,
            rollOffsetRad: snap.PlayerRollAngle
        );

        if (snap.PlayerDodgeFlash01 > 0.02f)
        {
            Texture2D shock = SoftShockwaveRing;
            Texture2D bloom = SoftBloomCircle;
            float df = Math.Clamp(snap.PlayerDodgeFlash01, 0f, 1f);
            float ease = 1f - df;
            float ringD = MathHelper.Lerp(32f, 210f, ease);
            sb.Draw(bloom, playerScreen, null, Emission(new Color(72, 228, 255), 0.55f * df * op),
                0f, bloom.Size() * 0.5f, (ringD * 0.90f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, playerScreen, null, Emission(Color.White, 0.92f * df * op),
                time * 6f, shock.Size() * 0.5f, ringD / shock.Width, SpriteEffects.None, 0f);
        }

        // 6. Ближние 3D-лазеры, пролетающие ПЕРЕД синей звездой (синхронно вращаются по часовой стрелке с экраном!)
        if (lasers.Length > 0)
            DrawDesperateCosmicLasers(sb, vpCenter, vpSize, lasers, minZ: 0.08f, maxZ: snap.PlayerDepthZ, op, time, tube, spinRad);
    }

    private static void DrawDesperateCosmicObjectsAndStars(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        float maxDim,
        float time,
        float dread,
        float tubeSuction,
        float op)
    {
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D swirl = SoftVortexSwirl;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 swirlOrig = swirl.Size() * 0.5f;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float speedBoost = 1.0f + 0.95f * dread + 1.20f * tubeSuction;

        // A0. УЖЕ ИМЕЮЩИЕСЯ В МОДЕ ПЛАНЕТЫ (`DrawSolarPlanetSphere` / `SolarPlanetFireball.fx` + кольца Сатурна!)
        //     стремительно мелькают ПО КРАЯМ ЭКРАНА с мощным радиальным блюром скорости!
        const int planetCount = 8;
        for (int pIdx = 0; pIdx < planetCount; pIdx++)
        {
            float pSeed = pIdx * 61.7f + 9.3f;
            float pSpeed = (0.58f + 0.28f * Hash01(pSeed + 1.1f)) * speedBoost;
            float zFrac = 1f - ((time * pSpeed + pIdx / (float)planetCount) % 1f);
            float z = 0.24f + zFrac * 3.85f;
            float invZ = 1f / z;

            // Строго по краям экрана (периферийный пояс 0.90..1.52 -> эффектно пролетают слева, справа, сверху и снизу!)
            float ang = (pIdx * (MathHelper.TwoPi / planetCount)) + (Hash01(pSeed + 2.3f) - 0.5f) * 0.45f;
            float ringR = 0.90f + 0.58f * Hash01(pSeed + 3.7f);
            Vector2 radDir = ang.ToRotationVector2();
            Vector2 sc = ApplyGravityTubePinch(vpCenter + radDir * (ringR * maxDim * 0.44f * invZ), vpCenter, maxDim, tubeSuction);
            if (sc.X < -340f || sc.X > vpSize.X + 340f || sc.Y < -340f || sc.Y > vpSize.Y + 340f)
                continue;

            float env = MathHelper.SmoothStep(0f, 1f, Math.Clamp((4.0f - z) / 1.1f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.24f) / 0.20f, 0f, 1f)) * op;
            if (env <= 0.02f) continue;

            float planetDiam = Math.Clamp((58f + 42f * Hash01(pSeed + 5.1f)) * invZ, 18f, 265f);
            float radialDistNorm = Vector2.Distance(sc, vpCenter) / Math.Max(1f, maxDim * 0.44f);
            float smearPx = Math.Clamp(planetDiam * (0.85f + 0.95f * radialDistNorm) * (0.75f + 0.85f * dread + 1.1f * tubeSuction), 24f, 420f);
            float radRot = radDir.ToRotation();

            // 4 выразительные палитры планет (огненная солнечная, ледяной сапфировый гигант, багровая расколотая, аметистово-золотой газовый гигант)
            Color crustCol, magmaCol, coreCol, ringCol;
            switch (pIdx & 3)
            {
                case 0:
                    crustCol = new Color(36, 12, 8);
                    magmaCol = new Color(255, 118, 32);
                    coreCol = new Color(255, 242, 186);
                    ringCol = new Color(255, 178, 108);
                    break;
                case 1:
                    crustCol = new Color(10, 26, 68);
                    magmaCol = new Color(36, 158, 255);
                    coreCol = new Color(214, 248, 255);
                    ringCol = new Color(142, 224, 255);
                    break;
                case 2:
                    crustCol = new Color(24, 6, 18);
                    magmaCol = new Color(218, 24, 68);
                    coreCol = new Color(255, 198, 206);
                    ringCol = new Color(255, 96, 134);
                    break;
                default:
                    crustCol = new Color(28, 14, 52);
                    magmaCol = new Color(164, 72, 232);
                    coreCol = new Color(255, 218, 154);
                    ringCol = new Color(235, 198, 142);
                    break;
            }

            // 1. Сильный многошаговый радиальный motion-blur шлейф ЗА планетой!
            sb.Draw(ribbon, sc - radDir * (smearPx * 0.72f), null, Emission(magmaCol, 0.34f * env),
                radRot, ribOrig, new Vector2((smearPx * 1.65f) / ribbon.Width, (planetDiam * 0.92f) / ribbon.Height), SpriteEffects.None, 0f);
            for (int tap = 3; tap >= 1; tap--)
            {
                float tapF = tap / 3f;
                Vector2 tapPos = sc - radDir * (smearPx * tapF * 0.62f);
                sb.Draw(bloom, tapPos, null, Emission(magmaCol, (0.28f * (1f - tapF * 0.58f)) * env),
                    radRot, bloomOrig, new Vector2((planetDiam * (1.25f + 0.55f * tapF)) / bloom.Width, (planetDiam * 0.96f) / bloom.Height), SpriteEffects.None, 0f);
            }

            // 2. Сама 3D-планета через существующий шейдер `EffectDrawing.DrawSolarPlanetSphere` (`SolarPlanetFireball.fx`)!
            DrawSolarPlanetSphere(
                sb: sb,
                worldCenter: sc + Main.screenPosition,
                diameterPx: planetDiam,
                charge: 0.38f + 0.42f * Hash01(pSeed + 7.9f),
                seed: pSeed,
                crustColor: crustCol,
                magmaColor: magmaCol,
                coreColor: coreCol,
                opacity: env * 0.92f,
                transformMatrix: Matrix.Identity
            );

            // Восстанавливаем LinearClamp + CullNone после DrawSolarPlanetSphere
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);

            // 3. Планетарные кольца (для половины планет — эффект пролёта мимо газовых гигантов на гиперскорости!)
            if ((pIdx & 1) == 1)
            {
                Texture2D shock = SoftShockwaveRing;
                Vector2 shockOrig = shock.Size() * 0.5f;
                float ringTilt = (Hash01(pSeed + 11.3f) - 0.5f) * 1.2f;
                sb.Draw(shock, sc, null, Emission(ringCol, 0.62f * env), ringTilt, shockOrig,
                    new Vector2((planetDiam * 2.15f) / shock.Width, (planetDiam * 0.52f) / shock.Height), SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(Color.White, 0.42f * env), ringTilt, shockOrig,
                    new Vector2((planetDiam * 1.78f) / shock.Width, (planetDiam * 0.40f) / shock.Height), SpriteEffects.None, 0f);
            }
        }

        // A. 26 космических объектов с мощным боковым радиальным размытием и втягиванием в трубочку
        const int cosmicObjCount = 26;
        for (int i = 0; i < cosmicObjCount; i++)
        {
            float seed = i * 37.9f + 4.3f;
            float baseSpeed = (0.72f + 0.42f * Hash01(seed + 1f)) * speedBoost;
            float zFrac = 1f - ((time * baseSpeed + i / (float)cosmicObjCount) % 1f);
            float z = 0.22f + zFrac * 4.2f;
            float invZ = 1f / z;

            float ang = Hash01(seed + 2f) * MathHelper.TwoPi;
            float ringR = (i % 2 == 0)
                ? (0.48f + 0.44f * Hash01(seed + 3f))
                : (0.88f + 0.68f * Hash01(seed + 3f));
            Vector2 radDir = ang.ToRotationVector2();
            Vector2 sc = ApplyGravityTubePinch(vpCenter + radDir * (ringR * maxDim * 0.42f * invZ), vpCenter, maxDim, tubeSuction);
            if (sc.X < -320f || sc.X > vpSize.X + 320f || sc.Y < -320f || sc.Y > vpSize.Y + 320f)
                continue;

            float env = MathHelper.SmoothStep(0f, 1f, Math.Clamp((4.35f - z) / 1.3f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.22f) / 0.22f, 0f, 1f)) * op;
            if (env <= 0.015f) continue;

            float radialDistNorm = Vector2.Distance(sc, vpCenter) / Math.Max(1f, maxDim * 0.46f);
            float blurStrength = Math.Clamp(radialDistNorm * (0.55f + 0.65f * invZ) * (0.75f + 0.75f * dread + 1.25f * tubeSuction), 0.12f, 2.8f);
            float smearPx = Math.Clamp(56f * blurStrength, 10f, 320f);
            float radRot = radDir.ToRotation();

            int kind = i % 3;
            float objRot = Hash01(seed + 4f) * MathHelper.TwoPi + time * (kind == 0 ? 0.35f : 0.14f);
            if (kind == 0)
            {
                float gW = Math.Clamp(112f * invZ, 18f, 320f);
                float gH = gW * (0.34f + 0.18f * Hash01(seed + 5f));
                Color gCol = i % 2 == 0 ? new Color(185, 212, 255) : new Color(255, 178, 148);
                sb.Draw(ribbon, sc - radDir * (smearPx * 0.7f), null, Emission(gCol, 0.26f * env),
                    radRot, ribOrig, new Vector2((smearPx * 1.75f) / ribbon.Width, (gH * 0.95f) / ribbon.Height), SpriteEffects.None, 0f);
                for (int tap = 3; tap >= 0; tap--)
                {
                    float tapF = tap / 3f;
                    Vector2 tapPos = sc - radDir * (smearPx * tapF * 0.85f);
                    float tapA = MathHelper.Lerp(0.36f, 0.09f, tapF) * env;
                    sb.Draw(swirl, tapPos, null, Emission(gCol, tapA), objRot, swirlOrig,
                        new Vector2((gW * (1f + 0.28f * blurStrength)) / swirl.Width, gH / swirl.Height), SpriteEffects.None, 0f);
                }
                sb.Draw(bloom, sc, null, Emission(Color.White, 0.48f * env), radRot, bloomOrig,
                    new Vector2(((gW * 0.40f) + smearPx * 0.75f) / bloom.Width, (gH * 0.48f) / bloom.Height), SpriteEffects.None, 0f);
            }
            else if (kind == 1)
            {
                float nebSize = Math.Clamp(155f * invZ, 26f, 380f);
                Color nCol = i % 2 == 0 ? new Color(138, 62, 186) : new Color(214, 52, 92);
                sb.Draw(bloom, sc - radDir * (smearPx * 0.35f), null, Emission(nCol, 0.24f * env), radRot, bloomOrig,
                    new Vector2(((nebSize * 1.45f) + smearPx * 1.55f) / bloom.Width, (nebSize * 0.56f) / bloom.Height), SpriteEffects.None, 0f);
                MinaTellStroke(sb, sc - radDir * smearPx, sc + radDir * (smearPx * 0.35f),
                    Math.Clamp(2.2f * invZ, 1.2f, 5.5f), Emission(Color.White, 0.62f * env));
            }
            else
            {
                float shardW = Math.Clamp(34f * invZ, 6f, 94f);
                float shardH = shardW * 0.52f;
                for (int tap = 3; tap >= 1; tap--)
                {
                    float tapF = tap / 3f;
                    Vector2 tapPos = sc - radDir * (smearPx * tapF * 0.90f);
                    sb.Draw(diamond, tapPos, null, Emission(new Color(255, 192, 146), (0.34f * (1f - tapF * 0.65f)) * env),
                        radRot, diamOrig, new Vector2((shardW * (1.35f + blurStrength * 0.65f)) / diamond.Width, (shardH * 0.42f) / diamond.Height), SpriteEffects.None, 0f);
                }
                sb.Draw(diamond, sc, null, Surface(new Color(14, 10, 22), 0.88f * env), objRot, diamOrig,
                    new Vector2(shardW / diamond.Width, shardH / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, sc - radDir * (shardW * 0.16f), null,
                    Emission(new Color(255, 206, 152), 0.62f * env), radRot, diamOrig,
                    new Vector2((shardW * 0.90f + smearPx * 0.48f) / diamond.Width, (shardH * 0.32f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        // B. 30 3D-созвездий с радиальным размытием и втягиванием в трубочку
        const int constellCount = 30;
        for (int c = 0; c < constellCount; c++)
        {
            float cSeed = c * 29.3f + 7.1f;
            float speed = (0.92f + 0.48f * (c % 3)) * speedBoost;
            float zFrac = 1f - ((time * speed + c / (float)constellCount) % 1f);
            float z = 0.20f + zFrac * 4.10f;
            float invZ = 1f / z;

            float ang = Hash01(cSeed) * MathHelper.TwoPi;
            float ringR = (c % 2 == 0)
                ? (0.34f + 0.42f * Hash01(cSeed + 1.7f))
                : (0.80f + 0.64f * Hash01(cSeed + 1.7f));
            Vector2 radDir = ang.ToRotationVector2();
            Vector2 baseScreen = vpCenter + radDir * (ringR * maxDim * 0.40f * invZ);
            if (baseScreen.X < -320f || baseScreen.X > vpSize.X + 320f || baseScreen.Y < -320f || baseScreen.Y > vpSize.Y + 320f)
                continue;

            float fade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((4.25f - z) / 1.25f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.20f) / 0.18f, 0f, 1f)) * op;
            if (fade <= 0.02f) continue;

            int nodes = 5 + (c % 3);
            Color lineCol = (c % 3) switch
            {
                0 => new Color(214, 238, 255),
                1 => new Color(255, 212, 198),
                _ => new Color(172, 224, 255)
            };

            float smearLen = Math.Clamp(24f * invZ * (0.65f + 0.85f * dread + 1.30f * tubeSuction), 4f, 160f);
            Vector2 prevNode = Vector2.Zero;
            Vector2 firstNode = Vector2.Zero;
            for (int n = 0; n < nodes; n++)
            {
                float ox = (Hash01(cSeed + n * 5.13f) * 2f - 1f) * 78f * invZ;
                float oy = (Hash01(cSeed + n * 9.37f) * 2f - 1f) * 78f * invZ;
                Vector2 node = ApplyGravityTubePinch(baseScreen + new Vector2(ox, oy), vpCenter, maxDim, tubeSuction);
                Vector2 nodeRad = (node - vpCenter).SafeNormalize(radDir);

                if (n == 0) firstNode = node;
                else
                    MinaTellStroke(sb, prevNode, node, Math.Clamp(1.35f * invZ, 0.9f, 2.8f), Emission(lineCol, 0.56f * fade));

                if (n == 3 && (c & 1) == 0)
                    MinaTellStroke(sb, firstNode, node, Math.Clamp(1.05f * invZ, 0.8f, 2.2f), Emission(lineCol, 0.36f * fade));

                MinaTellStroke(sb, node - nodeRad * smearLen, node, Math.Clamp(1.8f * invZ, 1.0f, 4.2f), Emission(lineCol, 0.48f * fade));

                float starSz = Math.Clamp((7.5f + 4.5f * Hash01(cSeed + n * 13.7f)) * invZ, 3.2f, 22f);
                sb.Draw(bloom, node, null, Emission(lineCol, 0.38f * fade), 0f, bloomOrig, (starSz * 2.2f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, node, null, Emission(Color.White, 0.95f * fade), 0f, diamOrig, new Vector2(starSz / diamond.Width, (starSz * 0.32f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, node, null, Emission(Color.White, 0.95f * fade), MathHelper.PiOver2, diamOrig, new Vector2(starSz / diamond.Width, (starSz * 0.32f) / diamond.Height), SpriteEffects.None, 0f);
                prevNode = node;
            }
        }

        // C. 320 гиперскоростных белых звёзд с экстремальными шлейфами скорости Z
        const int whiteStarCount = 320;
        for (int i = 0; i < whiteStarCount; i++)
        {
            float seed = i * 13.71f + 2.3f;
            float speed = (1.75f + 2.15f * Hash01(seed + 1f)) * speedBoost;
            float zFrac = 1f - ((time * speed + Hash01(seed + 2f)) % 1f);
            float z = 0.11f + zFrac * 4.20f;
            float invZ = 1f / z;

            float ang = Hash01(seed + 3f) * MathHelper.TwoPi;
            float rad = (i % 9 < 5)
                ? (0.82f + 0.78f * Hash01(seed + 4f))
                : (0.16f + 0.72f * Hash01(seed + 4f));
            Vector2 dir = ang.ToRotationVector2();
            float spreadPx = rad * maxDim * 0.44f;
            Vector2 pCur = ApplyGravityTubePinch(vpCenter + dir * (spreadPx * invZ), vpCenter, maxDim, tubeSuction);
            if (pCur.X < -160f || pCur.X > vpSize.X + 160f || pCur.Y < -160f || pCur.Y > vpSize.Y + 160f)
                continue;

            float a = MathHelper.SmoothStep(0f, 1f, Math.Clamp((4.3f - z) / 1.4f, 0f, 1f)) * op;
            if (a <= 0.02f) continue;

            if (z < 2.85f || tubeSuction > 0.08f)
            {
                float streakStep = 0.30f + 0.34f * dread + 0.58f * tubeSuction;
                Vector2 pPrev = ApplyGravityTubePinch(vpCenter + dir * (spreadPx / (z + streakStep)), vpCenter, maxDim, tubeSuction);
                float w = Math.Clamp(1.1f + 2.2f / z, 1.0f, 4.4f);
                MinaTellStroke(sb, pPrev, pCur, w * 1.9f, Emission(new Color(172, 224, 255), 0.34f * a));
                MinaTellStroke(sb, pPrev, pCur, w, Emission(Color.White, 0.92f * a));
            }

            float sz = Math.Clamp((3.5f + 4.5f * Hash01(seed + 5f)) * invZ, 1.8f, 14f);
            sb.Draw(bloom, pCur, null, Emission(Color.White, 0.76f * a), 0f, bloomOrig, (sz * 1.8f) / bloom.Width, SpriteEffects.None, 0f);
        }
    }

    private static void DrawDesperateWarpSpeedlines(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        float maxDim,
        float time,
        float dread,
        float gProg,
        float tubeSuction,
        float op)
    {
        Texture2D ray = ElongatedNeedleRay;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        float intensity = Math.Clamp(0.45f + 0.55f * gProg + 0.35f * dread + 0.65f * tubeSuction, 0f, 1.45f) * op;
        if (intensity <= 0.02f)
            return;

        int lineCount = tubeSuction > 0.05f ? 92 : 68;
        for (int i = 0; i < lineCount; i++)
        {
            float seed = i * 47.13f + 3.7f;
            float ang = (i / (float)lineCount) * MathHelper.TwoPi + (Hash01(seed) - 0.5f) * 0.09f;
            float cycle = (time * (3.6f + 2.8f * Hash01(seed + 1.3f) + 2.5f * dread + 4.5f * tubeSuction) + Hash01(seed + 2.7f)) % 1f;
            Vector2 dir = ang.ToRotationVector2();

            // При втягивании в трубочку линии тянутся гораздо глубже к самому порталу!
            float minR = MathHelper.Lerp(0.32f, 0.14f, tubeSuction);
            float maxR = MathHelper.Lerp(0.56f, 0.44f, tubeSuction);
            float innerR = maxDim * MathHelper.Lerp(minR, maxR, Hash01(seed + 4.1f)) * (0.76f + 0.55f * cycle);
            float lineLen = maxDim * (0.20f + 0.30f * Hash01(seed + 5.9f)) * (0.80f + 0.70f * dread + 0.85f * tubeSuction);
            float lineThick = MathHelper.Lerp(1.6f, 6.4f, Hash01(seed + 7.3f)) * (0.75f + 0.55f * dread + 0.45f * tubeSuction);
            float fade = MathF.Sin(cycle * MathHelper.Pi) * intensity;
            if (fade <= 0.02f) continue;

            Vector2 startPos = vpCenter + dir * innerR;
            Color c = (i % 7 == 0)
                ? new Color(255, 148, 128)
                : (i % 5 == 0 ? new Color(118, 224, 255) : Color.White);
            sb.Draw(ray, startPos, null, Emission(c, 0.46f * fade),
                ang, rayOrig, new Vector2(lineLen / ray.Width, lineThick / ray.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawDesperateCosmicLasers(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        ReadOnlySpan<DesperateCosmicLaserSnapshot> lasers,
        float minZ,
        float maxZ,
        float op,
        float time,
        float tubeSuction,
        float spinRad = 0f)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        float maxDim = Math.Max(vpSize.X, vpSize.Y);
        float diagLen = MathF.Sqrt(vpSize.X * vpSize.X + vpSize.Y * vpSize.Y) * 1.45f;

        for (int i = 0; i < lasers.Length; i++)
        {
            ref readonly DesperateCosmicLaserSnapshot l = ref lasers[i];
            if (l.DepthZ < minZ || l.DepthZ >= maxZ)
                continue;

            float z = Math.Max(0.09f, l.DepthZ);
            float invZ = 1f / z;

            float farFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((9.6f - z) / 2.2f, 0f, 1f));
            float nearFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.09f) / 0.14f, 0f, 1f));
            float a = farFade * nearFade * op;
            if (a <= 0.02f)
                continue;

            Vector2 anchorSc = ApplyGravityTubePinch(ProjectDesperateStarPoint(vpCenter, vpSize, l.AnchorNorm, z), vpCenter, maxDim, tubeSuction * 0.65f);
            Vector2 dir = l.Dir2D.SafeNormalize(Vector2.UnitX);
            if (MathF.Abs(spinRad) > 0.0005f)
            {
                anchorSc = vpCenter + (anchorSc - vpCenter).RotatedBy(spinRad);
                dir = dir.RotatedBy(spinRad);
            }
            float rot = dir.ToRotation();
            Vector2 pA = anchorSc - dir * (diagLen * 0.5f);

            float coreW = Math.Clamp(11.5f * l.ThicknessScale * invZ, 2.2f, 52f);

            Color outerCol = l.Kind switch
            {
                1 => new Color(255, 132, 36),
                2 => new Color(255, 22, 86),
                _ => new Color(255, 24, 52)
            };
            Color midCol = l.Kind == 1 ? new Color(255, 220, 128) : new Color(255, 118, 146);

            sb.Draw(ribbon, pA, null, Emission(outerCol, 0.58f * a),
                rot, ribOrig, new Vector2(diagLen / ribbon.Width, (coreW * 4.2f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, pA, null, Emission(midCol, 0.84f * a),
                rot, ribOrig, new Vector2(diagLen / ribbon.Width, (coreW * 1.75f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, pA, null, Emission(Color.White, 0.98f * a),
                rot, rayOrig, new Vector2(diagLen / ray.Width, (coreW * 0.58f) / ray.Height), SpriteEffects.None, 0f);

            if (z < 3.4f)
            {
                sb.Draw(bloom, anchorSc, null, Emission(outerCol, 0.44f * a),
                    0f, bloomOrig, (coreW * 5.2f) / bloom.Width, SpriteEffects.None, 0f);
            }
            if (z < 2.2f && a > 0.25f)
            {
                Vector2 lStart = anchorSc - dir * Math.Min(420f, diagLen * 0.35f);
                Vector2 lEnd = anchorSc + dir * Math.Min(420f, diagLen * 0.35f);
                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: lStart,
                    endScreenPos: lEnd,
                    seed: MathF.Floor(time * 28f) * 3.7f + l.Seed,
                    thicknessPx: Math.Clamp(1.6f * invZ, 1.2f, 4.2f),
                    maxDisplacementPx: Math.Clamp(14f * invZ, 6f, 28f),
                    opacity: 0.72f * a,
                    darkShadowColor: new Color(24, 4, 12),
                    primaryGlowColor: outerCol,
                    coreColor: Color.White,
                    spawnBranches: false
                );
            }
        }
    }

    /// <summary>
    /// Акт 3 Часть 1 (SCENE / FOREGROUND PASS — БЕЗ ДЕРЕВЬЕВ TERRARIA!):
    /// Кристально-белый фон + МАССИВНАЯ ЧЁРНАЯ КОСМИЧЕСКАЯ ПАУТИНА НА ФОНЕ В 3 СЛОЯХ ПАРАЛЛАКСА
    /// (как в симуляции крупномасштабной структуры Вселенной, только угольно-чёрная!) +
    /// редкие глубокие глифы + 3D-труба демонических глаз (только зрачок +20% без радужки, тонкие веки!) +
    /// сильнейшее втягивание экрана в трубочку при приближении к стоячему чёрному порталу!
    /// </summary>
    public static void DrawDesperateEyesWormholePass(
        SpriteBatch sb,
        float opacity,
        in DesperateWormholeSnapshot snap,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        EnsurePhase3VoidGlyphField();

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = snap.TunnelTime;
        float travelDist = snap.TunnelTravelDist;
        float tube = Math.Clamp(snap.TubeSuction01, 0f, 1f);
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        float maxDim = Math.Max(viewportWidth, viewportHeight);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        float bendScale = (snap.HasFiniteEnd ? Math.Clamp(snap.BlackPortalZ / 3.2f, 0f, 1f) : 1f) * (1f - 0.65f * tube);

        // 1 & 2. КРИСТАЛЬНО-БЕЛАЯ ЧЕРВОТОЧИНА + ОБЪЁМНЫЙ 3D-ШЕЙДЕР ЧЁРНОЙ КОСМИЧЕСКОЙ ПАУТИНЫ
        //        (3 цилиндрических слоя глубины, живой параллакс, филаменты и сверхскопления, физический конец!)
        if (!DrawDesperateCosmicWebTunnelShader(sb, in snap, bendScale, op, viewportWidth, viewportHeight))
        {
            // Безопасный fallback, пока .fx не скомпилирован через easyXNB
            sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White * op);
        }

        Vector2 playerScreen = ProjectDesperateStarPoint(vpCenter, vpSize, snap.PlayerNormPos, snap.PlayerDepthZ);

        Vector2 TunnelCurve(float z)
        {
            return new Vector2(
                MathF.Sin(time * 1.9f + z * 0.55f) * 26f * Math.Min(z, 6f) * bendScale,
                MathF.Cos(time * 1.6f + z * 0.48f) * 20f * Math.Min(z, 6f) * bendScale
            );
        }

        // 3. 3D-ТРУБА ИЗ ДЕМОНИЧЕСКИХ ГЛАЗ + РЕДКИЕ ГЛУБОКИЕ ГЛИФЫ
        //    Кольца физически обрываются у `WormholeEndWorldZ`, а при входе в чёрный портал
        //    сильнейшее гравитационное натяжение втягивает все кольца и глаза в узкую трубочку!
        // Естественные, редкие, атмосферно вживлённые в туман глаза:
        // - maxVisibleZ = 7.4f -> НОЛЬ роящихся мелких чёрных точек-блох в ярком белом центре!
        // - Всего 2–3 выразительных глаза на срез (макс. ~8–10 на экране) по внешним тёмным стенкам паутины!
        // - Глаза плавно ПРОЯВЛЯЮТСЯ и РАСКРЫВАЮТ ВЕКИ из дымки, провожают звезду и уходят за край!
        const float ringSpacing = 1.65f;
        const float maxVisibleZ = 7.40f;
        const float minVisibleZ = 0.38f;
        int glyphLibCount = AbyssGlyphs.Length;

        int firstRingIdx = (int)MathF.Ceiling((travelDist + minVisibleZ) / ringSpacing);
        float farLimitWorldZ = snap.HasFiniteEnd
            ? Math.Min(travelDist + maxVisibleZ, snap.WormholeEndWorldZ - 0.25f)
            : (travelDist + maxVisibleZ);
        int lastRingIdx = (int)MathF.Floor(farLimitWorldZ / ringSpacing);

        for (int k = lastRingIdx; k >= firstRingIdx; k--)
        {
            float ringWorldZ = k * ringSpacing;
            float z = ringWorldZ - travelDist;
            if (z < minVisibleZ || z > maxVisibleZ)
                continue;

            float persp = 1.55f / (z + 0.34f);
            float tubePull = 1f - 0.34f * tube;
            float ringRadiusX = maxDim * 0.38f * persp * tubePull;
            float ringRadiusY = maxDim * 0.31f * persp * tubePull;

            // Плавнейшее проявление из белого тумана глубины (никаких резких мелких точек в центре!)
            float farFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((maxVisibleZ - z) / 3.4f, 0f, 1f));
            float nearFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - minVisibleZ) / 0.38f, 0f, 1f));
            float depthFade = farFade * nearFade;
            if (depthFade <= 0.02f)
                continue;

            // Редкие глубокие глифы за стенкой глаз в той же 3D-перспективе с параллаксом!
            if (z > 0.85f)
            {
                float glyphZ = z + 0.55f;
                float gPersp = 1.55f / (glyphZ + 0.34f);
                Vector2 gCenter = vpCenter + TunnelCurve(glyphZ) - snap.PlayerNormPos * (92f * gPersp);
                float gRadX = maxDim * 0.44f * gPersp * tubePull;
                float gRadY = maxDim * 0.36f * gPersp * tubePull;
                float gScale = Math.Clamp(3.10f * gPersp, 0.55f, 4.4f);
                float gStroke = Math.Clamp(1.60f * gPersp, 0.85f, 2.6f);
                float gAlpha = depthFade * 0.52f * op;

                for (int gi = 0; gi < 2; gi++)
                {
                    float gSeed = k * 17.3f + gi * 41.9f;
                    float gAng = (gi * MathHelper.Pi) + Hash01(gSeed) * 1.45f + k * 0.61f;
                    Vector2 gPos = ApplyGravityTubePinch(gCenter + new Vector2(MathF.Cos(gAng) * gRadX, MathF.Sin(gAng) * gRadY), vpCenter, maxDim, tube * 0.65f);
                    if (gPos.X < -160f || gPos.X > viewportWidth + 160f || gPos.Y < -160f || gPos.Y > viewportHeight + 160f)
                        continue;

                    int glyphIdx = ((int)(Hash01(gSeed + 5.1f) * glyphLibCount)) % glyphLibCount;
                    float gRot = gAng + MathHelper.PiOver2 + MathF.Sin(time * 0.5f + gSeed) * 0.10f;
                    DrawDesperateWhiteBgGlyphStrokes(
                        sb, gPos, glyphIdx, gScale,
                        MathF.Cos(gRot), MathF.Sin(gRot),
                        gStroke, new Color(20, 22, 30), gAlpha, azureFlash: 0f
                    );
                }
            }

            // 2–3 естественных глаза на срез, выходящих прямо из тёмных ветвей паутины!
            int eyeCountHere = 2 + ((k + (int)(Hash01(k * 13.1f) * 2f)) & 1);
            for (int e = 0; e < eyeCountHere; e++)
            {
                float eSeed = k * 43.17f + e * 29.73f;
                // Неравномерный угол + иногда жуткая пара глаз чуть сбоку друг от друга (как в референсе!)
                bool pairUp = (e == eyeCountHere - 1) && eyeCountHere == 3 && Hash01(eSeed + 1.1f) < 0.36f;
                float ang = pairUp
                    ? (Hash01(k * 43.17f) * MathHelper.TwoPi + (Hash01(eSeed + 2.3f) > 0.5f ? 0.32f : -0.32f))
                    : ((e / (float)eyeCountHere) * MathHelper.TwoPi + Hash01(eSeed + 2.3f) * 1.65f + k * 0.89f);

                // Размещаем на среднем/внешнем поясе туннеля (0.94..1.38) — строго в области тёмной паутины!
                float radJitter = 0.94f + 0.44f * Hash01(eSeed + 4.1f);
                float eyeLocalPersp = persp * (0.88f + 0.24f * Hash01(eSeed + 5.7f));
                Vector2 eyePar = -snap.PlayerNormPos * (128f * eyeLocalPersp);
                Vector2 rawEyePos = vpCenter + TunnelCurve(z) + eyePar
                    + new Vector2(MathF.Cos(ang) * ringRadiusX * radJitter, MathF.Sin(ang) * ringRadiusY * radJitter);
                Vector2 eyePos = ApplyGravityTubePinch(rawEyePos, vpCenter, maxDim, tube * 0.72f);

                // Не пускаем глаза в самый яркий белый центр кадра (минимум 17% от меньшей стороны экрана от центра!)
                float minCenterClear = Math.Min(viewportWidth, viewportHeight) * 0.17f;
                float centerDist = Vector2.Distance(eyePos, vpCenter);
                float centerFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((centerDist - minCenterClear) / (minCenterClear * 0.75f), 0f, 1f));
                if (centerFade <= 0.02f)
                    continue;

                if (eyePos.X < -240f || eyePos.X > viewportWidth + 240f || eyePos.Y < -240f || eyePos.Y > viewportHeight + 240f)
                    continue;

                // Глаза ПЛАВНО ОТКРЫВАЮТ ВЕКИ, проявляясь из дымки, и держат естественный спокойный наклон (±0.24 рад)!
                float emergeOpen = MathHelper.SmoothStep(0.16f, 1.0f, Math.Clamp((maxVisibleZ - z) / 3.0f, 0f, 1f));
                float sizeVar = 0.78f + 0.52f * Hash01(eSeed + 7.9f);
                float eyeScale = Math.Clamp(1.08f * persp * sizeVar, 0.36f, 2.15f);
                float organicTilt = (Hash01(eSeed + 11.3f) - 0.5f) * 0.48f + MathF.Sin(time * 0.8f + eSeed) * 0.05f;
                float blinkCycle = (time * (0.34f + 0.18f * Hash01(eSeed + 13.7f)) + Hash01(eSeed + 15.1f)) % 1f;
                float blink = blinkCycle > 0.93f ? MathF.Abs((blinkCycle - 0.965f) / 0.035f) : 1f;
                float openVar = emergeOpen * (0.84f + 0.24f * Hash01(eSeed + 17.3f)) * Math.Clamp(blink, 0.08f, 1f);
                int variant = (int)(Hash01(eSeed + 19.9f) * SketchEyeVariantCount) % SketchEyeVariantCount;
                bool flipH = Hash01(eSeed + 23.1f) > 0.5f;

                DrawNaturalBlackEye(
                    sb, eyePos, eyeScale, organicTilt, playerScreen,
                    alpha: depthFade * centerFade * 0.92f * op,
                    openRatio: openVar,
                    variant: variant,
                    flipHorizontal: flipH,
                    innerVeilAlpha: 0.36f
                );
            }
        }

        // 4. При входе в чёрный портал — мощнейшие ЧЁРНЫЕ ЧЕРНИЛЬНЫЕ ЛИНИИ НАТЯЖЕНИЯ ЭКРАНА В ТРУБОЧКУ!
        if (tube > 0.02f)
        {
            const int suctionLines = 84;
            for (int i = 0; i < suctionLines; i++)
            {
                float seed = i * 31.7f + 5.3f;
                float ang = (i / (float)suctionLines) * MathHelper.TwoPi + (Hash01(seed) - 0.5f) * 0.07f;
                float cycle = (time * (4.2f + 3.2f * Hash01(seed + 1.1f) + 3.0f * tube) + Hash01(seed + 2.3f)) % 1f;
                Vector2 dir = ang.ToRotationVector2();

                float startR = maxDim * MathHelper.Lerp(0.16f, 0.52f, 1f - cycle);
                float len = maxDim * (0.18f + 0.34f * Hash01(seed + 3.9f)) * tube;
                float thick = MathHelper.Lerp(1.6f, 7.2f, Hash01(seed + 6.1f)) * tube;
                float fade = MathF.Sin(cycle * MathHelper.Pi) * tube * 0.72f * op;
                if (fade <= 0.015f) continue;

                Vector2 pos = vpCenter + dir * startR;
                sb.Draw(ray, pos, null, Surface(new Color(8, 8, 14), fade),
                    ang, rayOrig, new Vector2(len / ray.Width, thick / ray.Height), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// ПРОХОД 2 ЧЕРВОТОЧИНЫ (`ModifyInterfaceLayers` index 0 — СТРОГО ПОСЛЕ ALL ScreenPostProcessSystem, ПОД HUD!):
    /// Рисует СТОЯЧИЙ ЧЁРНЫЙ ПОРТАЛ идеально ровным и неискажённым (пока вся белая червоточина с паутиной и глазами
    /// за ним яростно натягивается в трубочку!) + синюю звезду игрока, ныряющую внутрь!
    /// </summary>
    public static void DrawDesperateWormholePostFxPass(
        SpriteBatch sb,
        float opacity,
        in DesperateWormholeSnapshot snap,
        ReadOnlySpan<DesperateStarTrailPoint> playerTrail,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = snap.TunnelTime;
        float tube = Math.Clamp(snap.TubeSuction01, 0f, 1f);
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        Vector2 playerScreen = ProjectDesperateStarPoint(vpCenter, vpSize, snap.PlayerNormPos, snap.PlayerDepthZ);

        // 1. Стоячий ЧЁРНЫЙ портал — ровный и неискажённый (втягивается только мир вокруг него!)
        if (snap.HasFiniteEnd && snap.BlackPortalZ > 0.04f)
        {
            float bendScale = Math.Clamp(snap.BlackPortalZ / 3.2f, 0f, 1f) * (1f - 0.65f * tube);
            Vector2 portalOffset = new(
                MathF.Sin(time * 1.9f + snap.BlackPortalZ * 0.55f) * 26f * Math.Min(snap.BlackPortalZ, 6f) * bendScale,
                MathF.Cos(time * 1.6f + snap.BlackPortalZ * 0.48f) * 20f * Math.Min(snap.BlackPortalZ, 6f) * bendScale
            );
            // Визуальная оптика чёрного портала синхронизирована с физическим концом червоточины:
            // раскрывается чётко и читаемо (~9% высоты), затем с ease-in молниеносно налетает на камеру!
            float blackVisZ = 0.14f + Math.Max(0f, snap.BlackPortalZ - 0.14f) * 0.42f;
            DrawDesperateStandingPortal(
                sb, vpCenter + portalOffset, vpSize,
                depthZ: blackVisZ,
                approachProgress01: snap.BlackPortalProgress01,
                isWhitePortal: false,
                lookTargetScreen: playerScreen,
                opacity: op,
                time: time,
                viewportWidth: viewportWidth,
                viewportHeight: viewportHeight
            );
        }

        // 2. Синяя звезда игрока с длинным хвостом
        DrawDesperateZStarAndTrail(
            sb, vpCenter, vpSize,
            snap.PlayerNormPos, snap.PlayerDepthZ,
            playerTrail,
            outerColor: new Color(10, 58, 212),
            midColor: new Color(24, 168, 255),
            coreColor: Color.White,
            opacity: op,
            time: time,
            onWhiteBackground: true
        );
    }

    private static Vector2 ProjectDesperateStarPoint(Vector2 vpCenter, Vector2 vpSize, Vector2 normPos, float depthZ)
    {
        float invZ = 1f / Math.Max(0.22f, depthZ);
        return vpCenter + new Vector2(normPos.X * vpSize.X * 0.36f * invZ, normPos.Y * vpSize.Y * 0.36f * invZ);
    }

    // Кэшированный GPU-конвейер 3D-шейдера лент звёзд (`MinaStarTrailRibbon.fx`):
    // - 2-проходное сглаживание Чайкина + равномерная передискретизация по длине дуги (0 сегментов и бусин!)
    // - Анти-перехлёстное зажатие внутреннего радиуса на крутых виражах (0 бабочек и лучей на разворотах!)
    // - Точная круглая SDF-капсула носа ленты вокруг центра звезды `headSc` (0 резких обрывов у звезды!)
    private static Texture2D? _despSeamlessRibbonTex;
    private static BasicEffect? _despRibbonBasicEffect;
    private static readonly VertexPositionColorTexture[] _despRibbonVerts = new VertexPositionColorTexture[540];
    private static readonly Vector2[] _despSplineRawBuf = new Vector2[72];
    private static readonly float[] _despSplineRawZBuf = new float[72];
    private static readonly Vector2[] _despSplineTempBuf = new Vector2[72];
    private static readonly Vector2[] _despSplineDenseBuf = new Vector2[288];
    private static readonly float[] _despSplineDenseZBuf = new float[288];
    private static readonly float[] _despSplineDenseArcBuf = new float[288];
    private static readonly Vector2[] _despSplineSmoothBuf = new Vector2[164];
    private static readonly float[] _despSplineZBuf = new float[164];
    private static readonly float[] _despSplineArcBuf = new float[164];
    private static readonly float[] _despSplineFracBuf = new float[164];

    private static void EnsureSeamlessRibbonResources()
    {
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        if (_despSeamlessRibbonTex is null || _despSeamlessRibbonTex.IsDisposed)
        {
            const int rw = 4;
            const int rh = 64;
            var data = new Color[rw * rh];
            for (int y = 0; y < rh; y++)
            {
                float v = (y + 0.5f) / rh;
                float d = MathF.Abs(v * 2f - 1f);
                float falloff = MathF.Pow(Math.Max(0f, 1f - d * d), 2.15f);
                byte c = (byte)Math.Clamp((int)(falloff * 255f), 0, 255);
                Color col = new(c, c, c, c);
                for (int x = 0; x < rw; x++)
                    data[x + y * rw] = col;
            }
            _despSeamlessRibbonTex = new Texture2D(gd, rw, rh);
            _despSeamlessRibbonTex.SetData(data);
        }

        if (_despRibbonBasicEffect is null || _despRibbonBasicEffect.IsDisposed)
        {
            _despRibbonBasicEffect = new BasicEffect(gd)
            {
                VertexColorEnabled = true,
                TextureEnabled = true,
                LightingEnabled = false,
                FogEnabled = false
            };
        }
    }

    private static Vector2 EvalCentripetalCatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        static float KnotDelta(Vector2 a, Vector2 b) => MathF.Pow(Math.Max(0.25f, Vector2.Distance(a, b)), 0.5f);

        float t0 = 0f;
        float t1 = t0 + KnotDelta(p0, p1);
        float t2 = t1 + KnotDelta(p1, p2);
        float t3 = t2 + KnotDelta(p2, p3);
        float u = MathHelper.Lerp(t1, t2, t);

        Vector2 A1 = ((t1 - u) / Math.Max(0.0001f, t1 - t0)) * p0 + ((u - t0) / Math.Max(0.0001f, t1 - t0)) * p1;
        Vector2 A2 = ((t2 - u) / Math.Max(0.0001f, t2 - t1)) * p1 + ((u - t1) / Math.Max(0.0001f, t2 - t1)) * p2;
        Vector2 A3 = ((t3 - u) / Math.Max(0.0001f, t3 - t2)) * p2 + ((u - t2) / Math.Max(0.0001f, t3 - t2)) * p3;

        Vector2 B1 = ((t2 - u) / Math.Max(0.0001f, t2 - t0)) * A1 + ((u - t0) / Math.Max(0.0001f, t2 - t0)) * A2;
        Vector2 B2 = ((t3 - u) / Math.Max(0.0001f, t3 - t1)) * A2 + ((u - t1) / Math.Max(0.0001f, t3 - t1)) * A3;

        return ((t2 - u) / Math.Max(0.0001f, t2 - t1)) * B1 + ((u - t1) / Math.Max(0.0001f, t2 - t1)) * B2;
    }

    /// <summary>
    /// Строит единый гладкий анти-перехлёстный TriangleStrip с круглым носом-капсулой вокруг `headSc`
    /// и равномерной длиной дуги `uv.x` (для 1-проходного 3D-шейдера `MinaStarTrailRibbon.fx`!).
    /// </summary>
    private static int BuildSeamlessShaderRibbonVertices(
        int sampleCount,
        float baseHalfWidthPx,
        float opacity)
    {
        if (sampleCount < 2)
            return 0;

        int maxSamples = Math.Min(sampleCount, (_despRibbonVerts.Length / 2) - 2);
        float noseHalfW = Math.Max(6f, baseHalfWidthPx);
        float invNoseHalfW = 1f / noseHalfW;

        // 0. КАПСУЛЬНЫЙ НОС (ИСПРАВЛЕН ПЕРЕКРУТ-«БАБОЧКА»!):
        //    `bwd` направлен ВДОЛЬ хвоста (от buf[0] к buf[1]), ТОЧНО КАК `tang = nextPos - prevPos` в цикле ниже!
        //    Поэтому `headNorm = (-bwd.Y, bwd.X)` сонаправлен с `normal` на i = 0 (+1.000, НОЛЬ перекрута!)
        Vector2 backDir = _despSplineSmoothBuf[1] - _despSplineSmoothBuf[0];
        float backDirLen = backDir.Length();
        Vector2 bwd = backDirLen > 0.001f ? (backDir / backDirLen) : Vector2.UnitX;
        Vector2 fwd = -bwd;
        Vector2 headNorm = new(-bwd.Y, bwd.X);
        Vector2 noseTipPos = _despSplineSmoothBuf[0] + fwd * noseHalfW;

        byte headDepthByte = (byte)Math.Clamp((int)(Math.Clamp(1.35f / Math.Max(0.32f, _despSplineZBuf[0]), 0.15f, 1.0f) * 255f), 0, 255);
        byte opByte = (byte)Math.Clamp((int)(Math.Clamp(opacity, 0f, 1f) * 255f), 0, 255);
        Color noseCol = new(255, headDepthByte, 255, opByte);

        int vIdx = 0;
        Vector2 noseL = noseTipPos + headNorm * noseHalfW;
        Vector2 noseR = noseTipPos - headNorm * noseHalfW;
        _despRibbonVerts[vIdx++] = new VertexPositionColorTexture(new Vector3(noseL.X, noseL.Y, 0f), noseCol, new Vector2(-1f, 0f));
        _despRibbonVerts[vIdx++] = new VertexPositionColorTexture(new Vector3(noseR.X, noseR.Y, 0f), noseCol, new Vector2(-1f, 1f));

        // 1. ТЕЛО ЛЕНТЫ (от `headSc` при `uv.x = 0.0` до конца хвоста) с анти-перехлёстным зажатием на крутых виражах!
        for (int i = 0; i < maxSamples; i++)
        {
            Vector2 pos = _despSplineSmoothBuf[i];
            float frac = _despSplineFracBuf[i];
            float z = _despSplineZBuf[i];
            float arcPx = _despSplineArcBuf[i];

            Vector2 prevPos = i > 0 ? _despSplineSmoothBuf[i - 1] : (_despSplineSmoothBuf[0] + fwd * 8f);
            Vector2 nextPos = i < maxSamples - 1 ? _despSplineSmoothBuf[i + 1] : (_despSplineSmoothBuf[maxSamples - 1] + (_despSplineSmoothBuf[maxSamples - 1] - _despSplineSmoothBuf[maxSamples - 2]));

            // Плавная усреднённая касательная (исключает заломы нормали!)
            Vector2 tang = nextPos - prevPos;
            float tLen = tang.Length();
            Vector2 normal = tLen > 0.001f ? new Vector2(-tang.Y / tLen, tang.X / tLen) : headNorm;

            // Ширина плавно сужается по хвосту и масштабируется по реальной 3D-глубине `1 / z`
            float zScale = Math.Clamp(_despSplineZBuf[0] / Math.Max(0.32f, z), 0.35f, 1.45f);
            float localHalfW = i == 0
                ? noseHalfW
                : Math.Max(1.6f, noseHalfW * MathF.Pow(frac, 0.90f) * MathHelper.Lerp(1f, zScale, 0.45f));

            // Анти-перехлёстное зажатие внутренней стороны на резких разворотах (убирает бабочки и веерные лучи!)
            float leftW = localHalfW;
            float rightW = localHalfW;
            if (i > 0 && i < maxSamples - 1)
            {
                Vector2 segIn = pos - prevPos;
                Vector2 segOut = nextPos - pos;
                float lIn = segIn.Length();
                float lOut = segOut.Length();
                if (lIn > 0.5f && lOut > 0.5f)
                {
                    Vector2 uIn = segIn / lIn;
                    Vector2 uOut = segOut / lOut;
                    float cross = uIn.X * uOut.Y - uIn.Y * uOut.X;
                    float dot = Math.Clamp(Vector2.Dot(uIn, uOut), -1f, 1f);
                    float dTheta = MathF.Atan2(MathF.Abs(cross), dot);
                    if (dTheta > 0.03f)
                    {
                        float localRadius = (0.5f * (lIn + lOut)) / dTheta;
                        float safeInner = Math.Min(localHalfW, Math.Max(2.2f, localRadius * 0.72f));
                        if (cross > 0f)
                            leftW = safeInner;
                        else
                            rightW = safeInner;
                    }
                }
            }

            byte fracByte = (byte)Math.Clamp((int)(frac * 255f), 0, 255);
            byte depthByte = (byte)Math.Clamp((int)(Math.Clamp(1.35f / Math.Max(0.32f, z), 0.15f, 1.0f) * 255f), 0, 255);
            Color vCol = new(fracByte, depthByte, 255, opByte);

            float uCoord = arcPx * invNoseHalfW; // 0.0 строго в центре звезды, растёт непрерывно по длине дуги!
            Vector2 left = pos + normal * leftW;
            Vector2 right = pos - normal * rightW;

            _despRibbonVerts[vIdx++] = new VertexPositionColorTexture(new Vector3(left.X, left.Y, 0f), vCol, new Vector2(uCoord, 0f));
            _despRibbonVerts[vIdx++] = new VertexPositionColorTexture(new Vector3(right.X, right.Y, 0f), vCol, new Vector2(uCoord, 1f));
        }

        return vIdx;
    }

    private static void DrawContinuousFallbackRibbonPass(
        GraphicsDevice gd,
        BasicEffect effect,
        int sampleCount,
        float maxHalfWidthPx,
        Color baseColor,
        float alphaScale,
        bool additiveEmission)
    {
        if (sampleCount < 2)
            return;

        int maxSamples = Math.Min(sampleCount, _despRibbonVerts.Length / 2);
        int vIdx = 0;

        for (int i = 0; i < maxSamples; i++)
        {
            Vector2 pos = _despSplineSmoothBuf[i];
            float frac = _despSplineFracBuf[i];
            Vector2 tangent = i == 0
                ? (_despSplineSmoothBuf[1] - _despSplineSmoothBuf[0])
                : (i == maxSamples - 1 ? (_despSplineSmoothBuf[i] - _despSplineSmoothBuf[i - 1]) : (_despSplineSmoothBuf[i + 1] - _despSplineSmoothBuf[i - 1]));

            float tLen = tangent.Length();
            Vector2 normal = tLen > 0.001f ? new Vector2(-tangent.Y / tLen, tangent.X / tLen) : Vector2.UnitY;

            // В fallback-режиме тоже плавно обнуляем ширину прямо в центре звезды (i == 0 -> 0.08f), убирая плоский обрыв!
            float noseTaper = i == 0 ? 0.08f : (i == 1 ? 0.58f : (i == 2 ? 0.88f : 1.0f));
            float halfW = Math.Max(0.75f, maxHalfWidthPx * MathF.Pow(frac, 1.05f) * noseTaper);
            float a = Math.Clamp(MathF.Pow(frac, 1.25f) * alphaScale * (i == 0 ? 0.35f : 1f), 0f, 1f);
            Color vCol = additiveEmission ? Emission(baseColor, a) : Surface(baseColor, a);

            Vector2 left = pos + normal * halfW;
            Vector2 right = pos - normal * halfW;
            float uCoord = 1f - frac;

            _despRibbonVerts[vIdx++] = new VertexPositionColorTexture(new Vector3(left.X, left.Y, 0f), vCol, new Vector2(uCoord, 0f));
            _despRibbonVerts[vIdx++] = new VertexPositionColorTexture(new Vector3(right.X, right.Y, 0f), vCol, new Vector2(uCoord, 1f));
        }

        if (vIdx >= 4)
        {
            foreach (EffectPass pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _despRibbonVerts, 0, vIdx - 2);
            }
        }
    }

    private static void DrawDesperateZStarAndTrail(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        Vector2 headNorm,
        float headZ,
        ReadOnlySpan<DesperateStarTrailPoint> trail,
        Color outerColor,
        Color midColor,
        Color coreColor,
        float opacity,
        float time,
        bool onWhiteBackground = false,
        float rollOffsetRad = 0f,
        float trailWidthScale = 1.38f,
        float attackFlare01 = 0f,
        float starSizeMultiplier = 1f)
    {
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Vector2 headSc = ProjectDesperateStarPoint(vpCenter, vpSize, headNorm, headZ);
        float headScale = Math.Clamp(1.0f / Math.Max(0.30f, headZ), 0.24f, 2.55f) * Math.Clamp(starSizeMultiplier, 0.5f, 3.2f);
        float flare = Math.Clamp(attackFlare01, 0f, 1f);

        // 1. 100% БЕСШОВНЫЙ 3D-ШЕЙДЕРНЫЙ ТРЕЙЛ (`MinaStarTrailRibbon.fx`):
        //    Chaikin 2× сглаживание -> Catmull-Rom -> равномерная передискретизация по длине дуги ->
        //    анти-перехлёстный TriangleStrip с круглым носом-капсулой вокруг `headSc`!
        if (trail.Length >= 1)
        {
            int rawCount = 0;
            _despSplineRawBuf[rawCount] = headSc;
            _despSplineRawZBuf[rawCount] = headZ;
            rawCount++;
            Vector2 lastKept = headSc;

            for (int i = 0; i < trail.Length && rawCount < _despSplineRawBuf.Length; i++)
            {
                Vector2 pt = ProjectDesperateStarPoint(vpCenter, vpSize, trail[i].NormPos, trail[i].DepthZ);
                float dSq = Vector2.DistanceSquared(pt, lastKept);
                if (dSq < 16f || dSq > 1600f * 1600f)
                    continue;
                _despSplineRawBuf[rawCount] = pt;
                _despSplineRawZBuf[rawCount] = trail[i].DepthZ;
                rawCount++;
                lastKept = pt;
            }

            if (rawCount >= 2)
            {
                // 2 прохода сглаживания внутренних вершин (края `0` и `rawCount-1` зафиксированы!)
                if (rawCount >= 4)
                {
                    for (int pass = 0; pass < 2; pass++)
                    {
                        _despSplineTempBuf[0] = _despSplineRawBuf[0];
                        for (int i = 1; i < rawCount - 1; i++)
                            _despSplineTempBuf[i] = 0.25f * _despSplineRawBuf[i - 1] + 0.50f * _despSplineRawBuf[i] + 0.25f * _despSplineRawBuf[i + 1];
                        _despSplineTempBuf[rawCount - 1] = _despSplineRawBuf[rawCount - 1];
                        for (int i = 1; i < rawCount - 1; i++)
                            _despSplineRawBuf[i] = _despSplineTempBuf[i];
                    }
                }

                // Плотный Catmull-Rom сплайн с накопленной длиной дуги
                int denseCount = 0;
                const int subSteps = 4;
                float cumArc = 0f;

                for (int seg = 0; seg < rawCount - 1 && denseCount < _despSplineDenseBuf.Length - 1; seg++)
                {
                    Vector2 p0 = seg > 0 ? _despSplineRawBuf[seg - 1] : (_despSplineRawBuf[0] + (_despSplineRawBuf[0] - _despSplineRawBuf[1]));
                    Vector2 p1 = _despSplineRawBuf[seg];
                    Vector2 p2 = _despSplineRawBuf[seg + 1];
                    Vector2 p3 = seg + 2 < rawCount ? _despSplineRawBuf[seg + 2] : (_despSplineRawBuf[rawCount - 1] + (_despSplineRawBuf[rawCount - 1] - _despSplineRawBuf[rawCount - 2]));

                    float z1 = _despSplineRawZBuf[seg];
                    float z2 = _despSplineRawZBuf[seg + 1];

                    int startS = seg == 0 ? 0 : 1;
                    for (int s = startS; s <= subSteps && denseCount < _despSplineDenseBuf.Length; s++)
                    {
                        float lt = s / (float)subSteps;
                        Vector2 pt = EvalCentripetalCatmullRom(p0, p1, p2, p3, lt);
                        if (denseCount > 0)
                            cumArc += Vector2.Distance(pt, _despSplineDenseBuf[denseCount - 1]);
                        _despSplineDenseBuf[denseCount] = pt;
                        _despSplineDenseZBuf[denseCount] = MathHelper.Lerp(z1, z2, lt);
                        _despSplineDenseArcBuf[denseCount] = cumArc;
                        denseCount++;
                    }
                }

                // Равномерная передискретизация по длине дуги (шаг ~10 px, до 156 идеально ровных точек!)
                if (denseCount >= 2 && cumArc > 4f)
                {
                    int targetSamples = Math.Clamp((int)(cumArc / 9.5f) + 2, 8, _despSplineSmoothBuf.Length - 2);
                    int srcIdx = 0;
                    for (int k = 0; k < targetSamples; k++)
                    {
                        float tNorm = k / (float)(targetSamples - 1);
                        float targetArc = cumArc * tNorm;
                        while (srcIdx < denseCount - 2 && _despSplineDenseArcBuf[srcIdx + 1] < targetArc)
                            srcIdx++;

                        float a0 = _despSplineDenseArcBuf[srcIdx];
                        float a1 = _despSplineDenseArcBuf[srcIdx + 1];
                        float lt = a1 > a0 + 0.0001f ? Math.Clamp((targetArc - a0) / (a1 - a0), 0f, 1f) : 0f;

                        _despSplineSmoothBuf[k] = Vector2.Lerp(_despSplineDenseBuf[srcIdx], _despSplineDenseBuf[srcIdx + 1], lt);
                        _despSplineZBuf[k] = MathHelper.Lerp(_despSplineDenseZBuf[srcIdx], _despSplineDenseZBuf[srcIdx + 1], lt);
                        _despSplineArcBuf[k] = targetArc;
                        _despSplineFracBuf[k] = 1f - tNorm;
                    }
                    // Гарантируем точный якорь в `headSc`
                    _despSplineSmoothBuf[0] = headSc;
                    _despSplineZBuf[0] = headZ;
                    _despSplineArcBuf[0] = 0f;
                    _despSplineFracBuf[0] = 1f;

                    GraphicsDevice gd = Main.instance.GraphicsDevice;
                    float shaderHalfW = (44f + 16f * flare) * headScale * trailWidthScale;
                    Matrix ortho = Matrix.CreateOrthographicOffCenter(0f, vpSize.X, vpSize.Y, 0f, -1f, 1f);

                    if (GetShader(MinaStarTrailRibbonAsset) is { } trailShader)
                    {
                        int vCount = BuildSeamlessShaderRibbonVertices(targetSamples, shaderHalfW, opacity);
                        if (vCount >= 4)
                        {
                            trailShader.CurrentTechnique = trailShader.Techniques[0];
                            trailShader.Parameters["uWVP"]?.SetValue(ortho);
                            trailShader.Parameters["uTime"]?.SetValue(time);
                            trailShader.Parameters["uOuterColor"]?.SetValue(outerColor.ToVector3());
                            trailShader.Parameters["uMidColor"]?.SetValue(midColor.ToVector3());
                            trailShader.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());
                            trailShader.Parameters["uFlare"]?.SetValue(flare);
                            trailShader.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
                            trailShader.Parameters["uOnWhite"]?.SetValue(onWhiteBackground ? 1f : 0f);

                            sb.End();
                            gd.BlendState = BlendState.AlphaBlend;
                            gd.DepthStencilState = DepthStencilState.None;
                            gd.RasterizerState = RasterizerState.CullNone;

                            foreach (EffectPass pass in trailShader.CurrentTechnique.Passes)
                            {
                                pass.Apply();
                                gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _despRibbonVerts, 0, vCount - 2);
                            }

                            sb.Begin(
                                SpriteSortMode.Deferred,
                                BlendState.AlphaBlend,
                                SamplerState.LinearClamp,
                                DepthStencilState.None,
                                RasterizerState.CullNone,
                                null,
                                Matrix.Identity
                            );
                        }
                    }
                    else
                    {
                        // Безопасный fallback, если `CompileMinaShaders.ps1` ещё не запускали
                        EnsureSeamlessRibbonResources();
                        BasicEffect effect = _despRibbonBasicEffect!;
                        effect.World = Matrix.Identity;
                        effect.View = Matrix.Identity;
                        effect.Projection = ortho;
                        effect.Texture = _despSeamlessRibbonTex!;

                        float baseHalfW = (18f + 6.5f * flare) * headScale * trailWidthScale;
                        bool additive = !onWhiteBackground;

                        sb.End();
                        gd.BlendState = BlendState.AlphaBlend;
                        gd.DepthStencilState = DepthStencilState.None;
                        gd.RasterizerState = RasterizerState.CullNone;
                        gd.SamplerStates[0] = SamplerState.LinearClamp;

                        DrawContinuousFallbackRibbonPass(gd, effect, targetSamples, baseHalfW * 2.35f, outerColor, (additive ? 0.78f : 0.84f) * opacity, additive);
                        DrawContinuousFallbackRibbonPass(gd, effect, targetSamples, baseHalfW * 1.15f, midColor, 0.92f * opacity, additive);
                        DrawContinuousFallbackRibbonPass(gd, effect, targetSamples, baseHalfW * 0.42f, coreColor, (additive ? 0.98f : 0.90f) * opacity, additive);

                        sb.Begin(
                            SpriteSortMode.Deferred,
                            BlendState.AlphaBlend,
                            SamplerState.LinearClamp,
                            DepthStencilState.None,
                            RasterizerState.CullNone,
                            null,
                            Matrix.Identity
                        );
                    }
                }
            }
        }

        // 2. Ядро самой звезды (рисуется ПОВЕРХ круглого носа шейдерной ленты -> бесшовная комета!)
        float glowBoost = 1f + 0.95f * flare;
        Color glowC = onWhiteBackground ? Surface(outerColor, 0.56f * opacity) : Emission(outerColor, Math.Min(1f, (0.78f + 0.22f * flare)) * opacity);
        sb.Draw(bloom, headSc, null, glowC, 0f, bloomOrig, (124f * headScale * glowBoost) / bloom.Width, SpriteEffects.None, 0f);
        if (onWhiteBackground)
        {
            sb.Draw(bloom, headSc, null, Surface(midColor, 0.72f * opacity), 0f, bloomOrig, (58f * headScale) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, headSc, null, Surface(coreColor, 0.94f * opacity), 0f, bloomOrig, (26f * headScale) / bloom.Width, SpriteEffects.None, 0f);
        }

        if (flare > 0.02f && !onWhiteBackground)
        {
            float pulse = 0.88f + 0.12f * MathF.Sin(time * 36f);
            sb.Draw(bloom, headSc, null, Emission(outerColor, 0.76f * flare * pulse * opacity),
                0f, bloomOrig, (360f * headScale * (0.85f + 0.35f * flare)) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, headSc, null, Emission(midColor, 0.90f * flare * pulse * opacity),
                0f, bloomOrig, (195f * headScale) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, headSc, null, Emission(Color.White, 0.96f * flare * opacity),
                0f, bloomOrig, (98f * headScale) / bloom.Width, SpriteEffects.None, 0f);

            float chargeRingD = MathHelper.Lerp(220f, 54f, (time * 4.2f) % 1f) * headScale;
            sb.Draw(shock, headSc, null, Emission(outerColor, 0.88f * flare * opacity),
                time * 6.5f, shockOrig, chargeRingD / shock.Width, SpriteEffects.None, 0f);
        }

        DrawSharpCrossFlare(
            screenPos: headSc,
            forwardRotation: time * 2.4f + rollOffsetRad,
            progress: 0.16f,
            maxLengthPx: (158f + 98f * flare) * headScale,
            maxThicknessPx: (17f + 13f * flare) * headScale,
            darkColor: onWhiteBackground ? new Color(6, 16, 48) : outerColor,
            glowColor: midColor,
            coreColor: coreColor,
            opacity: opacity,
            crossRatio: 0.94f
        );
    }

    private static void DrawDesperateStandingPortal(
        SpriteBatch sb,
        Vector2 portalCenter,
        Vector2 vpSize,
        float depthZ,
        float approachProgress01,
        bool isWhitePortal,
        Vector2 lookTargetScreen,
        float opacity,
        float time,
        int viewportWidth,
        int viewportHeight)
    {
        float z = Math.Max(0.08f, depthZ);
        float p = Math.Clamp(approachProgress01, 0f, 1f);

        // Плавное раскрытие портала ИЗ ГЛУБИНЫ: из тонкого вертикального разлома вдали раскрывается в стоячую дверь 0.56:1!
        float heightUnfold = MathHelper.SmoothStep(0.42f, 1.0f, Math.Clamp(p / 0.11f, 0f, 1f));
        float widthUnfold = MathHelper.SmoothStep(0.14f, 1.0f, Math.Clamp(p / 0.14f, 0f, 1f));
        float baseDoorH = vpSize.Y * 0.76f * heightUnfold;
        float baseDoorW = vpSize.Y * 0.76f * 0.56f * widthUnfold;
        float h = baseDoorH / z;
        float w = baseDoorW / z;

        int rx = (int)MathF.Round(portalCenter.X - w * 0.5f);
        int ry = (int)MathF.Round(portalCenter.Y - h * 0.5f);
        int rw = Math.Max(4, (int)MathF.Ceiling(w));
        int rh = Math.Max(6, (int)MathF.Ceiling(h));
        Rectangle doorRect = new(rx, ry, rw, rh);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color fillCol = isWhitePortal ? Color.White : Color.Black;
        Color rimCol = isWhitePortal ? new Color(10, 10, 14) : new Color(242, 242, 248);
        Color subtleEdge = isWhitePortal ? new Color(216, 222, 232) : new Color(42, 42, 52);

        float appear = MathHelper.SmoothStep(0f, 1f, Math.Clamp(p / 0.08f, 0f, 1f));
        float a = opacity * appear;
        if (a <= 0.01f)
            return;

        if (w < viewportWidth * 1.05f)
        {
            float step = MathF.Floor(time * 24f);
            int padEdge = Math.Clamp((int)(2f + 2f / z), 1, 5);
            sb.Draw(pixel, new Rectangle(rx - padEdge, ry - padEdge, rw + padEdge * 2, rh + padEdge * 2), subtleEdge * (0.42f * a));

            for (int s = 0; s < 3; s++)
            {
                int sy = ry + (int)(Hash01(step * 7.3f + s * 19.1f) * Math.Max(1, rh - 4));
                int sh = Math.Max(1, (int)(Math.Clamp(h * 0.012f, 1f, 4f)));
                int sxOff = (int)((Hash01(step * 13.7f + s * 5.9f) * 2f - 1f) * Math.Clamp(w * 0.04f, 2f, 14f));
                sb.Draw(pixel, new Rectangle(rx + sxOff, sy, rw, sh), fillCol * (0.55f * a));
            }
        }

        sb.Draw(pixel, doorRect, fillCol * a);

        // Белый портал — чистое ослепительно-белое монолитное окно (БЕЗ глаз на портале!);
        // внутри ЧЁРНОГО портала проглядывает бездна 3-й фазы (звёзды и глифы)!
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        Rectangle clampedScissor = Rectangle.Intersect(doorRect, new Rectangle(0, 0, viewportWidth, viewportHeight));
        if (!isWhitePortal && clampedScissor.Width > 8 && clampedScissor.Height > 12)
        {
            Rectangle prevScissor = gd.ScissorRectangle;
            sb.End();
            gd.ScissorRectangle = clampedScissor;
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                DesperateScissorCullNone,
                null,
                Matrix.Identity
            );

            {
                EnsurePhase3VoidGlyphField();
                float abyssIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp((p - 0.08f) / 0.24f, 0f, 1f));
                float partOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((p - 0.38f) / 0.54f, 0f, 1f));
                if (abyssIn > 0.015f)
                {
                    Texture2D bloom = SoftBloomCircle;
                    Texture2D diamond = SoftSharpDiamond;
                    Vector2 bloomOrig = bloom.Size() * 0.5f;
                    Vector2 diamOrig = diamond.Size() * 0.5f;

                    for (int i = 0; i < 16; i++)
                    {
                        float seed = i * 23.7f + 1.9f;
                        float side = (i & 1) == 0 ? -1f : 1f;
                        float baseX = 0.08f + 0.36f * Hash01(seed);
                        float sx = portalCenter.X + side * MathHelper.Lerp(baseX, baseX + 0.45f, partOut) * (w * 0.5f);
                        float sy = portalCenter.Y + (Hash01(seed + 4.1f) * 2f - 1f) * (h * 0.42f);
                        float sz = Math.Clamp((w / 260f) * (4f + 6f * Hash01(seed + 8.3f)), 1.6f, 16f);
                        sb.Draw(bloom, new Vector2(sx, sy), null, Emission(new Color(210, 224, 255), 0.58f * abyssIn * a),
                            0f, bloomOrig, (sz * 2.2f) / bloom.Width, SpriteEffects.None, 0f);
                        sb.Draw(diamond, new Vector2(sx, sy), null, Emission(Color.White, 0.90f * abyssIn * a),
                            0f, diamOrig, new Vector2((sz * 1.8f) / diamond.Width, (sz * 0.32f) / diamond.Height), SpriteEffects.None, 0f);
                    }

                    int libCount = AbyssGlyphs.Length;
                    for (int g = 0; g < 10; g++)
                    {
                        float seed = g * 31.1f + 9.3f;
                        float side = (g & 1) == 0 ? -1f : 1f;
                        float baseX = 0.16f + 0.24f * Hash01(seed);
                        float gx = portalCenter.X + side * MathHelper.Lerp(baseX, 0.78f + 0.28f * Hash01(seed + 2f), partOut) * (w * 0.5f);
                        float gy = portalCenter.Y + (Hash01(seed + 5.7f) * 2f - 1f) * (h * 0.38f);
                        float gScale = Math.Clamp((w / 260f) * 2.2f, 0.4f, 4.0f);
                        float rot = time * 0.4f * side + g;
                        Color gCol = g % 3 == 0 ? new Color(255, 42, 76) : new Color(186, 152, 255);
                        DrawAbyssGlyphStrokes(sb, new Vector2(gx, gy), g % libCount, gScale, MathF.Cos(rot), MathF.Sin(rot),
                            Math.Clamp(gScale * 0.65f, 0.9f, 2.8f), gCol, 0.68f * abyssIn * a, whiteCoreAlpha: 0.25f);
                    }
                }
            }

            sb.End();
            gd.ScissorRectangle = prevScissor;
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
        }

        if (w < viewportWidth * 1.04f)
        {
            float rimA = Math.Clamp(1f - Math.Clamp((w - viewportWidth * 0.80f) / (viewportWidth * 0.24f), 0f, 1f), 0f, 1f) * a;
            int bw = Math.Clamp((int)(1.5f + 1.5f / z), 1, 4);
            sb.Draw(pixel, new Rectangle(rx, ry, rw, bw), rimCol * rimA);
            sb.Draw(pixel, new Rectangle(rx, ry + rh - bw, rw, bw), rimCol * rimA);
            sb.Draw(pixel, new Rectangle(rx, ry, bw, rh), rimCol * rimA);
            sb.Draw(pixel, new Rectangle(rx + rw - bw, ry, bw, rh), rimCol * rimA);
        }
    }

    /// <summary>
    /// Пункт 2: После 5-го удара в Акте 1 Мина оборачивается алой звездой и по выразительной
    /// 3D-параболе взмывает вверх в глубину Z прямо поверх кристально-белой арены!
    /// </summary>
    public static void DrawDesperateAct1MinaParabolicAscent(
        SpriteBatch sb,
        Vector2 minaNormPos,
        float minaDepthZ,
        float burstFlash01,
        Vector2 burstOriginNorm,
        ReadOnlySpan<DesperateStarTrailPoint> minaTrail,
        float time,
        int canvasWidth,
        int canvasHeight)
    {
        if (Main.dedServ || canvasWidth <= 0 || canvasHeight <= 0)
            return;

        Vector2 vpSize = new(canvasWidth, canvasHeight);
        Vector2 vpCenter = vpSize * 0.5f;

        // 1. Вспышка трансформации Мины в алую звезду на кристально-белом фоне!
        if (burstFlash01 > 0.01f)
        {
            Texture2D bloom = SoftBloomCircle;
            Texture2D shock = SoftShockwaveRing;
            Vector2 bSc = ProjectDesperateStarPoint(vpCenter, vpSize, burstOriginNorm, 0.95f);
            float vf = Math.Clamp(burstFlash01, 0f, 1f);
            float ease = 1f - vf;
            float ringD = MathHelper.Lerp(48f, 440f, ease);

            sb.Draw(bloom, bSc, null, Surface(new Color(220, 14, 48), 0.52f * vf),
                0f, bloom.Size() * 0.5f, (ringD * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, bSc, null, Surface(new Color(48, 4, 16), 0.85f * vf),
                time * 4f, shock.Size() * 0.5f, (ringD * 1.04f) / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, bSc, null, Surface(new Color(255, 24, 62), 0.94f * vf),
                -time * 3f, shock.Size() * 0.5f, ringD / shock.Width, SpriteEffects.None, 0f);

            DrawSharpCrossFlare(
                screenPos: bSc,
                forwardRotation: 0f,
                progress: ease,
                maxLengthPx: 420f,
                maxThicknessPx: 26f * vf,
                darkColor: new Color(42, 4, 14),
                glowColor: new Color(255, 22, 58),
                coreColor: Color.White,
                opacity: vf,
                crossRatio: 0.92f
            );
        }

        // 2. Алая звезда Мины с длинным 3D-хвостом, уходящая по параболе вверх в Z-глубину!
        float depthFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((7.2f - minaDepthZ) / 2.2f, 0f, 1f));
        if (depthFade > 0.015f)
        {
            DrawDesperateZStarAndTrail(
                sb, vpCenter, vpSize,
                minaNormPos, minaDepthZ,
                minaTrail,
                outerColor: new Color(165, 8, 34),
                midColor: new Color(255, 28, 66),
                coreColor: Color.White,
                opacity: depthFade,
                time: time,
                onWhiteBackground: true
            );
        }
    }

    // =========================================================================
    // 6. ЭТАП 3 — АКТ 3 (RAZOR-SHARP POST-FX КЛЭШИ + 3D-ОБЪЁМ + ЭКРАННЫЙ ШЕЙК +
    //    БАЛЛИСТИЧЕСКАЯ ПАРАБОЛА СПРАВА СВЕРХУ + ПОЛНЫЙ ЧЁРНЫЙ БУКЕТ PALMHIT!)
    // =========================================================================
    public readonly record struct DesperateAct3NeedleSnapshot(
        Vector2 PosNorm,
        Vector2 VelNorm,
        float DepthZ,
        float Life01,
        float LengthScale,
        byte ColorKind
    );

    public readonly record struct DesperateAct3ClashBurstSnapshot(
        Vector2 CenterNorm,
        float DepthZ,
        Vector2 ClashAxis2D,        // Направление столкновения (игрок -> Мина) в плоскости экрана
        float Age01,                // 0 = свежий удар, 1 = погас
        float Seed
    );

    public readonly record struct DesperateAct3DuelSnapshot(
        float VoidTime,
        float VoidZTravel,
        float VoidZSpeedNorm,
        Vector2 FlightDirNorm,
        Vector2 ScreenShakePx,      // Реальный экранный шейк клэша в пикселях (трясёт весь экран Акта 3!)
        int GlyphCharOffset,
        float GlyphRedFlash,
        float GlyphCyanFlash,
        bool MinaVisible,
        Vector2 MinaNormPos,
        float MinaDepthZ,
        float MinaAttackGlow01,
        bool PlayerVisible,
        Vector2 PlayerNormPos,
        float PlayerDepthZ,
        float PlayerAttackGlow01,
        bool CrossTelegraphActive,
        float CrossProgress01,
        bool IsBallisticFinale,
        float ClashFlash01,
        Vector2 ClashCenterNorm,
        int ClashesDone,
        int ClashesTarget,
        bool ShowDuelCounter,
        bool ShowFinalDashPrompt,
        float ScreenFadeOut01
    );

    public readonly record struct DesperateAct3WhiteBlackClimaxSnapshot(
        float Progress01,           // 0..1 ход чёрно-на-белого взрыва
        float ImpactAngleRad,       // Угол пролёта звезды игрока из левого нижнего угла в Мину
        Vector2 ImpactNormPos,      // Точка столкновения
        Vector2 ScreenShakePx,      // Реальный экранный шейк финального пробития!
        float Seed
    );

    /// <summary>
    /// ПРОХОД 1 АКТА 3 (BEFORE ScreenPostProcessSystem -> ловит Z-speed MotionBlur, EdgeDepth, крен и резкую BW!):
    /// Сплошная чёрная бездна 3-й фазы, 14 созвездий в Z-блюре, 180 глифов в Z-блюре и 64 спидлайна!
    /// (Эффекты клэша, молнии, иглы и звёзды рисуются в `DrawDesperateAct3VoidPostFxPass` СТРОГО БЕЗ БЛЮРА!)
    /// </summary>
    public static void DrawDesperateAct3VoidBackgroundPass(
        SpriteBatch sb,
        float opacity,
        in DesperateAct3DuelSnapshot snap,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        EnsurePhase3VoidGlyphField();
        float op = Math.Clamp(opacity * snap.ScreenFadeOut01, 0f, 1f);
        if (op <= 0.01f)
            return;

        float time = snap.VoidTime;
        float travel = snap.VoidZTravel;
        float speedNorm = Math.Clamp(snap.VoidZSpeedNorm, 0.25f, 1.85f);
        Vector2 flightDir = snap.FlightDirNorm;
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f + snap.ScreenShakePx;
        float maxDim = Math.Max(viewportWidth, viewportHeight);

        Vector2 vanishPt = vpCenter + new Vector2(flightDir.X * vpSize.X * 0.30f, flightDir.Y * vpSize.Y * 0.28f);

        Vector2 CurvedDepthCenter(float z)
        {
            float zCurve = Math.Min(z, 7.5f);
            float bend = zCurve * zCurve * 12.5f;
            return vanishPt + new Vector2(-flightDir.X * bend * 0.22f, -flightDir.Y * bend * 0.20f)
                + new Vector2(MathF.Sin(time * 1.4f + z * 0.42f) * 14f * zCurve, MathF.Cos(time * 1.1f + z * 0.38f) * 10f * zCurve);
        }

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        // 1. Сплошной угольно-чёрный фон 3-й фазы
        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.Black * op);

        // 2. 14 созвездий на гиперскорости Z с радиальным блюром
        const int constellCount = 14;
        for (int c = 0; c < constellCount; c++)
        {
            float cSeed = c * 41.7f + 5.3f;
            float zFrac = 1f - ((travel * 0.145f + c / (float)constellCount) % 1f);
            float z = 0.28f + zFrac * 5.2f;
            float invZ = 1f / z;

            float ang = Hash01(cSeed) * MathHelper.TwoPi;
            float rad = 0.44f + 0.62f * Hash01(cSeed + 1.9f);
            Vector2 cCenter = CurvedDepthCenter(z);
            Vector2 baseSc = cCenter + ang.ToRotationVector2() * (rad * maxDim * 0.36f * invZ);
            if (baseSc.X < -300f || baseSc.X > vpSize.X + 300f || baseSc.Y < -300f || baseSc.Y > vpSize.Y + 300f)
                continue;

            float env = MathHelper.SmoothStep(0f, 1f, Math.Clamp((5.4f - z) / 1.5f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.28f) / 0.26f, 0f, 1f)) * op;
            if (env <= 0.02f) continue;

            Color lineCol = c % 2 == 0 ? new Color(138, 206, 255) : new Color(214, 168, 255);
            float blurStreakLen = Math.Clamp(36f * invZ * speedNorm, 6f, 220f);
            Vector2 prev = Vector2.Zero;
            for (int n = 0; n < 5; n++)
            {
                float ox = (Hash01(cSeed + n * 7.3f) * 2f - 1f) * 78f * invZ;
                float oy = (Hash01(cSeed + n * 11.7f) * 2f - 1f) * 78f * invZ;
                Vector2 pt = baseSc + new Vector2(ox, oy);
                Vector2 radDir = (pt - vanishPt).SafeNormalize(Vector2.UnitX);

                if (n > 0)
                    MinaTellStroke(sb, prev, pt, Math.Clamp(1.25f * invZ, 0.8f, 2.6f), Emission(lineCol, 0.42f * env));

                MinaTellStroke(sb, pt - radDir * blurStreakLen, pt + radDir * (blurStreakLen * 0.18f),
                    Math.Clamp(2.2f * invZ, 1.0f, 5.0f), Emission(lineCol, 0.48f * env));

                float sz = Math.Clamp(7.0f * invZ, 2.5f, 18f);
                sb.Draw(bloom, pt, null, Emission(lineCol, 0.36f * env), 0f, bloomOrig, (sz * 2.2f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.86f * env), 0f, diamOrig,
                    new Vector2(sz / diamond.Width, (sz * 0.34f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.86f * env), MathHelper.PiOver2, diamOrig,
                    new Vector2(sz / diamond.Width, (sz * 0.34f) / diamond.Height), SpriteEffects.None, 0f);
                prev = pt;
            }
        }

        // 3. 180 глифов 3-й фазы на гиперскорости Z с радиальным блюром
        var glyphs = _p3VoidGlyphs!;
        int libCount = AbyssGlyphs.Length;
        float redFlash = Math.Clamp(snap.GlyphRedFlash, 0f, 1f);
        float cyanFlash = Math.Clamp(snap.GlyphCyanFlash, 0f, 1f);
        Color baseGlyphCol = new(142, 118, 214);
        Color flashRedCol = new(255, 24, 58);
        Color flashCyanCol = new(78, 224, 255);

        for (int i = 0; i < glyphs.Length; i++)
        {
            ref readonly Phase3VoidGlyphNode g = ref glyphs[i];
            float cycle = ((g.DepthZ - 0.85f) / 10.65f - (travel * 0.175f % 1f) + 2f) % 1f;
            float z = 0.42f + cycle * 9.4f;
            float invZ = 1f / z;

            Vector2 dir = g.NormPos;
            float rLen = dir.Length();
            if (rLen < 0.24f) dir = dir.SafeNormalize(Vector2.UnitX) * 0.24f;
            Vector2 gCenter = CurvedDepthCenter(z);
            Vector2 sc = gCenter + new Vector2(dir.X * vpSize.X * 0.59f * invZ, dir.Y * vpSize.Y * 0.59f * invZ);
            if (sc.X < -220f || sc.X > vpSize.X + 220f || sc.Y < -220f || sc.Y > vpSize.Y + 220f)
                continue;

            float farFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((9.7f - z) / 2.4f, 0f, 1f));
            float nearFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.42f) / 0.34f, 0f, 1f));
            float a = Math.Clamp((0.20f + 0.62f * invZ) * farFade * nearFade * op, 0f, 0.94f);
            if (a <= 0.015f) continue;

            Color col = Color.Lerp(baseGlyphCol, flashRedCol, redFlash * 0.88f);
            col = Color.Lerp(col, flashCyanCol, cyanFlash * 0.88f);

            int gIdx = ((g.BaseGlyph + snap.GlyphCharOffset * g.OffsetStride) % libCount + libCount) % libCount;
            float gScale = Math.Clamp(3.35f * g.SizeScale * invZ, 0.38f, 4.9f);
            float rot = g.RotOffset + time * g.RotSpeed;
            float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
            float strokeW = Math.Clamp(1.9f * invZ, 0.85f, 3.2f);
            float coreA = 0.20f + 0.36f * Math.Max(redFlash, cyanFlash);

            if (z < 4.2f && speedNorm > 0.30f)
            {
                Vector2 radDir = (sc - vanishPt).SafeNormalize(dir);
                float smearDist = Math.Clamp(38f * invZ * speedNorm, 6f, 185f);
                MinaTellStroke(sb, sc - radDir * smearDist, sc + radDir * (smearDist * 0.14f),
                    Math.Clamp(3.2f * invZ, 1.2f, 8.5f), Emission(col, 0.22f * a * Math.Min(1.2f, speedNorm)));

                DrawAbyssGlyphStrokes(sb, sc - radDir * (smearDist * 0.55f), gIdx, gScale * 0.90f, cRot, sRot,
                    strokeW * 0.9f, col, a * 0.24f, whiteCoreAlpha: 0f);
                DrawAbyssGlyphStrokes(sb, sc - radDir * (smearDist * 0.26f), gIdx, gScale * 0.95f, cRot, sRot,
                    strokeW * 0.95f, col, a * 0.42f, whiteCoreAlpha: coreA * 0.35f);
            }

            DrawAbyssGlyphStrokes(sb, sc, gIdx, gScale, cRot, sRot, strokeW, col, a, whiteCoreAlpha: coreA);
        }

        // 3b. Дополнительный глубинный слой (+75 глифов = 255 всего в Акте 3 — чутка плотнее и выразительнее!)
        const int extraAct3Glyphs = 75;
        for (int e = 0; e < extraAct3Glyphs; e++)
        {
            float eSeed = e * 37.91f + 11.7f;
            float cycle = ((Hash01(eSeed) - (travel * (0.195f + 0.04f * (e & 1)) % 1f)) + 2f) % 1f;
            float z = 0.48f + cycle * 8.6f;
            float invZ = 1f / z;

            float ang = Hash01(eSeed + 1.7f) * MathHelper.TwoPi;
            float rad = 0.34f + 0.88f * Hash01(eSeed + 3.3f);
            Vector2 dir = ang.ToRotationVector2() * rad;
            Vector2 gCenter = CurvedDepthCenter(z);
            Vector2 sc = gCenter + new Vector2(dir.X * vpSize.X * 0.56f * invZ, dir.Y * vpSize.Y * 0.56f * invZ);
            if (sc.X < -200f || sc.X > vpSize.X + 200f || sc.Y < -200f || sc.Y > vpSize.Y + 200f)
                continue;

            float farFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((9.0f - z) / 2.2f, 0f, 1f));
            float nearFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.48f) / 0.36f, 0f, 1f));
            float a = Math.Clamp((0.24f + 0.62f * invZ) * farFade * nearFade * op, 0f, 0.92f);
            if (a <= 0.015f) continue;

            Color col = Color.Lerp(new Color(164, 146, 224), flashRedCol, redFlash * 0.85f);
            col = Color.Lerp(col, Color.White, Math.Max(cyanFlash, redFlash * 0.35f) * 0.55f);

            int gIdx = (((int)(Hash01(eSeed + 5.9f) * libCount) + snap.GlyphCharOffset * (1 + (e % 3))) % libCount + libCount) % libCount;
            float gScale = Math.Clamp((2.65f + 1.45f * Hash01(eSeed + 8.3f)) * invZ, 0.36f, 4.4f);
            float rot = Hash01(eSeed + 11.1f) * MathHelper.TwoPi + time * (0.18f * ((e & 1) == 0 ? 1f : -1f));
            float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
            float strokeW = Math.Clamp(1.85f * invZ, 0.85f, 3.0f);
            float coreA = 0.28f + 0.42f * Math.Max(redFlash, cyanFlash);

            if (z < 3.6f && speedNorm > 0.35f)
            {
                Vector2 radDir = (sc - vanishPt).SafeNormalize(dir);
                float smearDist = Math.Clamp(32f * invZ * speedNorm, 6f, 150f);
                DrawAbyssGlyphStrokes(sb, sc - radDir * (smearDist * 0.32f), gIdx, gScale * 0.94f, cRot, sRot,
                    strokeW * 0.92f, col, a * 0.34f, whiteCoreAlpha: coreA * 0.4f);
            }

            DrawAbyssGlyphStrokes(sb, sc, gIdx, gScale, cRot, sRot, strokeW, col, a, whiteCoreAlpha: coreA);
        }

        // 4. 64 периферийных спидлайна бездны
        float slIntensity = Math.Clamp(0.28f + 0.68f * speedNorm, 0f, 1.35f) * op;
        const int slCount = 64;
        for (int i = 0; i < slCount; i++)
        {
            float seed = i * 31.17f + 7.3f;
            float ang = (i / (float)slCount) * MathHelper.TwoPi + (Hash01(seed) - 0.5f) * 0.08f;
            float cycle = (travel * (0.28f + 0.22f * Hash01(seed + 1.3f)) + Hash01(seed + 2.7f)) % 1f;
            Vector2 dir = ang.ToRotationVector2();

            float innerR = maxDim * MathHelper.Lerp(0.24f, 0.54f, Hash01(seed + 4.1f)) * (0.65f + 0.75f * cycle);
            float lineLen = maxDim * (0.16f + 0.26f * Hash01(seed + 5.9f)) * Math.Clamp(speedNorm, 0.4f, 1.6f);
            float lineThick = MathHelper.Lerp(1.4f, 4.8f, Hash01(seed + 7.3f));
            float fade = MathF.Sin(cycle * MathHelper.Pi) * slIntensity;
            if (fade <= 0.02f) continue;

            Color c = (i % 6 == 0)
                ? Color.Lerp(new Color(255, 62, 108), flashRedCol, redFlash)
                : (i % 4 == 0 ? new Color(118, 224, 255) : new Color(214, 206, 255));
            sb.Draw(ray, vanishPt + dir * innerR, null, Emission(c, 0.38f * fade),
                ang, rayOrig, new Vector2(lineLen / ray.Width, lineThick / ray.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// ПРОХОД 2 АКТА 3 (`ModifyInterfaceLayers` индекс 0 — СТРОГО ПОСЛЕ ALL ScreenPostProcessSystem!):
    /// НОЛЬ MOTION BLUR — 100% БРИТВЕННО-ЧЁТКИЕ звёзды, 3D-трейлы, красный крест, финальная парабола
    /// справа сверху, объёмный 3D-клэш (уменьшенные чёткие shockwave + взрыв энергии во все стороны +
    /// 3D-молнии + двусторонние белые-красные ParallaxNeedles) с РЕАЛЬНЫМ экранным шейком!
    /// </summary>
    public static void DrawDesperateAct3VoidPostFxPass(
        SpriteBatch sb,
        float opacity,
        in DesperateAct3DuelSnapshot snap,
        ReadOnlySpan<DesperateStarTrailPoint> minaTrail,
        ReadOnlySpan<DesperateStarTrailPoint> playerTrail,
        ReadOnlySpan<DesperateAct3ClashBurstSnapshot> clashBursts,
        ReadOnlySpan<DesperateAct3NeedleSnapshot> parallaxNeedles,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float op = Math.Clamp(opacity * snap.ScreenFadeOut01, 0f, 1f);
        if (op <= 0.01f)
            return;

        float time = snap.VoidTime;
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f + snap.ScreenShakePx;

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Vector2 minaSc = ProjectDesperateStarPoint(vpCenter, vpSize, snap.MinaNormPos, snap.MinaDepthZ);
        Vector2 playerSc = ProjectDesperateStarPoint(vpCenter, vpSize, snap.PlayerNormPos, snap.PlayerDepthZ);

        // 1. В финальном баллистическом падении справа сверху — КОЛОССАЛЬНЫЙ ореол, сжимающиеся кольца и вектор перехвата!
        if (snap.IsBallisticFinale && snap.MinaVisible)
        {
            float p = Math.Clamp(snap.CrossProgress01, 0f, 1f);
            float pulse = 0.86f + 0.14f * MathF.Sin(time * 30f);
            float ringD = MathHelper.Lerp(540f, 92f, p);

            sb.Draw(bloom, minaSc, null, Emission(new Color(255, 16, 48), (0.58f + 0.40f * p) * pulse * op),
                0f, bloomOrig, MathHelper.Lerp(380f, 760f, p) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, minaSc, null, Emission(Color.White, (0.65f + 0.35f * p) * op),
                0f, bloomOrig, MathHelper.Lerp(150f, 310f, p) / bloom.Width, SpriteEffects.None, 0f);

            // Два огромных сжимающихся кольца-прицела вокруг гигантской звезды Мины!
            sb.Draw(shock, minaSc, null, Emission(new Color(255, 24, 58), (0.72f + 0.28f * p) * op),
                time * 5.2f, shockOrig, (ringD * 1.15f) / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, minaSc, null, Emission(Color.White, (0.76f + 0.24f * p) * op),
                -time * 6.5f, shockOrig, (ringD * 0.72f) / shock.Width, SpriteEffects.None, 0f);

            // Яркая диагональная лазурная линия перехвата из левого нижнего угла прямо в огромную звезду Мины!
            Vector2 blCorner = new(0f, vpSize.Y);
            Vector2 toIntercept = minaSc - blCorner;
            float bLen = toIntercept.Length();
            if (bLen > 12f)
            {
                float bRot = toIntercept.ToRotation();
                sb.Draw(ribbon, blCorner, null, Emission(new Color(48, 206, 255), 0.42f * pulse * op),
                    bRot, ribOrig, new Vector2(bLen / ribbon.Width, 12f / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, blCorner, null, Emission(Color.White, 0.65f * pulse * op),
                    bRot, ribOrig, new Vector2(bLen / ribbon.Width, 3.5f / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Алая звезда Мины: в финальном баллистическом падении — ОГРОМНАЯ пылающая звезда (`2.35×`), которую невозможно не увидеть!
        if (snap.MinaVisible)
        {
            DrawDesperateZStarAndTrail(
                sb, vpCenter, vpSize,
                snap.MinaNormPos, snap.MinaDepthZ,
                minaTrail,
                outerColor: new Color(255, 18, 52),
                midColor: new Color(255, 108, 86),
                coreColor: Color.White,
                opacity: op,
                time: time,
                trailWidthScale: snap.IsBallisticFinale ? 2.35f : 1.52f,
                attackFlare01: snap.MinaAttackGlow01,
                starSizeMultiplier: snap.IsBallisticFinale ? 2.35f : 1.0f
            );
        }

        // 3. Яркий КРАСНЫЙ КРЕСТ-ТЕЛЕГРАФ на звезде Мины
        if (snap.CrossTelegraphActive && snap.MinaVisible)
        {
            float p = Math.Clamp(snap.CrossProgress01, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - p, 2.2f);
            float crossLen = snap.IsBallisticFinale
                ? MathHelper.Lerp(380f, 1040f, ease)
                : MathHelper.Lerp(175f, 540f, ease);
            float crossThick = MathHelper.Lerp(12f, 40f, MathF.Sin(p * MathHelper.Pi));

            if (!snap.IsBallisticFinale && snap.PlayerVisible)
            {
                Vector2 aim = playerSc - minaSc;
                float aLen = aim.Length();
                if (aLen > 8f)
                {
                    float aRot = aim.ToRotation();
                    sb.Draw(ribbon, minaSc, null, Emission(new Color(255, 18, 52), (0.42f + 0.52f * p) * op),
                        aRot, ribOrig, new Vector2(aLen / ribbon.Width, MathHelper.Lerp(6f, 20f, p) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, minaSc, null, Emission(Color.White, 0.92f * p * op),
                        aRot, ribOrig, new Vector2(aLen / ribbon.Width, MathHelper.Lerp(2f, 5.5f, p) / ribbon.Height), SpriteEffects.None, 0f);
                }
            }

            if (p > 0.25f)
            {
                float bTick = MathF.Floor(time * 28f);
                for (int b = 0; b < 2; b++)
                {
                    float bAng = (b * MathHelper.Pi) + MathF.Sin(bTick * 3.1f + b * 7.7f) * 1.4f;
                    Vector2 bEnd = minaSc + bAng.ToRotationVector2() * (95f + 135f * p);
                    DrawUltraHDLightning(
                        sb: sb,
                        startScreenPos: minaSc,
                        endScreenPos: bEnd,
                        seed: bTick * 5.3f + b * 19.7f,
                        thicknessPx: 2.2f + 1.8f * p,
                        maxDisplacementPx: 22f,
                        opacity: 0.85f * p * op,
                        darkShadowColor: new Color(36, 2, 10),
                        primaryGlowColor: new Color(255, 20, 56),
                        coreColor: Color.White,
                        spawnBranches: false
                    );
                }
            }

            DrawSharpCrossFlare(
                screenPos: minaSc,
                forwardRotation: snap.IsBallisticFinale ? -0.68f : (playerSc - minaSc).ToRotation(),
                progress: 0.14f + 0.56f * p,
                maxLengthPx: crossLen,
                maxThicknessPx: Math.Max(14f, crossThick),
                darkColor: new Color(26, 2, 10),
                glowColor: new Color(255, 18, 52),
                coreColor: Color.White,
                opacity: op,
                crossRatio: 0.94f
            );
        }

        // 4. Синяя звезда игрока с 3D-шейдерным хвостом
        if (snap.PlayerVisible)
        {
            DrawDesperateZStarAndTrail(
                sb, vpCenter, vpSize,
                snap.PlayerNormPos, snap.PlayerDepthZ,
                playerTrail,
                outerColor: new Color(18, 118, 255),
                midColor: new Color(82, 224, 255),
                coreColor: Color.White,
                opacity: op,
                time: time,
                trailWidthScale: 1.52f,
                attackFlare01: snap.PlayerAttackGlow01
            );
        }

        // 5. БРИТВЕННО-ЧЁТКИЕ ОБЪЁМНЫЕ 3D-КЛЭШИ (НОЛЬ БЛЮРА!)
        for (int bi = 0; bi < clashBursts.Length; bi++)
        {
            DrawDesperateAct3PerpendicularClashBurst(sb, vpCenter, vpSize, in clashBursts[bi], op, time);
        }

        // 6. БРИТВЕННО-ЧЁТКИЕ ДВУСТОРОННИЕ БЕЛО-КРАСНЫЕ 3D PARALLAX NEEDLES (НОЛЬ БЛЮРА!)
        if (parallaxNeedles.Length > 0)
            DrawDesperateAct3ParallaxNeedles(sb, vpCenter, vpSize, parallaxNeedles, op);

        // 7. Счётчик дуэли звёзд (`N / 15`) и подсказка `DASH!` (без тряски HUD)
        Vector2 uiCenter = vpSize * 0.5f;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (snap.ShowDuelCounter && snap.ClashesTarget > 0)
        {
            string cnt = $"{snap.ClashesDone} / {snap.ClashesTarget}";
            Vector2 sz = font.MeasureString(cnt);
            Vector2 pos = new(uiCenter.X, vpSize.Y * 0.79f);
            Vector2 orig = sz * 0.5f;
            float sc = 1.15f + 0.34f * snap.ClashFlash01;

            Color outCol = new Color(6, 4, 12) * (0.96f * op);
            Color fillCol = Color.Lerp(new Color(255, 224, 230), Color.White, snap.ClashFlash01 * 0.85f) * op;
            sb.DrawString(font, cnt, pos + new Vector2(-2f, 0f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
            sb.DrawString(font, cnt, pos + new Vector2(2f, 0f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
            sb.DrawString(font, cnt, pos + new Vector2(0f, -2f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
            sb.DrawString(font, cnt, pos + new Vector2(0f, 2f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
            sb.DrawString(font, cnt, pos, fillCol, 0f, orig, sc, SpriteEffects.None, 0f);

            float spacing = snap.ClashesTarget > 10 ? 10.5f : 13f;
            float startX = pos.X - ((snap.ClashesTarget - 1) * spacing * 0.5f);
            float pipY = pos.Y + 20f;
            for (int i = 0; i < snap.ClashesTarget; i++)
            {
                bool filled = i < snap.ClashesDone;
                Vector2 pp = new(startX + i * spacing, pipY);
                float pSz = filled ? 13.5f : 8.5f;
                sb.Draw(diamond, pp, null, Emission(filled ? new Color(255, 58, 86) : new Color(90, 96, 124), (filled ? 0.96f : 0.45f) * op),
                    0f, diamOrig, new Vector2(pSz / diamond.Width, (pSz * 0.48f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        if (snap.ShowFinalDashPrompt)
        {
            const string prompt = "PRESS DASH!";
            DynamicSpriteFont bigFont = FontAssets.DeathText.Value;
            Vector2 pSz = bigFont.MeasureString(prompt);
            float pulse = 0.90f + 0.14f * MathF.Sin(time * 32f);
            Vector2 pPos = new(vpSize.X * 0.50f, vpSize.Y * 0.78f);
            Vector2 pOrig = pSz * 0.5f;
            float pScale = 1.24f * pulse;

            sb.Draw(bloom, pPos, null, Emission(new Color(255, 28, 64), 0.54f * pulse * op),
                0f, bloomOrig, new Vector2(460f / bloom.Width, 125f / bloom.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, pPos, null, Emission(new Color(62, 214, 255), 0.42f * pulse * op),
                0f, bloomOrig, new Vector2(360f / bloom.Width, 92f / bloom.Height), SpriteEffects.None, 0f);
            Color outCol = new Color(6, 4, 14) * op;
            sb.DrawString(bigFont, prompt, pPos + new Vector2(-3f, 0f), outCol, 0f, pOrig, pScale, SpriteEffects.None, 0f);
            sb.DrawString(bigFont, prompt, pPos + new Vector2(3f, 0f), outCol, 0f, pOrig, pScale, SpriteEffects.None, 0f);
            sb.DrawString(bigFont, prompt, pPos + new Vector2(0f, -3f), outCol, 0f, pOrig, pScale, SpriteEffects.None, 0f);
            sb.DrawString(bigFont, prompt, pPos + new Vector2(0f, 3f), outCol, 0f, pOrig, pScale, SpriteEffects.None, 0f);
            sb.DrawString(bigFont, prompt, pPos, Color.White * op, 0f, pOrig, pScale, SpriteEffects.None, 0f);
        }
    }

    private static void DrawDesperateAct3ParallaxNeedles(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        ReadOnlySpan<DesperateAct3NeedleSnapshot> needles,
        float op)
    {
        Texture2D ray = ElongatedNeedleRay;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color cHotCrimson = new(255, 16, 46);
        Color cBrightScarlet = new(255, 86, 112);
        Color cPureWhite = Color.White;

        for (int i = 0; i < needles.Length; i++)
        {
            ref readonly DesperateAct3NeedleSnapshot n = ref needles[i];
            float p = Math.Clamp(n.Life01, 0f, 1f);
            if (p >= 0.995f)
                continue;

            float fade = MathF.Pow(1f - p, 1.32f) * op;
            if (fade <= 0.015f)
                continue;

            float z = Math.Max(0.14f, n.DepthZ);
            Vector2 sc = ProjectDesperateStarPoint(vpCenter, vpSize, n.PosNorm, z);
            if (sc.X < -320f || sc.X > vpSize.X + 320f || sc.Y < -320f || sc.Y > vpSize.Y + 320f)
                continue;

            Vector2 prevSc = ProjectDesperateStarPoint(vpCenter, vpSize, n.PosNorm - n.VelNorm * 2.4f, z + 0.045f);
            Vector2 delta = sc - prevSc;
            float speedPx = delta.Length();
            Vector2 dir = speedPx > 0.5f ? (delta / speedPx) : n.VelNorm.SafeNormalize(Vector2.UnitX);
            float rot = dir.ToRotation();

            float perspScale = Math.Clamp(0.94f / z, 0.34f, 4.0f);
            float lenPx = Math.Clamp((42f + speedPx * 2.35f) * n.LengthScale * perspScale * (1f - p * 0.25f), 16f, 420f);
            float thickPx = Math.Clamp((3.4f + 2.8f * n.LengthScale) * perspScale * (1f - p * 0.40f), 1.5f, 16f);

            // Больше ослепительного БЕЛОГО (60% чисто-белые иглы, 40% белые с алым ореолом!)
            Color glowCol = n.ColorKind switch
            {
                0 => cPureWhite,
                1 => cHotCrimson,
                _ => Color.Lerp(cPureWhite, cBrightScarlet, 0.42f)
            };

            Vector2 tailPos = sc - dir * (lenPx * 0.78f);
            sb.Draw(ray, tailPos, null, Emission(glowCol, 0.96f * fade),
                rot, rayOrig, new Vector2(lenPx / ray.Width, (thickPx * 2.25f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc - dir * (lenPx * 0.24f), null, Emission(cPureWhite, 1.0f * fade),
                rot, diamOrig, new Vector2((lenPx * 0.76f) / diamond.Width, (thickPx * 1.06f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawDesperate3DOutgoingLightning(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        Vector2 originNorm,
        float originZ,
        Vector2 axis,
        Vector2 perp,
        float progress01,
        float seed,
        float op,
        float time)
    {
        if (progress01 >= 0.78f)
            return;

        float boltFade = MathF.Pow(1f - progress01 / 0.78f, 1.12f) * op;
        if (boltFade <= 0.015f)
            return;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color cCrimson = new(255, 16, 46);
        Color cScarlet = new(255, 92, 118);
        Color cWhite = Color.White;

        float reachEase = 1f - MathF.Pow(1f - Math.Clamp(progress01 / 0.26f, 0f, 1f), 2.8f);
        float flickStep = MathF.Floor(time * 34f);

        const int boltCount = 10;
        const int segs = 7;

        for (int b = 0; b < boltCount; b++)
        {
            float bSeed = seed + b * 31.7f + flickStep * 5.3f;

            Vector2 dirXY;
            float deltaZ;
            if (b < 4)
            {
                float ang = (b * MathHelper.PiOver2) + 0.42f + (Hash01(seed + b * 7.1f) - 0.5f) * 0.55f;
                dirXY = ang.ToRotationVector2() * (0.42f + 0.26f * Hash01(seed + b * 11.3f));
                deltaZ = -(originZ - (0.17f + 0.12f * Hash01(seed + b * 13.7f)));
            }
            else if (b < 8)
            {
                float side = (b & 1) == 0 ? 1f : -1f;
                float fan = ((b - 4) / 2 == 0 ? -0.34f : 0.34f) + (Hash01(seed + b * 17.9f) - 0.5f) * 0.22f;
                dirXY = (perp * side).RotatedBy(fan) * (1.25f + 0.45f * Hash01(seed + b * 19.3f));
                deltaZ = (Hash01(seed + b * 23.1f) - 0.5f) * 0.42f;
            }
            else
            {
                float side = b == 8 ? 1f : -1f;
                dirXY = (axis * side + perp * (Hash01(seed + b * 29.1f) - 0.5f)).SafeNormalize(axis) * 1.10f;
                deltaZ = 1.65f + 1.25f * Hash01(seed + b * 37.3f);
            }

            Vector2 prevSc = ProjectDesperateStarPoint(vpCenter, vpSize, originNorm, originZ);
            float prevZ = originZ;

            for (int s = 1; s <= segs; s++)
            {
                float t = (s / (float)segs) * reachEase;
                float env = MathF.Sin((s / (float)segs) * MathHelper.Pi);
                float jx = (Hash01(bSeed + s * 11.3f) * 2f - 1f) * 0.14f * env;
                float jy = (Hash01(bSeed + s * 17.9f) * 2f - 1f) * 0.14f * env;
                float jz = (Hash01(bSeed + s * 23.7f) * 2f - 1f) * 0.12f * env;

                Vector2 curNorm = originNorm + dirXY * t + new Vector2(jx, jy);
                float curZ = Math.Max(0.14f, originZ + deltaZ * t + jz);
                Vector2 curSc = ProjectDesperateStarPoint(vpCenter, vpSize, curNorm, curZ);

                Vector2 segVec = curSc - prevSc;
                float segLen = segVec.Length();
                if (segLen > 1f && segLen < 2200f)
                {
                    float segRot = segVec.ToRotation();
                    float midZ = (prevZ + curZ) * 0.5f;
                    float perspThick = Math.Clamp(0.92f / midZ, 0.35f, 3.8f);
                    float taper = 1f - (s / (float)(segs + 1)) * 0.52f;
                    float baseW = (b < 4 ? 6.8f : 5.0f) * perspThick * taper * (0.45f + 0.55f * boltFade);

                    // Половина 3D-молний — ослепительно БЕЛЫЕ с тончайшей алой кромкой, вторая половина — белое ядро с алым ореолом!
                    bool whiteLeadBolt = (b & 1) == 0;
                    Color boltOuter = whiteLeadBolt ? Color.Lerp(cWhite, cScarlet, 0.28f) : cCrimson;
                    Color boltMid = whiteLeadBolt ? cWhite : Color.Lerp(cWhite, cScarlet, 0.45f);
                    float whiteCoreMul = whiteLeadBolt ? 1.28f : 0.92f;

                    sb.Draw(ribbon, prevSc, null, Emission(boltOuter, 0.88f * boltFade),
                        segRot, ribOrig, new Vector2((segLen + 3f) / ribbon.Width, (baseW * 3.0f) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prevSc, null, Emission(boltMid, 0.96f * boltFade),
                        segRot, ribOrig, new Vector2((segLen + 2f) / ribbon.Width, (baseW * 1.65f) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, prevSc, null, Emission(cWhite, 1.0f * boltFade),
                        segRot, ribOrig, new Vector2((segLen + 2f) / ribbon.Width, (baseW * whiteCoreMul) / ribbon.Height), SpriteEffects.None, 0f);

                    if (s is 2 or 4 && Hash01(bSeed + s * 41.1f) < 0.72f)
                    {
                        float brAng = segRot + (Hash01(bSeed + s * 53.7f) > 0.5f ? 1f : -1f) * (0.42f + 0.38f * Hash01(bSeed + s * 61.3f));
                        float brLen = segLen * (0.65f + 0.75f * Hash01(bSeed + s * 71.9f));
                        Vector2 brEnd = curSc + brAng.ToRotationVector2() * brLen;
                        sb.Draw(ribbon, curSc, null, Emission(whiteLeadBolt ? cWhite : cScarlet, 0.82f * boltFade),
                            brAng, ribOrig, new Vector2(brLen / ribbon.Width, (baseW * 1.9f) / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, curSc, null, Emission(cWhite, 0.98f * boltFade),
                            brAng, ribOrig, new Vector2((brLen * 0.92f) / ribbon.Width, (baseW * 0.72f) / ribbon.Height), SpriteEffects.None, 0f);

                        if (b < 4 && s == 4)
                        {
                            sb.Draw(bloom, brEnd, null, Emission(whiteLeadBolt ? cWhite : cCrimson, 0.62f * boltFade),
                                0f, bloomOrig, (52f * perspThick) / bloom.Width, SpriteEffects.None, 0f);
                        }
                    }
                }

                prevSc = curSc;
                prevZ = curZ;
            }
        }
    }

    /// <summary>
    /// ЧЁТКИЙ ОБЪЁМНЫЙ 3D-КЛЭШ ЗВЁЗД (v107 — БРИТВЕННАЯ ЧЁТКОСТЬ, КОМПАКТНЫЕ SHOCKWAVE,
    /// ГЛУБОКИЙ 3D-ОБЪЁМ ЗАДНИЙ/ЯДРО/ПЕРЕДНИЙ ПЛАН И ХЛЁСТКИЙ ВЗРЫВ ЭНЕРГИИ ВО ВСЕ СТОРОНЫ!):
    /// </summary>
    private static void DrawDesperateAct3PerpendicularClashBurst(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        in DesperateAct3ClashBurstSnapshot b,
        float op,
        float time)
    {
        float p = Math.Clamp(b.Age01, 0f, 1f);
        if (p >= 0.995f)
            return;

        float fade = MathF.Pow(1f - p, 1.25f) * op;
        if (fade <= 0.015f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        Vector2 centerSc = ProjectDesperateStarPoint(vpCenter, vpSize, b.CenterNorm, b.DepthZ);
        Vector2 axis = b.ClashAxis2D.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-axis.Y, axis.X);
        float axisAngle = axis.ToRotation();
        float ease = 1f - MathF.Pow(1f - p, 2.8f);

        Color cCrimson = new(255, 16, 46);
        Color cScarlet = new(255, 86, 112);
        Color cWhite = Color.White;
        Color cDeepBlood = new(26, 2, 8);

        // =====================================================================
        // СЛОЙ 1 (ЗАДНИЙ 3D-ПЛАН — УХОДИТ В ГЛУБИНУ ЗА ЯДРОМ!)
        // =====================================================================
        // Дальние 3D-искры и осколки (sinT < 0 -> улетают вглубь Z за ядро, мелкие и насыщенно-багровые!)
        const int total3DParticles = 64;
        float maxRadius = 460f;
        for (int passDepth = 0; passDepth < 2; passDepth++)
        {
            // passDepth 0 = ЗА ядром (sinT < 0), passDepth 1 = рисуем ПОСЛЕ ядра (ПЕРЕД ядром, на камеру!)
            if (passDepth == 1)
            {
                // =====================================================================
                // СЛОЙ 2 (ОБЪЁМНОЕ 3D-ЯДРО + НЕБОЛЬШОЙ ХЛЁСТКИЙ ВЗРЫВ ЭНЕРГИИ ВО ВСЕ СТОРОНЫ!)
                // =====================================================================
                // A. 3D-сфера ядра: тёмное глубинное затмение + алая плазменная оболочка + ослепительный белый центр
                //    (тёмное кольцо подчёркивает объём сферы в 3D вместо плоского белого пятна!)
                float coreBurstP = Math.Clamp(p / 0.42f, 0f, 1f);
                float coreBurstEase = 1f - MathF.Pow(1f - coreBurstP, 3.0f);
                float coreBurstFade = MathF.Pow(1f - coreBurstP, 1.35f) * op;

                if (coreBurstFade > 0.015f)
                {
                    // Объёмный сферический ореол + тёмный объёмный край затмения
                    float sphereD = MathHelper.Lerp(64f, 255f, coreBurstEase);
                    sb.Draw(bloom, centerSc, null, Emission(cCrimson, 0.85f * coreBurstFade),
                        0f, bloomOrig, (sphereD * 1.65f) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(bloom, centerSc, null, Surface(cDeepBlood, 0.72f * coreBurstFade),
                        0f, bloomOrig, (sphereD * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                    // Сферическая оболочка взрыва энергии (чёткий компактный шар энергии!)
                    sb.Draw(shock, centerSc, null, Emission(cCrimson, 0.98f * coreBurstFade),
                        time * 5f, shockOrig, (sphereD * 1.06f) / shock.Width, SpriteEffects.None, 0f);
                    sb.Draw(shock, centerSc, null, Emission(cWhite, 0.96f * coreBurstFade),
                        -time * 6f, shockOrig, (sphereD * 0.96f) / shock.Width, SpriteEffects.None, 0f);
                    // Ослепительное горячее 3D-ядро с лёгким объёмным бликом
                    sb.Draw(bloom, centerSc, null, Emission(cWhite, 1.0f * coreBurstFade),
                        0f, bloomOrig, (sphereD * 0.82f) / bloom.Width, SpriteEffects.None, 0f);

                    // ПУНКТ 6: КОМПАКТНЫЙ РЕЗКИЙ ВЗРЫВ ЭНЕРГИИ ВО ВСЕ СТОРОНЫ (22 острых пика + 30 горячих осколков!)
                    const int spikeCount = 22;
                    for (int sp = 0; sp < spikeCount; sp++)
                    {
                        float sSeed = b.Seed + sp * 17.31f;
                        float sAng = (sp / (float)spikeCount) * MathHelper.TwoPi + (Hash01(sSeed) - 0.5f) * 0.22f;
                        float sLen = MathHelper.Lerp(58f, 245f, Hash01(sSeed + 2.7f)) * coreBurstEase;
                        float sThick = MathHelper.Lerp(5.5f, 16.5f, Hash01(sSeed + 5.1f)) * (1f - coreBurstP * 0.55f);
                        Vector2 sDir = sAng.ToRotationVector2();
                        Vector2 sStart = centerSc + sDir * (14f + 42f * coreBurstEase);

                        Color spikeGlow = (sp % 3 != 2) ? cWhite : cCrimson;
                        sb.Draw(ray, sStart, null, Emission(spikeGlow, 0.96f * coreBurstFade),
                            sAng, rayOrig, new Vector2(sLen / ray.Width, (sThick * 2.0f) / ray.Height), SpriteEffects.None, 0f);
                        sb.Draw(diamond, sStart + sDir * (sLen * 0.34f), null, Emission(cWhite, 1.0f * coreBurstFade),
                            sAng, diamOrig, new Vector2((sLen * 0.74f) / diamond.Width, (sThick * 0.92f) / diamond.Height), SpriteEffects.None, 0f);
                    }

                    // 30 резких всенаправленных искр-капель взрыва энергии вокруг ядра
                    const int fleckCount = 30;
                    for (int fl = 0; fl < fleckCount; fl++)
                    {
                        float fSeed = b.Seed + 91.3f + fl * 13.7f;
                        float fAng = Hash01(fSeed) * MathHelper.TwoPi;
                        float fDist = (28f + 220f * Hash01(fSeed + 1.9f)) * coreBurstEase;
                        float fZ = 0.65f + 0.65f * Hash01(fSeed + 3.7f);
                        float fScale = 1f / fZ;
                        Vector2 fPos = centerSc + fAng.ToRotationVector2() * (fDist * fScale);
                        float fLen = (14f + 28f * Hash01(fSeed + 6.1f)) * fScale * (1f - coreBurstP * 0.4f);
                        float fW = (2.8f + 3.6f * Hash01(fSeed + 8.3f)) * fScale;

                        sb.Draw(diamond, fPos, null, Emission((fl % 3 != 2) ? cWhite : cCrimson, 1.0f * coreBurstFade),
                            fAng, diamOrig, new Vector2(fLen / diamond.Width, fW / diamond.Height), SpriteEffects.None, 0f);
                    }
                }

                // B. 3D-ДУГИ ОРБИТАЛЬНОЙ ЭНЕРГИИ ВОКРУГ СФЕРЫ УДАРА (2 скрещённые 3D-орбиты под разными углами наклона!)
                if (p < 0.62f)
                {
                    float orbEase = 1f - MathF.Pow(1f - p / 0.62f, 2.5f);
                    float orbFade = MathF.Pow(1f - p / 0.62f, 1.35f) * op;
                    float orbD = MathHelper.Lerp(82f, 340f, orbEase);
                    Vector2 orbScaleA = new((orbD * 0.36f) / shock.Width, orbD / shock.Height);
                    Vector2 orbScaleB = new((orbD * 0.92f) / shock.Width, (orbD * 0.34f) / shock.Height);
                    sb.Draw(shock, centerSc, null, Emission(cWhite, 0.94f * orbFade), axisAngle + 0.55f, shockOrig, orbScaleA, SpriteEffects.None, 0f);
                    sb.Draw(shock, centerSc, null, Emission(Color.Lerp(cWhite, cCrimson, 0.42f), 0.90f * orbFade), axisAngle - 0.45f, shockOrig, orbScaleB, SpriteEffects.None, 0f);
                }

                // C. ПУНКТ 1: ВСЕГО 2 ЧЁТКИХ КОМПАКТНЫХ ПЕРПЕНДИКУЛЯРНЫХ 2.5D SHOCKWAVE-КОЛЬЦА (420 px и 300 px вместо 980 px!)
                for (int ring = 0; ring < 2; ring++)
                {
                    float rp = Math.Clamp((p - ring * 0.06f) / 0.82f, 0f, 1f);
                    if (rp <= 0.005f || rp >= 1f) continue;
                    float rEase = 1f - MathF.Pow(1f - rp, 2.5f);
                    float rFade = MathF.Pow(1f - rp, 1.42f) * op;
                    float diamY = MathHelper.Lerp(54f, ring == 0 ? 420f : 300f, rEase);
                    float foreshorten = ring == 0 ? 0.28f : 0.34f;
                    Vector2 sc25D = new((diamY * foreshorten) / shock.Width, diamY / shock.Height);

                    Vector2 rPos = centerSc + axis * ((ring == 0 ? -12f : +16f) * rEase);
                    sb.Draw(shock, rPos, null, Emission(cCrimson, 0.78f * rFade), axisAngle, shockOrig, sc25D * 1.05f, SpriteEffects.None, 0f);
                    sb.Draw(shock, rPos, null, Emission(cWhite, 1.0f * rFade), axisAngle, shockOrig, sc25D, SpriteEffects.None, 0f);
                    sb.Draw(shock, rPos, null, Emission(cWhite, 0.92f * rFade), axisAngle, shockOrig, sc25D * 0.95f, SpriteEffects.None, 0f);
                }

                // D. Чёткий перпендикулярный световой срез + резкий бело-красный X-крест
                float discLen = MathHelper.Lerp(170f, 520f, ease);
                float discThick = MathHelper.Lerp(34f, 4f, p);
                sb.Draw(diamond, centerSc, null, Emission(cCrimson, 0.92f * fade),
                    axisAngle + MathHelper.PiOver2, diamOrig, new Vector2(discLen / diamond.Width, (discThick * 1.75f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, centerSc, null, Emission(cWhite, 0.99f * fade),
                    axisAngle + MathHelper.PiOver2, diamOrig, new Vector2((discLen * 0.94f) / diamond.Width, (discThick * 0.65f) / diamond.Height), SpriteEffects.None, 0f);

                if (p < 0.45f)
                {
                    DrawSharpCrossFlare(
                        screenPos: centerSc,
                        forwardRotation: axisAngle + MathHelper.PiOver4,
                        progress: p / 0.45f,
                        maxLengthPx: 540f,
                        maxThicknessPx: 30f * (1f - p / 0.45f),
                        darkColor: cDeepBlood,
                        glowColor: cCrimson,
                        coreColor: cWhite,
                        opacity: fade,
                        crossRatio: 0.92f
                    );
                }

                // E. 10 БРИТВЕННО-ЧЁТКИХ ИСХОДЯЩИХ 3D-МОЛНИЙ (на камеру, по бокам и в глубину!)
                DrawDesperate3DOutgoingLightning(sb, vpCenter, vpSize, b.CenterNorm, b.DepthZ, axis, perp, p, b.Seed, op, time);
            }

            // 3D-частицы с честной сортировкой по Z (passDepth 0: ЗА ядром, passDepth 1: ПЕРЕД ядром -> реальный 3D-объём!)
            for (int i = 0; i < total3DParticles; i++)
            {
                float pSeed = b.Seed + i * 19.37f;
                float speedMul = 0.52f + 1.02f * Hash01(pSeed + 2.3f);
                float travel = ease * maxRadius * speedMul;

                bool isFront;
                Vector2 offsetScreen;
                float partZ;

                if (i < 40)
                {
                    float theta = (i / 40f) * MathHelper.TwoPi + (Hash01(pSeed) - 0.5f) * 0.24f;
                    float cosT = MathF.Cos(theta);
                    float sinT = MathF.Sin(theta);
                    isFront = sinT >= 0f;
                    if ((passDepth == 0 && isFront) || (passDepth == 1 && !isFront))
                        continue;

                    float zOffset = -sinT * (travel / 390f) * 0.86f;
                    partZ = Math.Max(0.18f, b.DepthZ + zOffset);
                    float pScale = Math.Clamp(b.DepthZ / partZ, 0.34f, 4.0f);
                    float axisScatter = (Hash01(pSeed + 5.7f) - 0.5f) * 86f * ease;
                    offsetScreen = perp * (cosT * travel * pScale) + axis * ((sinT * 0.30f * travel + axisScatter) * pScale);
                }
                else
                {
                    float zDir = (Hash01(pSeed + 3.9f) * 2f - 1f);
                    isFront = zDir <= 0f;
                    if ((passDepth == 0 && isFront) || (passDepth == 1 && !isFront))
                        continue;

                    float side = (i & 1) == 0 ? 1f : -1f;
                    float coneSpread = (Hash01(pSeed + 1.7f) * 2f - 1f) * 0.52f;
                    Vector2 dir2D = (axis * side).RotatedBy(coneSpread);
                    partZ = Math.Max(0.20f, b.DepthZ + zDir * 0.55f * ease);
                    float pScale = Math.Clamp(b.DepthZ / partZ, 0.36f, 3.4f);
                    offsetScreen = dir2D * (travel * 1.10f * pScale);
                }

                float perspScale = Math.Clamp(b.DepthZ / partZ, 0.34f, 4.0f);
                Vector2 pos = centerSc + offsetScreen;
                Vector2 velDir = offsetScreen.SafeNormalize(perp);
                float pRot = velDir.ToRotation();
                float pLen = Math.Clamp((26f + 56f * Hash01(pSeed + 8.1f)) * perspScale * (1f - p * 0.30f), 10f, 250f);
                float pThick = Math.Clamp((2.8f + 4.8f * Hash01(pSeed + 11.9f)) * perspScale * (1f - p * 0.40f), 1.4f, 16f);

                // Ближние частицы ярче и ослепительнее, дальние за ядром — глубже и контрастнее!
                float depthAlpha = (isFront ? 1.0f : 0.56f) * fade;
                Color pCol = isFront
                    ? ((i % 3 != 1) ? cWhite : cCrimson)
                    : ((i & 1) == 0 ? Color.Lerp(cWhite, cScarlet, 0.48f) : cCrimson);

                sb.Draw(ray, pos - velDir * (pLen * 0.5f), null, Emission(pCol, 0.94f * depthAlpha),
                    pRot, rayOrig, new Vector2(pLen / ray.Width, (pThick * 2.25f) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Emission(cWhite, (isFront ? 0.99f : 0.70f) * depthAlpha),
                    pRot, diamOrig, new Vector2((pLen * 0.52f) / diamond.Width, pThick / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// КУЛЬМИНАЦИЯ АКТА 3 (МОМЕНТ ФИНАЛЬНОГО 3D-СТОЛКНОВЕНИЯ — ПУНКТ 8!):
    /// Кристально-белый экран, а из-за спины Мины вырывается ВЕСЬ БУКЕТ ЕЁ PALMHIT В УГОЛЬНО-ЧЁРНОЙ ТУШИ:
    /// - Чёрный пространственный разлом (Dimensional Tear) поперёк пробоя;
    /// - 24 чёрных радиальных луча (Sunburst) + 18-лучевой чёрный GodRayPillar;
    /// - Гигантский кипящий чёрный AlchemicalBeam + чёрный SeraphicRiftSlash;
    /// - 23 бритвенных чёрных языка пламени + 2 чёрных компрессионных фронта + 6 разгоняющихся 2.5D чёрных shockwave;
    /// - Чёрный главный разряд `DrawCrimsonLightning(blackMode: true)` + 7 гигантских ветвистых чёрных `DrawUltraHDLightning`;
    /// - 84 чёрных пронзающих ParallaxNeedles + 24 клуба чёрного дыма + рваные трещины пространства + экранный шейк!
    /// </summary>
    public static void DrawDesperateAct3WhiteBlackClimax(
        SpriteBatch sb,
        in DesperateAct3WhiteBlackClimaxSnapshot snap,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float p = Math.Clamp(snap.Progress01, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f + snap.ScreenShakePx;
        float maxDim = Math.Max(viewportWidth, viewportHeight);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        // 1. Кристально-белый экран!
        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White);

        Color jetBlack = new(3, 3, 6);
        Color darkInk = new(14, 14, 22);
        Color smokeInk = new(38, 38, 50);

        Vector2 center = vpCenter + new Vector2(snap.ImpactNormPos.X * vpSize.X * 0.25f, snap.ImpactNormPos.Y * vpSize.Y * 0.25f);
        float angle = snap.ImpactAngleRad;
        Vector2 dir = angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        float surge = 1f - MathF.Pow(1f - Math.Clamp(p / 0.20f, 0f, 1f), 3.2f);
        float fade = Math.Clamp(1f - MathF.Pow(Math.Max(0f, (p - 0.68f) / 0.32f), 1.45f), 0f, 1f);
        float reach = maxDim * 1.32f;
        float plumeLen = MathHelper.Lerp(260f, reach, surge);

        // Точка выхода эффекта прямо ИЗ-ЗА СПИНЫ МИНЫ!
        Vector2 backExit = center + dir * (24f + 22f * surge);

        // 2. Диагональный угольно-чёрный след пролёта игрока из левого нижнего угла сквозь Мину!
        Vector2 entryPos = center - dir * (maxDim * 0.92f);
        Vector2 exitEnd = backExit + dir * plumeLen;
        Vector2 fullSlash = exitEnd - entryPos;
        float slashLen = fullSlash.Length();
        float slashW = MathHelper.Lerp(78f, 18f, p) * fade;
        sb.Draw(ribbon, entryPos, null, Surface(jetBlack, 0.98f * fade),
            angle, ribOrig, new Vector2(slashLen / ribbon.Width, (slashW * 1.85f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, entryPos, null, Surface(darkInk, 0.95f * fade),
            angle, rayOrig, new Vector2(slashLen / ray.Width, (slashW * 0.95f) / ray.Height), SpriteEffects.None, 0f);

        // 3. ПОЛНЫЙ ЧЁРНЫЙ БУКЕТ PALMHIT ИЗ-ЗА СПИНЫ МИНЫ!
        //    A. 24 клуба угольно-чёрного дыма / тушевого тумана (подложка объёма за спиной!)
        for (int sm = 0; sm < 24; sm++)
        {
            float smSeed = snap.Seed + sm * 23.1f;
            float smFrac = (sm / 23f) * 2f - 1f;
            float smAng = angle + smFrac * 0.72f + (Hash01(smSeed) - 0.5f) * 0.18f;
            float smDist = (35f + plumeLen * (0.14f + 0.72f * Hash01(smSeed + 1.9f))) * (0.35f + 0.65f * p);
            float smSize = MathHelper.Lerp(95f, 310f, Hash01(smSeed + 4.3f)) * (0.55f + 0.55f * surge);
            Vector2 smPos = backExit + smAng.ToRotationVector2() * smDist;
            sb.Draw(bloom, smPos, null, Surface(sm % 3 == 0 ? jetBlack : smokeInk, (0.36f + 0.28f * Hash01(smSeed + 7.1f)) * fade),
                smAng, bloomOrig, new Vector2((smSize * 1.45f) / bloom.Width, (smSize * 0.78f) / bloom.Height), SpriteEffects.None, 0f);
        }

        //    B. Чёрный пространственный разлом (Dimensional Tear) поперёк пробоя у спины Мины!
        float tearLen = MathHelper.Lerp(160f, 520f, surge);
        float tearW = MathHelper.Lerp(82f, 22f, p) * fade;
        sb.Draw(diamond, backExit, null, Surface(jetBlack, 0.99f * fade),
            angle + MathHelper.PiOver2, diamOrig, new Vector2(tearLen / diamond.Width, tearW / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, backExit, null, Surface(darkInk, 0.82f * fade),
            angle + MathHelper.PiOver2, bloomOrig, new Vector2((tearLen * 0.92f) / bloom.Width, (tearW * 2.2f) / bloom.Height), SpriteEffects.None, 0f);

        //    C. Чёрный 18-лучевой GodRayPillar + 24 радиальных луча (Sunburst) из спины!
        for (int gr = 0; gr < 18; gr++)
        {
            float gf = (gr / 17f) * 2f - 1f;
            float gAng = angle + gf * 0.66f + MathF.Sin(snap.Seed + gr * 2.9f) * 0.06f;
            float gLen = plumeLen * (0.72f + 0.34f * Hash01(snap.Seed + gr * 7.3f));
            float gW = MathHelper.Lerp(48f, 16f, MathF.Abs(gf)) * (0.65f + 0.35f * fade) * fade;
            sb.Draw(ribbon, backExit, null, Surface(gr % 2 == 0 ? jetBlack : darkInk, 0.72f * fade),
                gAng, ribOrig, new Vector2(gLen / ribbon.Width, gW / ribbon.Height), SpriteEffects.None, 0f);
        }

        for (int sr = 0; sr < 24; sr++)
        {
            float sAng = (sr / 24f) * MathHelper.TwoPi + p * 0.45f + snap.Seed;
            float sLen = MathHelper.Lerp(140f, 540f, Hash01(snap.Seed + sr * 5.7f)) * surge;
            float sW = MathHelper.Lerp(4f, 15f, Hash01(snap.Seed + sr * 9.3f)) * fade;
            sb.Draw(ray, backExit, null, Surface(jetBlack, 0.82f * fade),
                sAng, rayOrig, new Vector2(sLen / ray.Width, sW / ray.Height), SpriteEffects.None, 0f);
        }

        //    D. Гигантский кипящий чёрный AlchemicalBeam + чёрный SeraphicRiftSlash!
        float beamW = MathHelper.Lerp(168f, 34f, p) * fade;
        sb.Draw(ribbon, backExit, null, Surface(jetBlack, 0.98f * fade),
            angle, ribOrig, new Vector2((plumeLen * 0.96f) / ribbon.Width, (beamW * 1.45f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, backExit + dir * (plumeLen * 0.44f), null, Surface(jetBlack, 0.99f * fade),
            angle, diamOrig, new Vector2((plumeLen * 0.98f) / diamond.Width, (beamW * 1.15f) / diamond.Height), SpriteEffects.None, 0f);

        //    E. 23 бритвенных угольно-чёрных языка пламени (двухслойных)
        const int tongueCount = 23;
        for (int i = 0; i < tongueCount; i++)
        {
            float frac = (i / (float)(tongueCount - 1)) * 2f - 1f;
            float spreadAng = angle + frac * 0.68f + MathF.Sin(snap.Seed + i * 3.7f) * 0.08f;
            float lenMul = (1f - MathF.Abs(frac) * 0.28f) * (0.76f + 0.28f * Hash01(snap.Seed + i * 11.3f));
            float tLen = plumeLen * 1.02f * lenMul;
            float tThick = MathHelper.Lerp(68f, 16f, MathF.Abs(frac)) * fade;
            Vector2 tStart = backExit + spreadAng.ToRotationVector2() * (p * (72f + (i % 4) * 34f));

            sb.Draw(ray, tStart, null, Surface(smokeInk, 0.72f * fade),
                spreadAng, rayOrig, new Vector2((tLen * 1.05f) / ray.Width, (tThick * 1.55f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, tStart, null, Surface(i % 2 == 0 ? jetBlack : darkInk, 0.98f * fade),
                spreadAng, rayOrig, new Vector2(tLen / ray.Width, tThick / ray.Height), SpriteEffects.None, 0f);
        }

        //    F. 2 ближних чёрных компрессионных фронта + 6 разгоняющихся чёрных 2.5D shockwave-колец из спины Мины!
        for (int cf = 0; cf < 2; cf++)
        {
            float lt = (p - cf * 0.06f) / 0.45f;
            if (lt < 0f || lt >= 1f) continue;
            float tr = 1f - MathF.Pow(1f - lt, 2.2f);
            float d = 80f + tr * (380f - cf * 70f);
            float cFade = (1f - lt) * fade;
            Vector2 cPos = backExit + dir * (18f + tr * 190f);
            sb.Draw(shock, cPos, null, Surface(jetBlack, 0.98f * cFade),
                angle, shockOrig, new Vector2((d * 0.26f) / shock.Width, d / shock.Height), SpriteEffects.None, 0f);
        }

        for (int s = 0; s < 6; s++)
        {
            float local = (p - 0.038f * s) / (0.62f + 0.03f * s);
            if (local < 0f || local >= 1f) continue;
            float front = 1f - MathF.Pow(1f - local, 2.5f);
            float swTravel = 28f + front * reach * (0.90f - 0.085f * s);
            float swDiam = 74f + front * (880f - 62f * s);
            float rFade = (1f - local) * (1f - local) * fade;
            Vector2 swPos = backExit + dir * swTravel;
            Vector2 scale25D = new((swDiam * 0.34f) / shock.Width, swDiam / shock.Height);

            sb.Draw(shock, swPos, null, Surface(jetBlack, 0.98f * rFade), angle, shockOrig, scale25D * 1.08f, SpriteEffects.None, 0f);
            sb.Draw(shock, swPos, null, Surface(smokeInk, 0.78f * rFade), angle, shockOrig, scale25D * 0.90f, SpriteEffects.None, 0f);
        }

        //    G. 7 ГИГАНТСКИХ ВЕТВИСТЫХ УГОЛЬНО-ЧЁРНЫХ МОЛНИЙ ИЗ СПИНЫ МИНЫ (веером на весь экран!)
        float boltStep = MathF.Floor(time * 24f);
        for (int b = -3; b <= 3; b++)
        {
            float bAng = angle + b * 0.24f + MathF.Sin(boltStep + b * 5.3f + snap.Seed) * 0.09f;
            float bLen = plumeLen * (b == 0 ? 1.12f : (Math.Abs(b) == 1 ? 0.94f : 0.78f));
            Vector2 bEnd = backExit + bAng.ToRotationVector2() * bLen;

            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: backExit + perp * (b * 9f),
                endScreenPos: bEnd,
                seed: boltStep * 4.3f + snap.Seed + b * 19.1f,
                thicknessPx: b == 0 ? 10.5f : (Math.Abs(b) == 1 ? 6.5f : 4.2f),
                maxDisplacementPx: 58f,
                opacity: 0.99f * fade,
                darkShadowColor: jetBlack,
                primaryGlowColor: darkInk,
                coreColor: jetBlack,
                spawnBranches: true
            );
        }

        //    H. 84 угольно-чёрных пронзающих ParallaxNeedles & осколков туши из спины Мины + вокруг удара!
        for (int n = 0; n < 84; n++)
        {
            float nSeed = snap.Seed + n * 13.7f;
            bool backCone = n < 60;
            float nAng = backCone
                ? (angle + (Hash01(nSeed) * 2f - 1f) * 0.85f)
                : (Hash01(nSeed) * MathHelper.TwoPi);
            float nDist = MathHelper.Lerp(28f, maxDim * (backCone ? (0.48f + 0.56f * Hash01(nSeed + 2.3f)) : (0.28f + 0.42f * Hash01(nSeed + 2.3f))), surge) * (0.42f + 0.58f * p);
            float nLen = MathHelper.Lerp(56f, 260f, Hash01(nSeed + 5.1f)) * fade;
            float nW = MathHelper.Lerp(3.5f, 13.5f, Hash01(nSeed + 8.7f)) * fade;
            Vector2 nPos = (backCone ? backExit : center) + nAng.ToRotationVector2() * nDist;

            sb.Draw(ray, nPos - nAng.ToRotationVector2() * (nLen * 0.5f), null, Surface(n % 3 == 0 ? darkInk : jetBlack, 0.96f * fade),
                nAng, rayOrig, new Vector2(nLen / ray.Width, (nW * 1.45f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, nPos, null, Surface(jetBlack, 0.98f * fade),
                nAng, diamOrig, new Vector2((nLen * 0.62f) / diamond.Width, nW / diamond.Height), SpriteEffects.None, 0f);
        }

        //    I. 10 рваных чёрных трещин пространства, расходящихся от центра удара
        for (int cr = 0; cr < 10; cr++)
        {
            float cSeed = snap.Seed + 400f + cr * 17.9f;
            float cAng = (cr / 10f) * MathHelper.TwoPi + (Hash01(cSeed) - 0.5f) * 0.25f;
            Vector2 cur = center;
            for (int seg = 0; seg < 4; seg++)
            {
                float sLen = (65f + 85f * Hash01(cSeed + seg * 7.3f)) * surge;
                float sAng = cAng + (Hash01(cSeed + seg * 11.7f) - 0.5f) * 0.52f;
                Vector2 nxt = cur + sAng.ToRotationVector2() * sLen;
                MinaTellStroke(sb, cur, nxt, MathHelper.Lerp(8.5f, 2.0f, seg / 4f) * fade, Surface(jetBlack, 0.96f * fade));
                cur = nxt;
            }
        }

        // 4. УГОЛЬНО-ЧЁРНЫЕ СИЛУЭТЫ ИГРОКА И МИНЫ В ЦЕНТРЕ СТОЛКНОВЕНИЯ + КОЛОССАЛЬНЫЙ ЧЁРНЫЙ КРЕСТ!
        Vector2 minaPos = center + dir * (28f + 56f * p);
        sb.Draw(bloom, minaPos, null, Surface(jetBlack, 0.99f * fade),
            0f, bloomOrig, (158f * (1f + 0.25f * p)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, minaPos, null, Surface(jetBlack, 0.99f * fade),
            angle, diamOrig, new Vector2(380f / diamond.Width, 36f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, minaPos, null, Surface(jetBlack, 0.99f * fade),
            angle + MathHelper.PiOver2, diamOrig, new Vector2(340f / diamond.Width, 32f / diamond.Height), SpriteEffects.None, 0f);

        Vector2 playerPos = center - dir * MathHelper.Lerp(95f, -170f, surge);
        sb.Draw(bloom, playerPos, null, Surface(jetBlack, 0.99f * fade),
            0f, bloomOrig, 114f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, playerPos, null, Surface(jetBlack, 0.99f * fade),
            angle, diamOrig, new Vector2(260f / diamond.Width, 26f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, playerPos, null, Surface(jetBlack, 0.99f * fade),
            angle + MathHelper.PiOver2, diamOrig, new Vector2(180f / diamond.Width, 20f / diamond.Height), SpriteEffects.None, 0f);

        float crossL = MathHelper.Lerp(460f, maxDim * 1.55f, surge);
        float crossW = MathHelper.Lerp(54f, 12f, p) * fade;
        sb.Draw(diamond, center, null, Surface(jetBlack, 0.99f * fade),
            angle, diamOrig, new Vector2(crossL / diamond.Width, crossW / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Surface(jetBlack, 0.99f * fade),
            angle + MathHelper.PiOver2, diamOrig, new Vector2((crossL * 0.82f) / diamond.Width, (crossW * 0.85f) / diamond.Height), SpriteEffects.None, 0f);
    }
}
