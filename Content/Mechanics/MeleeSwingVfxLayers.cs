#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Иммутабельный снимок геометрии и состояния текущего тика взмаха.
/// Передаётся во все VFX-слои и коллбэки без повторных расчётов.
/// </summary>
public readonly struct MeleeSwingContext
{
    public Projectile Projectile { get; init; }
    public Player Owner { get; init; }
    public MeleeWeaponProfile Profile { get; init; }
    public MeleeStroke Move { get; init; }
    public int BladeType { get; init; }
    public int Stroke { get; init; }
    public bool IsFinisher { get; init; }
    public bool IsCasting { get; init; }
    public bool Cutting { get; init; }

    public float Progress { get; init; }
    public float PreviousProgress { get; init; }
    public float CutProgress { get; init; } // 0..1 внутри окна реза (Start..End)
    public float AimAngle { get; init; }
    public float CurrentAngle { get; init; }
    public float Handedness { get; init; }
    public float EdgeLength { get; init; }
    public Vector2 BladeScale2D { get; init; }

    public Vector2 PivotWorld { get; init; }
    public Vector2 TipWorld { get; init; }
    public Vector2 BladeDir { get; init; }

    public int SwingDirection { get; init; } // -1 / +1
    public float CurrentSweptRadians { get; init; }
    public float DynamicTilt { get; init; }
    public float TrailFade { get; init; }
    public float AwakeningCharge { get; init; }
}

/// <summary>
/// Расширяемый визуальный/шейдерный модуль для любого melee-оружия или отдельного удара комбо.
/// Реализации обязаны быть stateless (без мутабельных полей на инстанс), т.к. профиль шарится между игроками.
/// </summary>
public interface IMeleeSwingLayer
{
    void OnUpdate(in MeleeSwingContext ctx) { }
    void DrawBehind(in MeleeSwingContext ctx) { }
    void DrawOver(in MeleeSwingContext ctx) { }
    void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone) { }
}

/// <summary>
/// Переиспользуемый слой: скользящая к острию звезда/блик во второй половине взмаха
/// (ранее была захардкожена в BladeSwing под VajraDuelistBlade).
/// </summary>
public sealed record TipStarFlareLayer(
    float SizePx = 40f,
    float StartProgress = 0.50f,
    Color? HaloColor = null,
    Color? CoreColor = null,
    bool FinisherOnly = false
) : IMeleeSwingLayer
{
    public void DrawOver(in MeleeSwingContext ctx)
    {
        if (FinisherOnly && !ctx.IsFinisher)
            return;

        if (ctx.Progress < StartProgress)
            return;

        float starT = MathHelper.Clamp(
            (ctx.Progress - StartProgress) / Math.Max(0.01f, 1f - StartProgress),
            0f, 1f
        );

        float slideT = 1f - MathF.Pow(1f - Math.Min(1f, starT * 1.45f), 2.2f);
        float bladeDist = ctx.EdgeLength * MathHelper.Lerp(0.45f, 1.01f, slideT);
        Vector2 starPos = ctx.PivotWorld - Main.screenPosition + ctx.BladeDir * bladeDist;

        float sizeGrow = MathHelper.Lerp(0.35f, 1.45f, MathF.Pow(starT, 0.75f));
        float starOpacity = starT < 0.25f
            ? starT / 0.25f
            : MathF.Pow(1f - (starT - 0.25f) / 0.75f, 1.4f);

        if (starOpacity <= 0.01f)
            return;

        Texture2D starTex = EffectDrawing.PointedStarRay;
        Vector2 starOrigin = starTex.Size() * 0.5f;
        float maxSpan = SizePx * sizeGrow;
        float thickness = 4.2f * sizeGrow;

        Color halo = HaloColor ?? ctx.Profile.SheenColor ?? new Color(200, 225, 255);
        Color core = CoreColor ?? Color.White;

        Vector2 hScale = new(maxSpan / starTex.Width, thickness / starTex.Height);
        Vector2 vScale = new((maxSpan * 0.85f) / starTex.Width, (thickness * 0.9f) / starTex.Height);

        Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(halo, 0.90f * starOpacity),
            ctx.CurrentAngle, starOrigin, hScale * 1.15f, SpriteEffects.None);
        Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(halo, 0.90f * starOpacity),
            ctx.CurrentAngle + MathHelper.PiOver2, starOrigin, vScale * 1.15f, SpriteEffects.None);

        Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(core, starOpacity),
            ctx.CurrentAngle, starOrigin, hScale * new Vector2(0.75f, 0.45f), SpriteEffects.None);
        Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(core, starOpacity),
            ctx.CurrentAngle + MathHelper.PiOver2, starOrigin, vScale * new Vector2(0.75f, 0.45f), SpriteEffects.None);
    }
}