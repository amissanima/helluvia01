#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Пробивает ломаными молниями вдоль клинка и по дуге взмаха во время активного реза.
/// </summary>
public sealed record BladeArcLightningLayer(
    Color DarkInk,
    Color GlowColor,
    Color CoreColor,
    int ArcCount = 2,
    float JaggednessPx = 14f,
    float ThicknessPx = 5.5f,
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

        int snapTick = (int)(Main.GameUpdateCount / 2);
        int count = ctx.IsFinisher ? ArcCount + 1 : ArcCount;

        for (int i = 0; i < count; i++)
        {
            float startRatio = 0.18f + i * 0.14f;
            float endRatio = Math.Min(1.06f, 0.85f + i * 0.10f);
            Vector2 pStart = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * startRatio);
            Vector2 pEnd = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * endRatio);

            float lagAngle = ctx.CurrentAngle - ctx.SwingDirection * (0.28f + i * 0.18f) * envelope;
            if (i > 0)
                pStart = ctx.PivotWorld + lagAngle.ToRotationVector2() * (ctx.EdgeLength * (0.62f + 0.12f * i));

            EffectDrawing.DrawJaggedLightning(
                Main.spriteBatch,
                pStart,
                pEnd,
                segments: 6,
                jaggednessPx: JaggednessPx * (0.75f + 0.45f * envelope),
                thicknessPx: ThicknessPx * envelope,
                opacity: 0.92f * envelope,
                seed: snapTick * 3.7f + i * 19.3f + ctx.Projectile.identity,
                darkInk: DarkInk,
                glowColor: GlowColor,
                coreColor: CoreColor
            );
        }
    }
}

/// <summary>
/// Рисует шейдерный пространственный разлом прямо вдоль режущей плоскости в пике взмаха.
/// </summary>
public sealed record DimensionalRiftBladeLayer(
    Color VoidColor,
    Color EdgeColor,
    Color CoreColor,
    float WidthPx = 46f,
    float LengthMultiplier = 1.18f,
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
        if (envelope <= 0.10f)
            return;

        Vector2 mid = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * 0.62f);
        float len = ctx.EdgeLength * LengthMultiplier * (0.75f + 0.35f * envelope);
        float width = WidthPx * (ctx.IsFinisher ? 1.35f : 1.0f) * envelope;

        EffectDrawing.DrawDimensionalRift(
            Main.spriteBatch,
            worldCenter: mid,
            rotation: ctx.CurrentAngle,
            lengthPx: len,
            widthPx: width,
            openProgress: envelope,
            collapseProgress: ctx.IsFinisher ? envelope * 0.65f : 0f,
            opacity: 0.92f * envelope,
            seed: ctx.Projectile.identity * 7.1f + ctx.Stroke * 13.3f,
            voidColor: VoidColor,
            edgeColor: EdgeColor,
            coreColor: CoreColor
        );
    }
}

/// <summary>
/// Кинематографичный отклик на попадание: направленный веер искр и лёгкий импульс камеры (без экранных вспышек).
/// </summary>
public sealed record CinematicHitPunchLayer(
    Color FlashColor,
    int PrimaryDustType = DustID.DungeonSpirit,
    int SecondaryDustType = DustID.ShadowbeamStaff,
    float HitShake = 2.8f
) : IMeleeSwingLayer
{
    public void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.dedServ)
            return;

        Vector2 hitPos = Vector2.Clamp(ctx.TipWorld, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());
        Vector2 tangent = new Vector2(-ctx.BladeDir.Y, ctx.BladeDir.X) * ctx.SwingDirection;
        bool heavyMoment = hit.Crit || ctx.IsFinisher;

        int count = heavyMoment ? 16 : 9;
        for (int i = 0; i < count; i++)
        {
            Vector2 vel = tangent.RotatedByRandom(0.55f) * Main.rand.NextFloat(4.5f, heavyMoment ? 13.5f : 9.0f);
            int dType = i % 3 == 0 ? SecondaryDustType : PrimaryDustType;
            Dust d = Dust.NewDustPerfect(hitPos, dType, vel, Alpha: 25, Scale: Main.rand.NextFloat(1.05f, heavyMoment ? 1.75f : 1.35f));
            d.noGravity = true;
        }

        if (ctx.Projectile.owner == Main.myPlayer && heavyMoment && HitShake > 0f)
        {
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                hitPos, tangent, HitShake * (ctx.IsFinisher ? 1.3f : 1f), 9f, 9, 600f
            ));
        }
    }
}
