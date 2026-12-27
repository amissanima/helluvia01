#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Шейдерный слой стихийного потока (песок, пламя, магма, серный жар) вдоль плоскости удара.
/// Использует LiquidFlameArc.fx без экранных вспышек и постоянных эффектов.
/// </summary>
public sealed record LiquidElementBladeLayer(
    Color DarkColor,
    Color MidColor,
    Color CoreColor,
    float WidthPx = 44f,
    float LengthMultiplier = 1.24f,
    float FlowSpeed = 5.6f,
    float Turbulence = 1.05f,
    float Heat = 0.30f,
    bool FinisherOnly = false
) : IMeleeSwingLayer
{
    public void DrawBehind(in MeleeSwingContext ctx)
    {
        if (Main.dedServ || !ctx.Cutting)
            return;

        if (FinisherOnly && !ctx.IsFinisher)
            return;

        float envelope = MathF.Sin(ctx.CutProgress * MathHelper.Pi);
        if (envelope <= 0.08f)
            return;

        Vector2 mid = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * 0.62f);
        float len = ctx.EdgeLength * LengthMultiplier * (0.78f + 0.32f * envelope);
        float wid = WidthPx * (ctx.IsFinisher ? 1.32f : 1.0f) * envelope;

        EffectDrawing.DrawLiquidElementArc(
            Main.spriteBatch,
            worldCenter: mid,
            rotation: ctx.CurrentAngle,
            lengthPx: len,
            widthPx: wid,
            opacity: 0.94f * envelope,
            seed: ctx.Projectile.identity * 5.3f + ctx.Stroke * 11.7f,
            darkColor: DarkColor,
            midColor: MidColor,
            coreColor: CoreColor,
            flowSpeed: FlowSpeed,
            turbulence: Turbulence,
            heat: ctx.IsFinisher ? Math.Min(1f, Heat + 0.35f) : Heat
        );
    }
}

/// <summary>
/// Шейдерный слой высоковольтных разрядов (VoltaicChainArc.fx) вдоль лезвия и по хорде замаха.
/// </summary>
public sealed record VoltaicSurgeBladeLayer(
    Color DarkColor,
    Color ArcColor,
    Color CoreColor,
    float WidthPx = 38f,
    float Jaggedness = 0.50f,
    float BoltFreq = 7.5f,
    float SnapRate = 18f,
    bool DrawChordArc = true,
    bool FinisherOnly = false
) : IMeleeSwingLayer
{
    public void DrawOver(in MeleeSwingContext ctx)
    {
        if (Main.dedServ || !ctx.Cutting)
            return;

        if (FinisherOnly && !ctx.IsFinisher)
            return;

        float envelope = MathF.Sin(ctx.CutProgress * MathHelper.Pi);
        if (envelope <= 0.08f)
            return;

        Vector2 bladeStart = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * 0.16f);
        Vector2 bladeEnd = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * 1.08f);

        EffectDrawing.DrawVoltaicBeamArc(
            Main.spriteBatch,
            startWorld: bladeStart,
            endWorld: bladeEnd,
            widthPx: WidthPx * (ctx.IsFinisher ? 1.30f : 1.0f) * envelope,
            opacity: 0.95f * envelope,
            seed: ctx.Projectile.identity * 4.7f + ctx.Stroke * 9.1f,
            darkColor: DarkColor,
            arcColor: ArcColor,
            coreColor: CoreColor,
            jaggedness: Jaggedness,
            boltFreq: BoltFreq,
            snapRate: SnapRate
        );

        if (DrawChordArc && ctx.CurrentSweptRadians > 0.25f)
        {
            float lagAngle = ctx.CurrentAngle - ctx.SwingDirection * Math.Min(0.85f, ctx.CurrentSweptRadians * 0.65f);
            Vector2 arcTail = ctx.PivotWorld + lagAngle.ToRotationVector2() * (ctx.EdgeLength * 0.92f);

            EffectDrawing.DrawVoltaicBeamArc(
                Main.spriteBatch,
                startWorld: arcTail,
                endWorld: bladeEnd,
                widthPx: WidthPx * 0.82f * envelope,
                opacity: 0.85f * envelope,
                seed: ctx.Projectile.identity * 9.3f + ctx.Stroke * 17.1f + 3.3f,
                darkColor: DarkColor,
                arcColor: ArcColor,
                coreColor: CoreColor,
                jaggedness: Jaggedness * 1.15f,
                boltFreq: BoltFreq * 0.9f,
                snapRate: SnapRate
            );
        }
    }
}

/// <summary>
/// Шейдерный слой кристаллического / кварцевого / ледяного / призматического лезвия (ArcanePrismSlash.fx).
/// </summary>
public sealed record ArcanePrismBladeLayer(
    Color DarkColor,
    Color FacetColor,
    Color SpecColor,
    float WidthPx = 48f,
    float LengthMultiplier = 1.20f,
    float FacetDensity = 7.5f,
    float ShimmerSpeed = 5.2f,
    float Shatter = 0.35f,
    bool FinisherOnly = false
) : IMeleeSwingLayer
{
    public void DrawBehind(in MeleeSwingContext ctx)
    {
        if (Main.dedServ || !ctx.Cutting)
            return;

        if (FinisherOnly && !ctx.IsFinisher)
            return;

        float envelope = MathF.Sin(ctx.CutProgress * MathHelper.Pi);
        if (envelope <= 0.08f)
            return;

        Vector2 mid = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * 0.62f);
        float len = ctx.EdgeLength * LengthMultiplier * (0.76f + 0.34f * envelope);
        float wid = WidthPx * (ctx.IsFinisher ? 1.35f : 1.0f) * envelope;

        EffectDrawing.DrawArcanePrismSlash(
            Main.spriteBatch,
            worldCenter: mid,
            rotation: ctx.CurrentAngle,
            lengthPx: len,
            widthPx: wid,
            opacity: 0.94f * envelope,
            seed: ctx.Projectile.identity * 6.1f + ctx.Stroke * 13.9f,
            darkColor: DarkColor,
            facetColor: FacetColor,
            specColor: SpecColor,
            facetDensity: FacetDensity,
            shimmerSpeed: ShimmerSpeed,
            shatter: ctx.IsFinisher ? Math.Min(1f, Shatter + 0.45f) : Shatter
        );
    }
}
