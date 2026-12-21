#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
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

    // =========================================================================
    // REUSABLE 2.5D DIRECTIONAL SHOCKWAVE, AEGIS ARC & PARRY SIDE-DEFLECTION
    // =========================================================================

    /// <summary>
    /// Угол разлёта отражённой энергии удара Мины по бокам от игрока при успешном блокировании
    /// (~64° от направления на Мину: два симметричных боковых крыла вместо пробития сквозь спину).
    /// </summary>
    public const float ParryDeflectWingAngleRad = 1.12f;

    /// <summary>
    /// Изогнутая светящаяся дуга щита парирования перед игроком, обращённая навстречу удару Мины:
    /// визуально ловит импульс и рассекает его в два боковых крыла!
    /// </summary>
    public static void DrawParryAegisArc(
        SpriteBatch sb,
        Vector2 originScreen,
        float toMinaAngle,
        float progress,
        float startRadiusPx,
        float endRadiusPx,
        float maxThicknessPx,
        Color primaryColor,
        Color accentColor,
        Color coreColor,
        float opacity = 1f)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f || opacity <= 0.01f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - p, 2.8f);
        float fade = MathF.Pow(1f - p, 1.42f) * opacity;
        if (fade <= 0.01f)
            return;

        float radius = MathHelper.Lerp(startRadiusPx, endRadiusPx, ease);
        float halfSpan = MathHelper.Lerp(0.86f, 1.16f, ease);
        Vector2 centerBack = originScreen - toMinaAngle.ToRotationVector2() * (radius * 0.56f);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;

        const int segs = 16;
        Vector2 prev = centerBack + (toMinaAngle - halfSpan).ToRotationVector2() * radius;
        for (int i = 1; i <= segs; i++)
        {
            float u = i / (float)segs;
            float uMid = (i - 0.5f) / segs;
            float a = MathHelper.Lerp(toMinaAngle - halfSpan, toMinaAngle + halfSpan, u);
            Vector2 cur = centerBack + a.ToRotationVector2() * radius;
            Vector2 delta = cur - prev;
            float len = delta.Length();

            if (len > 0.5f)
            {
                float rot = delta.ToRotation();
                float archTaper = MathF.Pow(MathF.Sin(uMid * MathHelper.Pi), 0.72f);
                float thick = maxThicknessPx * archTaper * (0.55f + 0.45f * fade);
                float segAlpha = fade * (0.35f + 0.65f * archTaper);

                sb.Draw(ribbon, prev, null, Emission(primaryColor, 0.58f * segAlpha),
                    rot, ribOrig, new Vector2((len * 1.18f) / ribbon.Width, (thick * 2.25f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, prev, null, Emission(accentColor, 0.88f * segAlpha),
                    rot, ribOrig, new Vector2((len * 1.12f) / ribbon.Width, (thick * 1.10f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, prev, null, Emission(coreColor, 0.98f * segAlpha),
                    rot, ribOrig, new Vector2((len * 1.06f) / ribbon.Width, (thick * 0.42f) / ribbon.Height), SpriteEffects.None, 0f);
            }
            prev = cur;
        }

        // Яркая точка стыка прямо по центру щита (где удар Мины расщепляется!)
        Vector2 apex = centerBack + toMinaAngle.ToRotationVector2() * radius;
        float perpRot = toMinaAngle + MathHelper.PiOver2;
        float apexLen = radius * 1.45f * (0.75f + 0.25f * ease);
        sb.Draw(diamond, apex, null, Emission(primaryColor, 0.82f * fade),
            perpRot, diamOrig, new Vector2(apexLen / diamond.Width, (maxThicknessPx * 1.15f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, apex, null, Emission(coreColor, 0.98f * fade),
            perpRot, diamOrig, new Vector2((apexLen * 0.74f) / diamond.Width, (maxThicknessPx * 0.44f) / diamond.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Направленный каскад 2.5D shockwave-колец (перспективно сжатые эллипсы + воздушный
    /// конус прорыва, выстреливающие от игрока строго в сторону Мины!).
    /// </summary>
    public static void DrawDirectional25DShockwave(
        SpriteBatch sb,
        Vector2 originScreen,
        float directionAngle,
        float progress,
        int ringCount,
        float maxTravelPx,
        float startDiamPx,
        float maxDiamPx,
        float foreshorten,
        Color darkColor,
        Color primaryColor,
        Color secondaryColor,
        Color coreColor,
        float opacity = 1f)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f || ringCount <= 0 || opacity <= 0.01f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        Vector2 dir = directionAngle.ToRotationVector2();
        Texture2D shock = SoftShockwaveRing;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // 1. Скоростной конус обратного импульса, соединяющий 2.5D-кольца вдоль оси к Мине
        float jetEase = 1f - MathF.Pow(1f - Math.Clamp(p / 0.36f, 0f, 1f), 2.8f);
        float jetFade = MathF.Pow(1f - p, 1.55f) * opacity;
        if (jetFade > 0.015f)
        {
            float jetLen = maxTravelPx * MathHelper.Lerp(0.45f, 1.12f, jetEase);
            float jetThick = Math.Clamp(maxDiamPx * 0.14f, 14f, 44f) * (0.55f + 0.45f * jetFade);
            sb.Draw(ribbon, originScreen + dir * 6f, null, Emission(primaryColor, 0.36f * jetFade),
                directionAngle, ribOrig, new Vector2(jetLen / ribbon.Width, (jetThick * 1.45f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, originScreen + dir * 8f, null, Emission(coreColor, 0.72f * jetFade),
                directionAngle, needleOrig, new Vector2((jetLen * 0.88f) / needle.Width, (jetThick * 0.34f) / needle.Height), SpriteEffects.None, 0f);

            // Тонкие грани конуса звукового удара (подчёркивают 2.5D-перспективу полёта колец)
            for (int s = -1; s <= 1; s += 2)
            {
                float coneEdgeAng = directionAngle + s * 0.23f;
                sb.Draw(needle, originScreen + dir * 10f, null, Emission(secondaryColor, 0.48f * jetFade),
                    coneEdgeAng, needleOrig, new Vector2((jetLen * 0.82f) / needle.Width, (jetThick * 0.26f) / needle.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Каскад перспективно сжатых 2.5D-колец
        for (int i = 0; i < ringCount; i++)
        {
            float delay = i * 0.068f;
            float span = Math.Max(0.35f, 1f - delay);
            float lt = (p - delay) / span;
            if (lt <= 0f || lt >= 1f)
                continue;

            float ease = 1f - MathF.Pow(1f - lt, 2.55f);
            float fade = MathF.Pow(1f - lt, 1.30f) * opacity;
            if (fade <= 0.01f)
                continue;

            float ringScale = 1f - i * 0.09f;
            float travel = MathHelper.Lerp(12f, maxTravelPx * ringScale, ease);
            float diam = MathHelper.Lerp(startDiamPx, maxDiamPx * ringScale, ease);
            float localForeshorten = Math.Clamp(foreshorten + 0.06f * lt, 0.20f, 0.44f);

            Vector2 pos = originScreen + dir * travel;
            Vector2 scale25D = new((diam * localForeshorten) / shock.Width, diam / shock.Height);
            Color ringCol = (i % 2 == 0) ? primaryColor : secondaryColor;

            sb.Draw(shock, pos, null, Surface(darkColor, 0.36f * fade),
                directionAngle, shockOrig, scale25D * 1.07f, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Emission(ringCol, 0.94f * fade),
                directionAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Emission(coreColor, 0.84f * fade),
                directionAngle, shockOrig, scale25D * 0.91f, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Рисует два симметричных крыла рассеянной энергии удара Мины, отражающейся в бока
    /// при успешном блокировании (без black+red дуотона).
    /// </summary>
    public static void DrawParryDeflectedEnergyWings(
        SpriteBatch sb,
        Vector2 originScreen,
        float toMinaAngle,
        float progress,
        float wingLengthPx,
        float wingThicknessPx,
        float intensity,
        Color primaryColor,
        Color accentColor,
        Color coreColor,
        float seed,
        int raysPerWing = 6,
        bool spawnLightningBranches = false)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f || intensity <= 0.01f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float surge = 1f - MathF.Pow(1f - Math.Clamp(p / 0.26f, 0f, 1f), 3.0f);
        float fade = MathF.Pow(1f - p, 1.26f) * intensity;
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color softDark = new(26, 8, 22);
        int rays = Math.Max(3, raysPerWing);
        float snap = MathF.Floor(time * 26f);

        for (int side = -1; side <= 1; side += 2)
        {
            float baseWingAngle = toMinaAngle + side * ParryDeflectWingAngleRad;
            Vector2 wingDir = baseWingAngle.ToRotationVector2();
            Vector2 wingPerp = new(-wingDir.Y, wingDir.X);
            Vector2 wingRoot = originScreen + wingDir * (8f + 24f * surge);

            // 1. Яркий основной шлейф рассечённой энергии в бок
            float mainLen = wingLengthPx * MathHelper.Lerp(0.45f, 1.0f, surge) * (1f - p * 0.14f);
            float mainThick = wingThicknessPx * (0.65f + 0.35f * fade);
            sb.Draw(ribbon, wingRoot, null, Emission(primaryColor, 0.52f * fade),
                baseWingAngle, ribOrig, new Vector2(mainLen / ribbon.Width, (mainThick * 2.15f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, wingRoot, null, Emission(accentColor, 0.82f * fade),
                baseWingAngle, needleOrig, new Vector2((mainLen * 0.94f) / needle.Width, (mainThick * 0.82f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, wingRoot, null, Emission(coreColor, 0.92f * fade),
                baseWingAngle, needleOrig, new Vector2((mainLen * 0.70f) / needle.Width, (mainThick * 0.34f) / needle.Height), SpriteEffects.None, 0f);

            // 2. Веер тонких бритвенных струй отражённой энергии
            for (int r = 0; r < rays; r++)
            {
                float frac = (r / (float)(rays - 1)) * 2f - 1f;
                float h = Hash01(seed + side * 19.7f + r * 11.3f);
                float rAng = baseWingAngle + frac * 0.26f + (h - 0.5f) * 0.06f;
                float lenMul = (1f - MathF.Abs(frac) * 0.30f) * (0.74f + 0.34f * h);
                float rLen = mainLen * lenMul;
                float rThick = MathHelper.Lerp(mainThick * 0.76f, mainThick * 0.28f, MathF.Abs(frac));
                float slide = 10f + p * (58f + 42f * h);

                Vector2 rStart = originScreen + rAng.ToRotationVector2() * slide;
                Color rCol = (r % 2 == 0) ? primaryColor : accentColor;

                sb.Draw(needle, rStart, null, Emission(rCol, 0.84f * fade),
                    rAng, needleOrig, new Vector2(rLen / needle.Width, rThick / needle.Height), SpriteEffects.None, 0f);
                sb.Draw(needle, rStart, null, Emission(coreColor, 0.76f * fade),
                    rAng, needleOrig, new Vector2((rLen * 0.62f) / needle.Width, (rThick * 0.34f) / needle.Height), SpriteEffects.None, 0f);
            }

            // 3. Летящие вдоль крыла острые ромбовидные осколки отражённой энергии
            for (int k = 0; k < 4; k++)
            {
                float hk = Hash01(seed + side * 41.3f + k * 7.9f);
                float travel = MathHelper.Lerp(24f, mainLen * (0.72f + 0.38f * hk), surge);
                float lateral = (hk - 0.5f) * (24f + 36f * p);
                Vector2 spPos = originScreen + wingDir * travel + wingPerp * lateral;
                float shardLen = (24f + 22f * hk) * fade;
                float shardThick = (4.5f + 3.0f * hk) * fade;
                Color sCol = (k & 1) == 0 ? accentColor : primaryColor;

                sb.Draw(diamond, spPos, null, Emission(sCol, 0.90f * fade),
                    baseWingAngle, diamOrig, new Vector2(shardLen / diamond.Width, shardThick / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, spPos, null, Emission(coreColor, 0.94f * fade),
                    baseWingAngle, diamOrig, new Vector2((shardLen * 0.58f) / diamond.Width, (shardThick * 0.42f) / diamond.Height), SpriteEffects.None, 0f);
            }

            // 4. Рикошетный электрический разряд вдоль крыла
            Vector2 boltEnd = originScreen + wingDir * (mainLen * 0.96f);
            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: wingRoot,
                endScreenPos: boltEnd,
                seed: snap * 3.7f + seed + side * 23.1f,
                thicknessPx: Math.Clamp(wingThicknessPx * 0.15f, 2.0f, 3.6f),
                maxDisplacementPx: Math.Clamp(wingLengthPx * 0.085f, 14f, 28f),
                opacity: 0.84f * fade,
                darkShadowColor: softDark,
                primaryGlowColor: primaryColor,
                coreColor: coreColor,
                spawnBranches: spawnLightningBranches
            );

            // 5. Двойной скользящий срез энергии вдоль крыла
            DrawSeraphicRiftSlash(
                screenCenter: originScreen + wingDir * (mainLen * 0.44f),
                rotation: baseWingAngle,
                progress: p,
                lengthPx: mainLen * 0.94f,
                thicknessPx: mainThick * 1.65f * fade,
                darkColor: softDark,
                primaryColor: primaryColor,
                secondaryColor: accentColor,
                coreColor: coreColor,
                intensity: 0.92f * fade
            );
        }

        // Яркая точка схождения энергии на острие щита
        sb.Draw(bloom, originScreen, null, Emission(accentColor, 0.58f * fade),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(68f, 148f, surge) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, originScreen, null, Emission(coreColor, 0.72f * Math.Clamp(1f - p * 3.2f, 0f, 1f)),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(42f, 96f, surge) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Единый генератор частиц отражения парирования (переиспользуется и в обычном бою,
    /// и в переходной фазе, и в Белой сфере без дублирования кода).
    /// </summary>
    public static void SpawnMinaParryDeflectParticles(
        Vector2 originWorld,
        float toMinaAngle,
        bool isPhase2Transition,
        int streak = 1)
    {
        if (Main.dedServ)
            return;

        Color crimson = new(238, 34, 72);
        Color accent = isPhase2Transition && streak >= 3 ? new Color(255, 214, 122) : new Color(132, 232, 255);
        int perWing = isPhase2Transition ? 16 : 11;
        float maxSpd = isPhase2Transition ? 38f : 28f;
        float lenScale = isPhase2Transition ? 1.40f : 1.12f;

        // 1. Два мощных крыла отражённых игл и искр строго по бокам (±64° от направления на Мину)
        for (int side = -1; side <= 1; side += 2)
        {
            float wingAngle = toMinaAngle + side * ParryDeflectWingAngleRad;
            SpawnParallaxNeedleWave(
                originWorld, perWing, 8f, maxSpd, crimson, Color.White,
                drag: 0.88f, minLife: 11, maxLife: isPhase2Transition ? 24 : 20,
                lengthScale: lenScale, coneAngle: wingAngle, coneSpread: 0.34f
            );

            Vector2 wingDir = wingAngle.ToRotationVector2();
            int dustPerWing = isPhase2Transition ? 10 : 6;
            for (int d = 0; d < dustPerWing; d++)
            {
                Vector2 vel = wingDir.RotatedByRandom(0.28f) * Main.rand.NextFloat(7f, isPhase2Transition ? 22f : 16f);
                int dustType = (d % 3 == 0) ? DustID.GoldFlame : DustID.CrimsonTorch;
                Dust spark = Dust.NewDustPerfect(
                    originWorld + Main.rand.NextVector2Circular(10f, 10f),
                    dustType, vel, Alpha: 25,
                    Scale: Main.rand.NextFloat(1.1f, isPhase2Transition ? 1.9f : 1.55f)
                );
                spark.noGravity = true;
            }
        }

        // 2. Обратный поток игл и лазурных искр прямо в сторону Мины синхронно с 2.5D shockwave
        SpawnParallaxNeedleWave(
            originWorld, isPhase2Transition ? 14 : 9, 9f, isPhase2Transition ? 34f : 24f, accent, Color.White,
            drag: 0.89f, minLife: 10, maxLife: isPhase2Transition ? 22 : 17,
            lengthScale: isPhase2Transition ? 1.28f : 1.02f, coneAngle: toMinaAngle, coneSpread: 0.34f
        );

        Vector2 toMinaDir = toMinaAngle.ToRotationVector2();
        int forwardDust = isPhase2Transition ? 10 : 6;
        for (int d = 0; d < forwardDust; d++)
        {
            Vector2 vel = toMinaDir.RotatedByRandom(0.32f) * Main.rand.NextFloat(8f, isPhase2Transition ? 24f : 17f);
            Dust spark = Dust.NewDustPerfect(
                originWorld + Main.rand.NextVector2Circular(8f, 8f),
                DustID.UltraBrightTorch, vel, Alpha: 30, newColor: accent,
                Scale: Main.rand.NextFloat(1.0f, isPhase2Transition ? 1.75f : 1.40f)
            );
            spark.noGravity = true;
        }
    }

    /// <summary>
    /// Единый эффект успешного блокирования/парирования удара Мины:
    /// - Изогнутая дуга щита (DrawParryAegisArc) + перспективная печать столкновения;
    /// - Обратный 2.5D shockwave + конус прорыва летят строго в сторону Мины;
    /// - Вместо пробития через спину энергия Мины рассекается в два боковых крыла (±64°);
    /// - Постоянный в обычных фазах (isPhase2Transition = false, сочный, но легче переходной)
    ///   и усиленный в переходной фазе (isPhase2Transition = true), БЕЗ black+red дуотона!
    /// </summary>
    public static void DrawMinaParryClashImpact(
        SpriteBatch sb,
        Vector2 originWorld,
        float toMinaAngle,
        float progress,
        int streak,
        Matrix transformMatrix,
        bool isPhase2Transition = true)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - p, 2.7f);
        float fade = MathF.Pow(1f - p, 1.28f);
        float early = Math.Clamp(1f - p * 3.4f, 0f, 1f);
        if (fade <= 0.01f)
            return;

        Vector2 origin = originWorld - Main.screenPosition;
        Vector2 toMinaDir = toMinaAngle.ToRotationVector2();
        float powerBoost = isPhase2Transition
            ? (1f + Math.Min(Math.Max(0, streak - 1), 5) * 0.11f)
            : 1.0f;

        Color darkInk = new(18, 16, 36);
        Color parryCyan = new(118, 228, 255);
        Color solarGold = new(255, 214, 122);
        Color deflectedCrimson = new(238, 32, 68);
        Color deflectedRose = new(255, 132, 152);
        Color whiteHot = new(255, 250, 254);

        Color shieldMain = isPhase2Transition && streak >= 3 ? solarGold : parryCyan;
        Color wingAccent = isPhase2Transition && streak >= 3 ? solarGold : deflectedRose;

        // 1. Перспективная 2.5D-печать столкновения прямо в точке блока
        if (p < 0.72f)
        {
            float sealT = p / 0.72f;
            float sealFade = MathF.Pow(1f - sealT, 1.35f);
            float sealRadius = isPhase2Transition
                ? MathHelper.Lerp(36f, 108f * powerBoost, 1f - MathF.Pow(1f - sealT, 2.4f))
                : MathHelper.Lerp(28f, 76f, 1f - MathF.Pow(1f - sealT, 2.4f));

            DrawPerspectiveAlchemicalCircle(
                sb: sb,
                screenCenter: origin + toMinaDir * (4f + 18f * sealT),
                radiusPx: sealRadius,
                aimRotation: toMinaAngle,
                spinRotation: Main.GlobalTimeWrappedHourly * 5.8f + streak * 1.1f,
                opacity: (isPhase2Transition ? 0.90f : 0.76f) * sealFade,
                darkColor: darkInk,
                primaryColor: shieldMain,
                coreColor: whiteHot,
                foreshorten: 0.30f,
                flashProgress: early,
                isFrontRing: true
            );
        }

        // 2. Отражённая энергия удара Мины разлетается в два боковых крыла (вместо сквозного выброса за спину!)
        DrawParryDeflectedEnergyWings(
            sb: sb,
            originScreen: origin,
            toMinaAngle: toMinaAngle,
            progress: p,
            wingLengthPx: isPhase2Transition ? (385f * powerBoost) : 295f,
            wingThicknessPx: isPhase2Transition ? 26f : 20f,
            intensity: isPhase2Transition ? 0.98f : 0.88f,
            primaryColor: deflectedCrimson,
            accentColor: wingAccent,
            coreColor: whiteHot,
            seed: streak * 3.1f + 4.7f,
            raysPerWing: isPhase2Transition ? 7 : 6,
            spawnLightningBranches: isPhase2Transition
        );

        // 3. Изогнутая дуга щита перед игроком, рассекающая удар в бока!
        DrawParryAegisArc(
            sb: sb,
            originScreen: origin + toMinaDir * 6f,
            toMinaAngle: toMinaAngle,
            progress: p,
            startRadiusPx: isPhase2Transition ? 32f : 26f,
            endRadiusPx: isPhase2Transition ? (88f * powerBoost) : 64f,
            maxThicknessPx: isPhase2Transition ? 11.5f : 8.5f,
            primaryColor: shieldMain,
            accentColor: wingAccent,
            coreColor: whiteHot,
            opacity: isPhase2Transition ? 0.98f : 0.90f
        );

        // 4. ОБРАТНЫЙ 2.5D SHOCKWAVE + КОНИЧЕСКИЙ ПОТОК В СТОРОНУ МИНЫ!
        DrawDirectional25DShockwave(
            sb: sb,
            originScreen: origin + toMinaDir * 6f,
            directionAngle: toMinaAngle,
            progress: p,
            ringCount: isPhase2Transition ? 5 : 4,
            maxTravelPx: isPhase2Transition ? (355f * powerBoost) : 260f,
            startDiamPx: isPhase2Transition ? 42f : 32f,
            maxDiamPx: isPhase2Transition ? (395f * powerBoost) : 280f,
            foreshorten: 0.28f,
            darkColor: darkInk,
            primaryColor: shieldMain,
            secondaryColor: isPhase2Transition ? parryCyan : deflectedRose,
            coreColor: whiteHot,
            opacity: isPhase2Transition ? 0.96f : 0.88f
        );

        // 5. Перспективное 3D-кольцо рун, уходящее волной строго в сторону Мины
        float time = Main.GlobalTimeWrappedHourly;
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing,
            originWorld + toMinaDir * MathHelper.Lerp(10f, isPhase2Transition ? (135f * powerBoost) : 82f, ease),
            radiusPx: MathHelper.Lerp(isPhase2Transition ? 42f : 30f, isPhase2Transition ? (152f * powerBoost) : 96f, ease),
            spinZ: time * (isPhase2Transition ? 5.6f : 4.2f),
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: toMinaAngle,
            tint: Color.Lerp(shieldMain, solarGold, isPhase2Transition && streak >= 3 ? 0.6f : 0.18f) * ((isPhase2Transition ? 0.78f : 0.56f) * fade),
            additive: true, transformMatrix: transformMatrix, passes: 1
        );

        // 6. Острый двойной блик парирования в точке контакта (основной + перпендикулярная линия рассечения)
        DrawSharpCrossFlare(
            origin + toMinaDir * 8f, toMinaAngle, p,
            maxLengthPx: isPhase2Transition ? (290f * powerBoost) : 210f,
            maxThicknessPx: (isPhase2Transition ? 22f : 15.5f) * fade,
            darkColor: darkInk,
            glowColor: shieldMain,
            coreColor: whiteHot,
            opacity: fade * (isPhase2Transition ? 0.96f : 0.88f),
            crossRatio: 0.78f
        );
    }

    public static void DrawMinaFlawlessAzureParry(
        SpriteBatch sb,
        Vector2 originWorld,
        float toMinaAngle,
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
        Vector2 toMinaDir = toMinaAngle.ToRotationVector2();
        Color deepNavy = new(10, 26, 72);
        Color azure = new(46, 214, 255);
        Color brightIce = new(176, 244, 255);
        Color whiteHot = Color.White;

        // 1. Отражённые боковые крылья энергии в лазурном контр-формате
        DrawParryDeflectedEnergyWings(
            sb: sb,
            originScreen: origin,
            toMinaAngle: toMinaAngle,
            progress: p,
            wingLengthPx: 395f,
            wingThicknessPx: 26f,
            intensity: 0.98f,
            primaryColor: azure,
            accentColor: brightIce,
            coreColor: whiteHot,
            seed: 19.3f,
            raysPerWing: 7,
            spawnLightningBranches: true
        );

        // 2. Лазурная дуга щита перед игроком
        DrawParryAegisArc(
            sb: sb,
            originScreen: origin + toMinaDir * 6f,
            toMinaAngle: toMinaAngle,
            progress: p,
            startRadiusPx: 34f,
            endRadiusPx: 92f,
            maxThicknessPx: 12f,
            primaryColor: azure,
            accentColor: brightIce,
            coreColor: whiteHot,
            opacity: 0.98f
        );

        // 3. Мощный лазурный 2.5D shockwave, летящий прямо в Мину
        DrawDirectional25DShockwave(
            sb: sb,
            originScreen: origin + toMinaDir * 8f,
            directionAngle: toMinaAngle,
            progress: p,
            ringCount: 5,
            maxTravelPx: 390f,
            startDiamPx: 44f,
            maxDiamPx: 445f,
            foreshorten: 0.28f,
            darkColor: deepNavy,
            primaryColor: azure,
            secondaryColor: brightIce,
            coreColor: whiteHot,
            opacity: 0.98f
        );

        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, originWorld + toMinaDir * MathHelper.Lerp(14f, 165f, ease),
            radiusPx: MathHelper.Lerp(54f, 172f, ease),
            spinZ: Main.GlobalTimeWrappedHourly * 6.0f,
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: toMinaAngle,
            tint: azure * (0.84f * fade),
            additive: true, transformMatrix: transformMatrix, passes: 1
        );

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, origin, null, Emission(azure, (0.52f * early + 0.24f * fade)),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(130f, 310f, ease) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, origin, null, Emission(whiteHot, 0.80f * early),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(74f, 195f, ease) / bloom.Width, SpriteEffects.None, 0f);

        DrawSapphireRays(
            sb, origin,
            diameterPx: MathHelper.Lerp(150f, 440f, ease),
            rotation: toMinaAngle + p * 1.4f,
            outerColor: deepNavy,
            innerColor: azure,
            coreColor: whiteHot,
            intensity: 1.05f * fade,
            rayDensity: 1.35f,
            coreRadius: 0.14f,
            transformMatrix: transformMatrix
        );

        DrawSharpCrossFlare(
            origin + toMinaDir * 10f, toMinaAngle, p,
            maxLengthPx: 340f,
            maxThicknessPx: 24f * fade,
            darkColor: deepNavy,
            glowColor: azure,
            coreColor: whiteHot,
            opacity: fade,
            crossRatio: 0.78f
        );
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
