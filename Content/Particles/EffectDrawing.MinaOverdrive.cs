#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static bool _checkedOverdriveFx;
    private static Effect? _overdriveFx;

    private static Effect? GetOverdriveTunnelEffect()
    {
        if (!_checkedOverdriveFx)
        {
            _checkedOverdriveFx = true;
            const string path = "helluvia01/Content/Effects/MinaOverdriveTunnel";
            if (ModContent.FileExists(path + ".fxb"))
                _overdriveFx = GetShader(path);
        }
        return _overdriveFx is { IsDisposed: false } fx ? fx : null;
    }

    public static void DrawMinaOverdriveBackdrop(
        SpriteBatch sb,
        Vector2 centerViewportPx,
        float driveProgress,
        float opacity,
        float activeSectorAngle,
        float sectorIntensity,
        float dashSurge,
        float parryFlash,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float drive = Math.Clamp(driveProgress, 0f, 1f);
        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        Effect? fx = GetOverdriveTunnelEffect();
        if (fx != null)
        {
            fx.Parameters["uCanvasSize"]?.SetValue(new Vector2(viewportWidth, viewportHeight));
            fx.Parameters["uCenter"]?.SetValue(centerViewportPx);
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uDrive"]?.SetValue(drive);
            fx.Parameters["uOpacity"]?.SetValue(op);
            fx.Parameters["uActiveSectorAngle"]?.SetValue(activeSectorAngle);
            fx.Parameters["uSectorIntensity"]?.SetValue(Math.Clamp(sectorIntensity, 0f, 1f));
            fx.Parameters["uDashSurge"]?.SetValue(Math.Clamp(dashSurge, 0f, 1f));
            fx.Parameters["uParryFlash"]?.SetValue(Math.Clamp(parryFlash, 0f, 1f));

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                Matrix.Identity
            );
            sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White);
            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Matrix.Identity
            );
            return;
        }

        Texture2D pix = TextureAssets.MagicPixel.Value;
        Texture2D ray = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        sb.Draw(pix, new Rectangle(0, 0, viewportWidth, viewportHeight), new Color(10, 3, 20) * (0.94f * op));

        float maxSpan = MathF.Sqrt(viewportWidth * viewportWidth + viewportHeight * viewportHeight) * 0.56f;
        sb.Draw(bloom, centerViewportPx, null, Emission(new Color(148, 22, 68), (0.20f + 0.16f * drive) * op),
            0f, bloom.Size() * 0.5f, (maxSpan * 1.4f) / bloom.Width, SpriteEffects.None, 0f);

        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        int lineCount = 44;
        float snap = MathF.Floor(time * (18f + 10f * drive));
        for (int i = 0; i < lineCount; i++)
        {
            float a = i * (MathHelper.TwoPi / lineCount) + Hash01(i * 11.3f + snap * 0.7f) * 0.10f;
            float h = Hash01(i * 29.7f + snap * 1.3f);
            float startR = MathHelper.Lerp(maxSpan * 0.44f, maxSpan * 0.76f, h);
            float len = MathHelper.Lerp(160f, 380f, 1f - h) * (0.85f + 0.45f * drive + 0.35f * dashSurge);
            Vector2 p = centerViewportPx + a.ToRotationVector2() * startR;
            Color col = i % 3 == 0 ? new Color(255, 198, 92) : new Color(255, 24, 62);
            sb.Draw(ray, p, null, Emission(col, (0.34f + 0.36f * drive) * op),
                a, rayOrig, new Vector2(len / ray.Width, (3.5f + 3.5f * h) / ray.Height), SpriteEffects.None, 0f);
        }
    }

    public readonly record struct MinaDashScar(
        Vector2 StartWorld,
        Vector2 EndWorld,
        float Age01,
        bool IsPalmStrike,
        bool IsReversalPivot
    );

    public static void DrawMinaOverdriveArenaStage(
        SpriteBatch sb,
        Vector2 playerWorld,
        float driveProgress,
        float remainingRatio,
        float opacity,
        float dashSurge,
        float parryFlash,
        ReadOnlySpan<MinaDashScar> scars,
        Matrix transformMatrix)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float drive = Math.Clamp(driveProgress, 0f, 1f);
        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 playerScreen = playerWorld - Main.screenPosition;

        Color obsidian = new(14, 2, 12);
        Color violet = new(156, 46, 255);
        Color ruby = new(255, 24, 62);
        Color solarGold = new(255, 198, 92);
        Color parryCyan = new(142, 232, 255);
        Color whiteHot = new(255, 246, 250);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        float speedMult = 1.0f + 1.85f * drive;
        float outerR = 490f + 26f * MathF.Sin(time * 5.2f) + 22f * dashSurge;
        Color ringCol1 = Color.Lerp(violet, ruby, drive);
        Color ringCol2 = Color.Lerp(ruby, solarGold, Math.Clamp((drive - 0.35f) / 0.65f, 0f, 1f));
        if (parryFlash > 0.05f)
        {
            ringCol1 = Color.Lerp(ringCol1, parryCyan, parryFlash * 0.65f);
            ringCol2 = Color.Lerp(ringCol2, whiteHot, parryFlash * 0.55f);
        }

        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, playerWorld,
            radiusPx: outerR,
            spinZ: time * 1.15f * speedMult,
            pitchX: 0.72f + 0.14f * MathF.Sin(time * 1.3f),
            yawY: 0.28f * MathF.Cos(time * 0.9f),
            rollAfterZ: time * 0.25f,
            tint: ringCol1 * ((0.30f + 0.26f * drive) * op),
            additive: true, transformMatrix: transformMatrix, passes: 1
        );

        Draw3DGyroscopeQuad(
            sb, DemonicRuneRing, playerWorld,
            radiusPx: outerR * 0.88f,
            spinZ: -time * 1.45f * speedMult,
            pitchX: -0.62f + 0.12f * MathF.Cos(time * 1.5f),
            yawY: -0.34f * MathF.Sin(time * 1.1f),
            rollAfterZ: -time * 0.30f,
            tint: ringCol2 * ((0.28f + 0.30f * drive) * op),
            additive: true, transformMatrix: transformMatrix, passes: 1
        );

        for (int i = 0; i < scars.Length; i++)
        {
            ref readonly MinaDashScar sc = ref scars[i];
            float fade = MathF.Pow(1f - Math.Clamp(sc.Age01, 0f, 1f), 1.45f) * op;
            if (fade <= 0.015f) continue;

            Vector2 a = sc.StartWorld - Main.screenPosition;
            Vector2 b = sc.EndWorld - Main.screenPosition;
            Vector2 delta = b - a;
            float len = delta.Length();

            if (len > 12f)
            {
                float ang = delta.ToRotation();
                Color mainCol = sc.IsPalmStrike ? ruby : Color.Lerp(violet, ruby, 0.35f + 0.45f * drive);
                Color coreCol = sc.IsPalmStrike ? solarGold : whiteHot;
                float w = (sc.IsPalmStrike ? 28f : 16f) * (0.45f + 0.55f * fade);

                sb.Draw(ribbon, a, null, Emission(mainCol, (sc.IsPalmStrike ? 0.62f : 0.44f) * fade),
                    ang, ribOrig, new Vector2(len / ribbon.Width, (w * 1.8f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, a, null, Emission(coreCol, (sc.IsPalmStrike ? 0.92f : 0.70f) * fade),
                    ang, rayOrig, new Vector2(len / ray.Width, (w * 0.38f) / ray.Height), SpriteEffects.None, 0f);
            }

            if (sc.IsReversalPivot)
            {
                float ease = 1f - MathF.Pow(1f - Math.Clamp(sc.Age01, 0f, 1f), 2.6f);
                float ringD = MathHelper.Lerp(32f, 185f, ease);
                sb.Draw(shock, b, null, Emission(solarGold, 0.85f * fade),
                    time * 3f + i, shockOrig, ringD / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, b, null, Emission(ruby, 0.72f * fade),
                    -time * 3.5f + i, shockOrig, (ringD * 0.78f) / shock.Width, SpriteEffects.None, 0f);

                DrawSharpCrossFlare(
                    b, delta.SafeNormalize(Vector2.UnitX).ToRotation(), 0.16f + 0.55f * sc.Age01,
                    160f, 13f * fade, obsidian, solarGold, whiteHot, fade, 0.72f
                );
            }
        }

        int emberCount = 12 + (int)(drive * 22);
        for (int i = 0; i < emberCount; i++)
        {
            float cycle = (time * (0.95f + (i % 5) * 0.18f + drive * 0.85f) + i * 0.618034f) % 1f;
            float eAng = i * 2.399963f + time * (i % 2 == 0 ? 0.35f : -0.28f);
            float eDist = MathHelper.Lerp(640f, 190f, cycle * cycle);
            Vector2 ePos = playerScreen + eAng.ToRotationVector2() * eDist;
            float eFade = MathF.Sin(cycle * MathHelper.Pi) * (0.36f + 0.45f * drive) * op;
            float eLen = (26f + 44f * cycle) * (0.8f + 0.5f * drive);
            Color eCol = (i % 3 == 0 && drive > 0.45f) ? solarGold : (i % 2 == 0 ? ruby : violet);

            sb.Draw(ray, ePos, null, Emission(eCol, eFade),
                eAng + MathHelper.Pi, rayOrig, new Vector2(eLen / ray.Width, 3.8f / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, ePos, null, Emission(whiteHot, eFade * 0.85f),
                0f, bloomOrig, 7.5f / bloom.Width, SpriteEffects.None, 0f);
        }

        float rem = Math.Clamp(remainingRatio, 0f, 1f);
        if (rem > 0.005f)
        {
            const float timerRadius = 46f;
            const int totalSegs = 48;
            int litSegs = Math.Max(1, (int)MathF.Ceiling(totalSegs * rem));
            Color timerCol = Color.Lerp(solarGold, ruby, rem);
            if (rem < 0.33f)
                timerCol = Color.Lerp(solarGold, whiteHot, 0.45f + 0.45f * MathF.Sin(time * 24f));

            float startAngle = -MathHelper.PiOver2;
            Vector2 prev = playerScreen + startAngle.ToRotationVector2() * timerRadius;
            for (int s = 1; s <= litSegs; s++)
            {
                float u = s / (float)totalSegs;
                float a = startAngle + u * MathHelper.TwoPi;
                Vector2 cur = playerScreen + a.ToRotationVector2() * timerRadius;
                MinaTellStroke(sb, prev, cur, 4.4f, Surface(obsidian, 0.72f * op));
                MinaTellStroke(sb, prev, cur, 2.2f, Emission(timerCol, 0.90f * op));
                prev = cur;
            }
        }
    }

    public static void DrawMinaParryClashImpact(
        SpriteBatch sb,
        Vector2 originWorld,
        float dashAngle,
        float progress,
        int streak,
        Matrix transformMatrix)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - p, 2.8f);
        float fade = MathF.Pow(1f - p, 1.35f);
        if (fade <= 0.01f)
            return;

        Vector2 origin = originWorld - Main.screenPosition;
        float powerBoost = 1f + Math.Min(streak - 1, 5) * 0.12f;

        Color darkInk = new(16, 22, 48);
        Color parryCyan = new(118, 226, 255);
        Color solarGold = new(255, 214, 112);
        Color whiteHot = new(255, 252, 255);

        var parryWave = BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = whiteHot,
            MidColor = streak >= 3 ? solarGold : parryCyan,
            TrailColor = new Color(36, 94, 198),
            StartRadiusPx = 18f,
            MaxRadiusPx = 390f * powerBoost,
            EdgeThicknessPx = 20f,
            TrailLengthPx = 140f,
            EdgeJaggednessPx = 18f,
            FlowSpeed = 3.6f,
            ExpandEasePower = 2.4f,
            Seed = streak * 2.7f + 1.3f
        };
        DrawBurningShockwave(sb, originWorld, p, parryWave, opacity: 0.92f, transformMatrix: transformMatrix);

        DrawSeraphicRiftSlash(
            screenCenter: origin,
            rotation: dashAngle + 0.52f,
            progress: p,
            lengthPx: 320f * powerBoost,
            thicknessPx: 42f * fade,
            darkColor: darkInk,
            primaryColor: parryCyan,
            secondaryColor: solarGold,
            coreColor: whiteHot,
            intensity: 1.25f * fade
        );
        DrawSeraphicRiftSlash(
            screenCenter: origin,
            rotation: dashAngle - 0.52f,
            progress: p,
            lengthPx: 275f * powerBoost,
            thicknessPx: 34f * fade,
            darkColor: darkInk,
            primaryColor: solarGold,
            secondaryColor: parryCyan,
            coreColor: whiteHot,
            intensity: 1.15f * fade
        );

        DrawSharpCrossFlare(
            origin, dashAngle, p,
            maxLengthPx: 280f * powerBoost,
            maxThicknessPx: 22f * fade,
            darkColor: darkInk,
            glowColor: streak >= 3 ? solarGold : parryCyan,
            coreColor: whiteHot,
            opacity: fade,
            crossRatio: 0.78f
        );

        Texture2D shock = SoftShockwaveRing;
        float ringDiam = MathHelper.Lerp(36f, 290f * powerBoost, ease);
        sb.Draw(shock, origin, null, Emission(parryCyan, 0.92f * fade),
            dashAngle, shock.Size() * 0.5f, ringDiam / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, origin, null, Emission(whiteHot, 0.78f * fade),
            -dashAngle, shock.Size() * 0.5f, (ringDiam * 0.82f) / shock.Width, SpriteEffects.None, 0f);
    }

    public static void DrawMinaFlawlessAzureParry(
        SpriteBatch sb,
        Vector2 originWorld,
        float dashAngle,
        float progress,
        Matrix transformMatrix)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - p, 2.7f);
        float fade = MathF.Pow(1f - p, 1.25f);
        float early = Math.Clamp(1f - p * 3.2f, 0f, 1f);
        if (fade <= 0.01f)
            return;

        Vector2 origin = originWorld - Main.screenPosition;
        Color deepNavy = new(10, 26, 72);
        Color azure = new(46, 214, 255);
        Color brightIce = new(176, 244, 255);
        Color whiteHot = Color.White;

        var azureWave = BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = whiteHot,
            MidColor = azure,
            TrailColor = new Color(16, 76, 214),
            StartRadiusPx = 24f,
            MaxRadiusPx = 740f,
            EdgeThicknessPx = 30f,
            TrailLengthPx = 245f,
            EdgeJaggednessPx = 24f,
            NoiseFrequency = 8.4f,
            FlowSpeed = 3.8f,
            ExpandEasePower = 2.35f,
            Seed = 19.3f
        };
        DrawBurningShockwave(sb, originWorld, p, azureWave, opacity: 1.08f, transformMatrix: transformMatrix);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        sb.Draw(bloom, origin, null, Emission(azure, (0.68f * early + 0.32f * fade)),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(160f, 420f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, origin, null, Emission(whiteHot, 0.92f * early),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(90f, 250f, ease) / bloom.Width, SpriteEffects.None, 0f);

        DrawSapphireRays(
            sb, origin,
            diameterPx: MathHelper.Lerp(180f, 560f, ease),
            rotation: dashAngle + p * 1.4f,
            outerColor: deepNavy,
            innerColor: azure,
            coreColor: whiteHot,
            intensity: 1.35f * fade,
            rayDensity: 1.45f,
            coreRadius: 0.14f,
            transformMatrix: transformMatrix
        );

        DrawSeraphicRiftSlash(
            screenCenter: origin,
            rotation: dashAngle + 0.44f,
            progress: p,
            lengthPx: 460f,
            thicknessPx: 62f * fade,
            darkColor: deepNavy,
            primaryColor: azure,
            secondaryColor: brightIce,
            coreColor: whiteHot,
            intensity: 1.40f * fade
        );
        DrawSeraphicRiftSlash(
            screenCenter: origin,
            rotation: dashAngle - 0.44f,
            progress: p,
            lengthPx: 410f,
            thicknessPx: 52f * fade,
            darkColor: deepNavy,
            primaryColor: brightIce,
            secondaryColor: azure,
            coreColor: whiteHot,
            intensity: 1.25f * fade
        );

        DrawSharpCrossFlare(
            origin, dashAngle, p,
            maxLengthPx: 440f,
            maxThicknessPx: 30f * fade,
            darkColor: deepNavy,
            glowColor: azure,
            coreColor: whiteHot,
            opacity: fade,
            crossRatio: 0.82f
        );

        float ringDiam = MathHelper.Lerp(48f, 540f, ease);
        sb.Draw(shock, origin, null, Emission(azure, 0.96f * fade),
            dashAngle, shock.Size() * 0.5f, ringDiam / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, origin, null, Emission(whiteHot, 0.84f * fade),
            -dashAngle, shock.Size() * 0.5f, (ringDiam * 0.88f) / shock.Width, SpriteEffects.None, 0f);
    }

    public static void DrawMinaStaggerAura(
        SpriteBatch sb,
        Vector2 bossWorld,
        float staggerProgress,
        Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        float p = Math.Clamp(staggerProgress, 0f, 1f);
        float rem = 1f - p;
        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(p / 0.06f, 0f, 1f));
        float fadeOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp(rem / 0.10f, 0f, 1f));
        float op = fadeIn * fadeOut;
        if (op <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 sc = bossWorld - Main.screenPosition;

        Color obsidian = new(10, 14, 34);
        Color azure = new(62, 218, 255);
        Color gold = new(255, 214, 126);
        Color whiteHot = new(246, 252, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;

        float breath = 0.85f + 0.15f * MathF.Sin(time * 7.5f);
        sb.Draw(bloom, sc, null, Emission(azure, 0.34f * breath * op),
            0f, bloom.Size() * 0.5f, 235f / bloom.Width, SpriteEffects.None, 0f);

        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, bossWorld,
            radiusPx: 112f + 10f * MathF.Sin(time * 4f),
            spinZ: time * 0.85f,
            pitchX: 0.98f,
            yawY: 0.16f * MathF.Sin(time * 1.4f),
            rollAfterZ: 0.08f,
            tint: Color.Lerp(azure, gold, 0.35f) * (0.68f * op),
            additive: true, transformMatrix: transformMatrix, passes: 1
        );

        for (int i = 0; i < 6; i++)
        {
            float a = time * 1.6f + i * (MathHelper.TwoPi / 6f);
            Vector2 orbitOffset = new(MathF.Cos(a) * 86f, MathF.Sin(a) * 32f);
            Vector2 shardPos = sc + orbitOffset;
            float depth = 0.55f + 0.45f * MathF.Sin(a);
            Color sCol = i % 2 == 0 ? azure : gold;
            sb.Draw(diamond, shardPos, null, Emission(sCol, 0.80f * depth * op),
                a + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(18f / diamond.Width, 5.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, shardPos, null, Emission(whiteHot, 0.72f * depth * op),
                a + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(10f / diamond.Width, 2.5f / diamond.Height), SpriteEffects.None, 0f);
        }

        const float arcR = 68f;
        const int segs = 36;
        int lit = Math.Max(1, (int)MathF.Ceiling(segs * rem));
        float startA = MathHelper.PiOver2 - MathHelper.Pi * rem;
        Vector2 prev = sc + new Vector2(0f, 18f) + startA.ToRotationVector2() * new Vector2(arcR, arcR * 0.36f);
        for (int s = 1; s <= lit; s++)
        {
            float u = s / (float)segs;
            float a = startA + u * MathHelper.TwoPi;
            Vector2 cur = sc + new Vector2(0f, 18f) + a.ToRotationVector2() * new Vector2(arcR, arcR * 0.36f);
            MinaTellStroke(sb, prev, cur, 4.2f, Surface(obsidian, 0.72f * op));
            MinaTellStroke(sb, prev, cur, 2.0f, Emission(Color.Lerp(gold, azure, rem), 0.92f * op));
            prev = cur;
        }

        if (p < 0.10f)
        {
            float bt = p / 0.10f;
            float bd = MathHelper.Lerp(60f, 360f, 1f - MathF.Pow(1f - bt, 2.4f));
            sb.Draw(shock, sc, null, Emission(azure, (1f - bt) * 0.90f),
                0f, shock.Size() * 0.5f, bd / shock.Width, SpriteEffects.None, 0f);
        }
    }

    public static void DrawMinaStaggerSpeech(
        SpriteBatch sb,
        Vector2 bossWorld,
        float staggerProgress)
    {
        if (Main.dedServ)
            return;

        float p = Math.Clamp(staggerProgress, 0f, 1f);
        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(p / 0.06f, 0f, 1f));
        float fadeOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - p) / 0.12f, 0f, 1f));
        float alpha = fadeIn * fadeOut;
        if (alpha <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float floatY = MathF.Sin(time * 2.8f) * 3.5f;
        Vector2 anchor = bossWorld - Main.screenPosition + new Vector2(0f, -116f + floatY);

        const string partA = "Your skills... ";
        const string partB = "extraordinary...";
        const string fullQuote = partA + partB;

        // Посимвольное появление под 6 секунд стаггера: 0.12..0.84с -> пауза 0.42с -> 1.26..2.16с -> парит до конца стана!
        int charsA = (int)MathF.Ceiling(partA.Length * Math.Clamp((p - 0.02f) / 0.12f, 0f, 1f));
        int charsB = (int)MathF.Ceiling(partB.Length * Math.Clamp((p - 0.21f) / 0.15f, 0f, 1f));
        string visA = charsA > 0 ? partA[..Math.Min(charsA, partA.Length)] : string.Empty;
        string visB = charsB > 0 ? partB[..Math.Min(charsB, partB.Length)] : string.Empty;

        DynamicSpriteFont font = FontAssets.DeathText.Value;
        const float textScale = 0.54f;

        Vector2 fullSize = font.MeasureString(fullQuote) * textScale;
        Vector2 partASize = font.MeasureString(partA) * textScale;
        float plaqueW = fullSize.X + 76f;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color darkInk = new(10, 4, 20);
        Color azure = new(82, 224, 255);
        Color gold = new(255, 220, 140);
        Color pearl = new(246, 251, 255);

        sb.Draw(bloom, anchor, null, Surface(darkInk, 0.78f * alpha),
            0f, bloomOrig, new Vector2((plaqueW * 1.18f) / bloom.Width, (fullSize.Y + 46f) / bloom.Height),
            SpriteEffects.None, 0f);
        sb.Draw(bloom, anchor, null, Emission(azure, 0.22f * alpha),
            0f, bloomOrig, new Vector2((plaqueW * 1.05f) / bloom.Width, (fullSize.Y + 34f) / bloom.Height),
            SpriteEffects.None, 0f);

        float lineReveal = MathHelper.SmoothStep(0f, 1f, Math.Clamp(p / 0.12f, 0f, 1f));
        float halfLine = (plaqueW * 0.44f) * lineReveal;
        Vector2 lineCenter = anchor + new Vector2(0f, fullSize.Y * 0.5f + 7f);

        if (halfLine > 4f)
        {
            sb.Draw(ribbon, lineCenter, null, Emission(azure, 0.72f * alpha),
                0f, new Vector2(0f, ribbon.Height * 0.5f), new Vector2(halfLine / ribbon.Width, 3.2f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, lineCenter, null, Emission(azure, 0.72f * alpha),
                MathHelper.Pi, new Vector2(0f, ribbon.Height * 0.5f), new Vector2(halfLine / ribbon.Width, 3.2f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, lineCenter, null, Emission(gold, 0.85f * alpha),
                0f, new Vector2(0f, ribbon.Height * 0.5f), new Vector2((halfLine * 0.65f) / ribbon.Width, 1.4f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, lineCenter, null, Emission(gold, 0.85f * alpha),
                MathHelper.Pi, new Vector2(0f, ribbon.Height * 0.5f), new Vector2((halfLine * 0.65f) / ribbon.Width, 1.4f / ribbon.Height), SpriteEffects.None, 0f);

            sb.Draw(diamond, lineCenter, null, Emission(gold, 0.95f * alpha),
                0f, diamOrig, new Vector2(18f / diamond.Width, 5.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, lineCenter, null, Emission(pearl, 0.98f * alpha),
                MathHelper.PiOver2, diamOrig, new Vector2(10f / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
        }

        Vector2 lineLeft = anchor - new Vector2(fullSize.X * 0.5f, fullSize.Y * 0.5f);
        Color outline = Color.Black * (0.94f * alpha);

        void DrawStyledText(string s, Vector2 pos, Color fg, Color glowTint)
        {
            if (string.IsNullOrEmpty(s)) return;
            sb.DrawString(font, s, pos, Emission(glowTint, 0.34f * alpha), 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, s, pos + new Vector2(-1.8f, 0f), outline, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, s, pos + new Vector2(1.8f, 0f), outline, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, s, pos + new Vector2(0f, -1.8f), outline, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, s, pos + new Vector2(0f, 1.8f), outline, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, s, pos, fg * alpha, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
        }

        DrawStyledText(visA, lineLeft, Color.Lerp(pearl, azure, 0.24f), azure);

        if (visB.Length > 0)
        {
            float bPop = MathHelper.SmoothStep(0f, 1f, Math.Clamp((p - 0.21f) / 0.10f, 0f, 1f));
            Vector2 partBPos = lineLeft + new Vector2(partASize.X, 0f);
            Color bColor = Color.Lerp(pearl, gold, 0.52f + 0.15f * MathF.Sin(time * 5f));
            DrawStyledText(visB, partBPos, bColor, Color.Lerp(azure, gold, bPop));
        }

        for (int s = 0; s < 4; s++)
        {
            float side = s % 2 == 0 ? -1f : 1f;
            float phase = time * (2.2f + s * 0.4f) + s * 1.7f;
            float sparkA = (0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(phase))) * alpha;
            Vector2 sp = anchor + new Vector2(side * (plaqueW * 0.44f + (s / 2) * 14f), MathF.Cos(phase) * 9f);
            Color scCol = s % 2 == 0 ? azure : gold;
            sb.Draw(diamond, sp, null, Emission(scCol, sparkA), 0f, diamOrig, new Vector2(10f / diamond.Width, 2.2f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sp, null, Emission(pearl, sparkA), MathHelper.PiOver2, diamOrig, new Vector2(10f / diamond.Width, 2.2f / diamond.Height), SpriteEffects.None, 0f);
        }
    }
}
