#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public sealed record KogHookVisualPreset(
        float ShadowWidthMult = 1.85f,
        float CoreWidthMult = 0.42f,
        float NodeSpacingPx = 44f,
        float TimerRingMinPx = 18f,
        float TimerRingMaxPx = 42f)
    {
        public static readonly KogHookVisualPreset Default = new();
    }

    /// <summary>
    /// Рисует энергетический трос, кинетический якорь и индикатор оставшегося времени удержания KoG-крюка.
    /// </summary>
    public static void DrawKogHookTether(
        SpriteBatch sb,
        Vector2 originWorld,
        Vector2 headWorld,
        KogHookState state,
        float speedRatio01,
        float durationRemaining01,
        KogHookVisualProfile vis,
        KogHookVisualPreset? preset = null)
    {
        if (Main.dedServ)
            return;

        var p = preset ?? KogHookVisualPreset.Default;
        Vector2 start = originWorld - Main.screenPosition;
        Vector2 end = headWorld - Main.screenPosition;
        Vector2 delta = end - start;
        float length = delta.Length();
        if (length < 2f)
            return;

        float angle = delta.ToRotation();
        float over01 = Math.Clamp((speedRatio01 - 0.85f) / 0.65f, 0f, 1f);
        Color activeColor = Color.Lerp(vis.ChainColor, vis.OverspeedColor, over01);
        float alpha = state is KogHookState.RetractStart or KogHookState.RetractEnd ? 0.55f : 1f;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;
        Vector2 ribbonOrig = new(0f, ribbon.Height * 0.5f);

        float width = vis.ChainWidthPx * (1f + 0.35f * over01);

        // 1. Тёмная контрастная подложка (читается днём и на ярких аренах)
        sb.Draw(
            ribbon, start, null,
            Surface(vis.ShadowColor, 0.88f * alpha),
            angle, ribbonOrig,
            new Vector2(length / ribbon.Width, (width * p.ShadowWidthMult) / ribbon.Height),
            SpriteEffects.None, 0f);

        // 2. Основной световой трос
        sb.Draw(
            ribbon, start, null,
            Emission(activeColor, 0.92f * alpha),
            angle, ribbonOrig,
            new Vector2(length / ribbon.Width, width / ribbon.Height),
            SpriteEffects.None, 0f);

        // 3. Раскалённая сердцевина троса
        sb.Draw(
            ribbon, start, null,
            Emission(vis.CoreColor, 0.96f * alpha),
            angle, ribbonOrig,
            new Vector2(length / ribbon.Width, (width * p.CoreWidthMult) / ribbon.Height),
            SpriteEffects.None, 0f);

        // 4. Бегущие звенья-импульсы вдоль троса при активной тяге
        if (state == KogHookState.Grabbed && length > p.NodeSpacingPx)
        {
            float flow = (Main.GlobalTimeWrappedHourly * (6.5f + 5.5f * over01)) % 1f;
            int nodes = Math.Clamp((int)(length / p.NodeSpacingPx), 1, 14);
            for (int i = 0; i < nodes; i++)
            {
                float u = (i + flow) / nodes;
                Vector2 nodePos = Vector2.Lerp(start, end, u);
                float nodeFade = MathF.Sin(u * MathHelper.Pi) * alpha;
                sb.Draw(
                    diamond, nodePos, null,
                    Emission(vis.CoreColor, 0.72f * nodeFade),
                    angle, diamond.Size() * 0.5f,
                    new Vector2(14f / diamond.Width, 4.2f / diamond.Height),
                    SpriteEffects.None, 0f);
            }
        }

        // 5. Кольцо-таймер удержания на якоре (плавно сжимается к моменту автоотцепа 1.25 с)
        if (state == KogHookState.Grabbed && durationRemaining01 < 0.999f)
        {
            float ringDiam = MathHelper.Lerp(p.TimerRingMinPx, p.TimerRingMaxPx, durationRemaining01);
            Color timerColor = durationRemaining01 < 0.28f ? vis.UnhookableColor : activeColor;
            sb.Draw(
                ring, end, null,
                Emission(timerColor, 0.68f),
                Main.GlobalTimeWrappedHourly * 2.2f,
                ring.Size() * 0.5f,
                ringDiam / ring.Width,
                SpriteEffects.None, 0f);
        }

        // 6. Наконечник-коготь крюка (двухзубцовый кинетический гарпун)
        float head = vis.HeadSizePx;
        sb.Draw(
            bloom, end, null,
            Emission(activeColor, (0.42f + 0.28f * over01) * alpha),
            0f, bloom.Size() * 0.5f,
            (head * 2.4f) / bloom.Width,
            SpriteEffects.None, 0f);

        for (int side = -1; side <= 1; side += 2)
        {
            float barbAngle = angle + MathHelper.Pi + side * 0.56f;
            Vector2 barbPos = end + barbAngle.ToRotationVector2() * (head * 0.35f);
            sb.Draw(
                diamond, barbPos, null,
                Surface(vis.ShadowColor, 0.94f * alpha),
                barbAngle, diamond.Size() * 0.5f,
                new Vector2((head * 0.95f) / diamond.Width, (head * 0.34f) / diamond.Height),
                SpriteEffects.None, 0f);
            sb.Draw(
                diamond, barbPos, null,
                Emission(activeColor, 0.96f * alpha),
                barbAngle, diamond.Size() * 0.5f,
                new Vector2((head * 0.80f) / diamond.Width, (head * 0.20f) / diamond.Height),
                SpriteEffects.None, 0f);
        }

        sb.Draw(
            diamond, end, null,
            Surface(vis.ShadowColor, 0.95f * alpha),
            angle, diamond.Size() * 0.5f,
            new Vector2((head * 1.15f) / diamond.Width, (head * 0.42f) / diamond.Height),
            SpriteEffects.None, 0f);
        sb.Draw(
            diamond, end, null,
            Emission(vis.CoreColor, 1.0f * alpha),
            angle, diamond.Size() * 0.5f,
            new Vector2((head * 0.85f) / diamond.Width, (head * 0.22f) / diamond.Height),
            SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Вспышка в точке зацепа или отскока от unhookable-поверхности.
    /// </summary>
    public static void DrawKogHookImpact(
        SpriteBatch sb,
        Vector2 worldPos,
        float impactAngle,
        float progress01,
        bool unhookable,
        KogHookVisualProfile vis)
    {
        if (Main.dedServ || progress01 <= 0f || progress01 >= 1f)
            return;

        Vector2 screenPos = worldPos - Main.screenPosition;
        Color mainCol = unhookable ? vis.UnhookableColor : vis.ChainColor;
        float fade = MathF.Pow(1f - progress01, 1.35f);

        Texture2D ring = SoftShockwaveRing;
        float ringDiam = MathHelper.Lerp(14f, unhookable ? 64f : 52f, 1f - MathF.Pow(1f - progress01, 2.2f));
        sb.Draw(
            ring, screenPos, null,
            Emission(mainCol, 0.82f * fade),
            impactAngle, ring.Size() * 0.5f,
            ringDiam / ring.Width,
            SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: screenPos,
            forwardRotation: impactAngle,
            progress: progress01,
            maxLengthPx: unhookable ? 68f : 56f,
            maxThicknessPx: unhookable ? 9f : 7.5f,
            darkColor: vis.ShadowColor,
            glowColor: mainCol,
            coreColor: vis.CoreColor,
            opacity: 0.95f,
            crossRatio: 0.55f);
    }
}