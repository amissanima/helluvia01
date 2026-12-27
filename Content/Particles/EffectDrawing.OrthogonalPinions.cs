#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public sealed record OrthogonalPinionsVisualPreset(
        float ShadowWidthMult = 1.95f,
        float CoreWidthMult = 0.38f,
        float CornerDiamondPx = 22f,
        float TurnCrossLengthPx = 92f,
        float TurnCrossThicknessPx = 10f,
        float HoverRingDiamPx = 56f)
    {
        public static readonly OrthogonalPinionsVisualPreset Default = new();
    }

    /// <summary>
    /// Рисует бритвенно-чёткий ортогональный шлейф с подсвеченными 90-градусными углами поворота.
    /// </summary>
    internal static void DrawOrthogonalFlightTrail(
        SpriteBatch sb,
        IReadOnlyList<OrthogonalPinionsPlayer.TrailNode> nodes,
        OrthogonalVisualProfile vis,
        OrthogonalPinionsVisualPreset? preset = null)
    {
        if (Main.dedServ || nodes.Count < 2)
            return;

        var p = preset ?? OrthogonalPinionsVisualPreset.Default;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribbonOrig = new(0f, ribbon.Height * 0.5f);

        for (int i = 1; i < nodes.Count; i++)
        {
            var prev = nodes[i - 1];
            var cur = nodes[i];

            Vector2 a = prev.WorldPos - Main.screenPosition;
            Vector2 b = cur.WorldPos - Main.screenPosition;
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 1.5f || len > 240f)
                continue;

            float life01 = 1f - (cur.Age / (float)Math.Max(1, cur.MaxAge));
            float taper = MathHelper.Clamp(i / (float)Math.Max(1, nodes.Count - 1), 0.15f, 1f);
            float alpha = life01 * life01 * taper;
            if (alpha <= 0.01f)
                continue;

            float angle = delta.ToRotation();
            float width = vis.TrailWidthPx * (0.45f + 0.55f * taper);
            Color axisCol = OrthogonalAxisSolver.IsVertical(cur.Direction)
                ? vis.VerticalColor
                : vis.PrimaryColor;

            // 1. Тёмная контрастная подложка для читаемости днём
            sb.Draw(
                ribbon, a, null,
                Surface(vis.ShadowColor, 0.80f * alpha),
                angle, ribbonOrig,
                new Vector2((len + 1f) / ribbon.Width, (width * p.ShadowWidthMult) / ribbon.Height),
                SpriteEffects.None, 0f);

            // 2. Световой кардинальный луч (лазурный по X, золотой по Y)
            sb.Draw(
                ribbon, a, null,
                Emission(axisCol, 0.88f * alpha),
                angle, ribbonOrig,
                new Vector2((len + 1f) / ribbon.Width, width / ribbon.Height),
                SpriteEffects.None, 0f);

            // 3. Белая сердцевина
            sb.Draw(
                ribbon, a, null,
                Emission(vis.CoreColor, 0.94f * alpha),
                angle, ribbonOrig,
                new Vector2((len + 1f) / ribbon.Width, (width * p.CoreWidthMult) / ribbon.Height),
                SpriteEffects.None, 0f);

            // 4. Яркий геометрический узел на точке 90-градусного излома
            if (cur.IsCorner)
            {
                float dSize = p.CornerDiamondPx * (0.55f + 0.45f * life01);
                sb.Draw(
                    bloom, b, null,
                    Emission(axisCol, 0.48f * life01),
                    0f, bloom.Size() * 0.5f,
                    (dSize * 2.2f) / bloom.Width,
                    SpriteEffects.None, 0f);
                sb.Draw(
                    diamond, b, null,
                    Emission(vis.CoreColor, 0.95f * life01),
                    MathHelper.PiOver4, diamond.Size() * 0.5f,
                    dSize / diamond.Width,
                    SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// Вспышка строгого 90-градусного переключения оси (крест + ударное кольцо).
    /// </summary>
    internal static void DrawOrthogonalTurnSnap(
        SpriteBatch sb,
        in OrthogonalPinionsPlayer.TurnSnapFx fx,
        OrthogonalVisualProfile vis,
        OrthogonalPinionsVisualPreset? preset = null)
    {
        if (Main.dedServ)
            return;

        var p = preset ?? OrthogonalPinionsVisualPreset.Default;
        float progress = Math.Clamp(fx.Age / (float)Math.Max(1, fx.MaxAge), 0f, 1f);
        if (progress <= 0f || progress >= 1f)
            return;

        Vector2 screenPos = fx.WorldPos - Main.screenPosition;
        Color axisCol = OrthogonalAxisSolver.IsVertical(fx.ToDir)
            ? vis.VerticalColor
            : vis.PrimaryColor;
        float fade = MathF.Pow(1f - progress, 1.35f);

        Texture2D ring = SoftShockwaveRing;
        float ringDiam = MathHelper.Lerp(18f, 76f, 1f - MathF.Pow(1f - progress, 2.3f));
        sb.Draw(
            ring, screenPos, null,
            Emission(axisCol, 0.72f * fade),
            0f, ring.Size() * 0.5f,
            ringDiam / ring.Width,
            SpriteEffects.None, 0f);

        // Строгий 0°/90° ортогональный крест
        DrawSharpCrossFlare(
            screenPos: screenPos,
            forwardRotation: OrthogonalAxisSolver.ToRotation(fx.ToDir),
            progress: progress,
            maxLengthPx: p.TurnCrossLengthPx,
            maxThicknessPx: p.TurnCrossThicknessPx,
            darkColor: vis.ShadowColor,
            glowColor: axisCol,
            coreColor: vis.CoreColor,
            opacity: 0.95f,
            crossRatio: 0.65f);
    }

    /// <summary>
    /// Компактный кардинальный прицельный ореол при мёртвом зависании в воздухе.
    /// </summary>
    internal static void DrawOrthogonalHoverLock(
        SpriteBatch sb,
        Vector2 worldCenter,
        OrthogonalVisualProfile vis,
        OrthogonalPinionsVisualPreset? preset = null)
    {
        if (Main.dedServ)
            return;

        var p = preset ?? OrthogonalPinionsVisualPreset.Default;
        Vector2 center = worldCenter - Main.screenPosition;
        float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 7.5f);

        Texture2D diamond = SoftSharpDiamond;
        Texture2D ring = SoftShockwaveRing;
        float r = p.HoverRingDiamPx * 0.5f * pulse;

        sb.Draw(
            ring, center, null,
            Emission(vis.PrimaryColor, 0.30f * pulse),
            0f, ring.Size() * 0.5f,
            (r * 2f) / ring.Width,
            SpriteEffects.None, 0f);

        // 4 мини-засечки строго по N/E/S/W
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathHelper.PiOver2;
            Vector2 pos = center + a.ToRotationVector2() * r;
            Color col = (i % 2 == 1) ? vis.VerticalColor : vis.PrimaryColor;
            sb.Draw(
                diamond, pos, null,
                Emission(col, 0.78f * pulse),
                a, diamond.Size() * 0.5f,
                new Vector2(11f / diamond.Width, 3.2f / diamond.Height),
                SpriteEffects.None, 0f);
        }
    }
}
