#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Пробивает многооктавными молниями DrawUltraHDLightning вдоль клинка и по дуге взмаха.
/// </summary>
public sealed record BladeArcLightningLayer(
    Color DarkInk,
    Color GlowColor,
    Color CoreColor,
    int ArcCount = 2,
    float JaggednessPx = 14f,
    float ThicknessPx = 4.2f,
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

            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch,
                pStart - Main.screenPosition,
                pEnd - Main.screenPosition,
                seed: snapTick * 3.7f + i * 19.3f + ctx.Projectile.identity,
                thicknessPx: ThicknessPx * envelope,
                maxDisplacementPx: JaggednessPx * (0.75f + 0.45f * envelope),
                opacity: 0.92f * envelope,
                darkShadowColor: DarkInk,
                primaryGlowColor: GlowColor,
                coreColor: CoreColor,
                spawnBranches: i == 0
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
/// Замена ванильному SwingDust: срывает стилизованные частицы ParticleSystem вдоль дуги взмаха.
/// </summary>
public sealed record SwingParticleEmitterLayer(
    ParticleSystemStyle PrimaryStyle,
    ParticleSystemStyle? SecondaryStyle = null,
    int CountPerTick = 2,
    float TangentialSpeed = 6.2f,
    float MinScale = 0.55f,
    float MaxScale = 1.05f
) : IMeleeSwingLayer
{
    public void OnUpdate(in MeleeSwingContext ctx)
    {
        if (Main.dedServ || !ctx.Cutting || CountPerTick <= 0)
            return;

        Vector2 tangent = new Vector2(-ctx.BladeDir.Y, ctx.BladeDir.X) * ctx.SwingDirection;
        for (int i = 0; i < CountPerTick; i++)
        {
            float ratio = Main.rand.NextFloat(0.45f, 1.02f);
            Vector2 pos = ctx.PivotWorld + ctx.BladeDir * (ctx.EdgeLength * ratio);
            Vector2 vel = tangent * Main.rand.NextFloat(TangentialSpeed * 0.65f, TangentialSpeed * 1.35f)
                + ctx.BladeDir * Main.rand.NextFloat(1.0f, 3.0f);

            ParticleSystemStyle style = (SecondaryStyle != null && i == 0 && Main.rand.NextBool(2))
                ? SecondaryStyle
                : PrimaryStyle;

            ParticleSystem.Spawn(
                style,
                pos,
                vel,
                scaleMult: Main.rand.NextFloat(MinScale, MaxScale)
            );
        }
    }
}

/// <summary>
/// Кинематографичный отклик на попадание через EffectDrawing.SpawnParallaxNeedleWave + ParticleSystem (без вспышек экрана и без Dust!).
/// </summary>
public sealed record CinematicHitPunchLayer(
    Color GlowColor,
    Color CoreColor,
    ParticleSystemStyle? HitSparkStyle = null,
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

        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: hitPos,
            count: heavyMoment ? 16 : 9,
            minSpeed: heavyMoment ? 9f : 6f,
            maxSpeed: heavyMoment ? 28f : 18f,
            glowColor: GlowColor,
            coreColor: CoreColor,
            drag: 0.89f,
            minLife: 7,
            maxLife: heavyMoment ? 16 : 12,
            lengthScale: heavyMoment ? 1.18f : 0.88f,
            coneAngle: tangent.ToRotation(),
            coneSpread: 1.35f
        );

        if (HitSparkStyle != null)
        {
            ParticleSystem.SpawnBurst(
                HitSparkStyle,
                hitPos,
                count: heavyMoment ? 10 : 5,
                minSpeed: 3.0f,
                maxSpeed: heavyMoment ? 12.5f : 8.5f,
                minScale: 0.60f,
                maxScale: heavyMoment ? 1.30f : 0.95f
            );
        }

        if (ctx.Projectile.owner == Main.myPlayer && heavyMoment && HitShake > 0f)
        {
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                hitPos, tangent, HitShake * (ctx.IsFinisher ? 1.3f : 1f), 9f, 9, 600f
            ));
        }
    }
}

/// <summary>
/// Переиспользуемый слой: ускоряет восстановление зарядов ItemChargePlayer (напр. -2 сек = 120 тиков) за попадание ЛКМ.
/// Безопасен при попадании по толпе: срабатывает не чаще 1 раза за взмах (по Projectile.whoAmI / короткому ICD).
/// </summary>
public sealed record ReduceChargeCooldownOnHitLayer(
    int ReductionTicks = 120
) : IMeleeSwingLayer
{
    public void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (ReductionTicks <= 0 || ctx.Projectile.owner != Main.myPlayer)
            return;

        if (ctx.Profile.Charges is not { } charges)
            return;

        Player owner = ctx.Owner;
        if (owner.HeldItem.type != ctx.BladeType)
            return;

        // Гарантируем 1 срабатывание на один взмах (через локальный маркер на ModPlayer)
        var tracker = owner.GetModPlayer<MeleeChargeRefundTracker>();
        if (!tracker.TryConsumeRefundSlot(ctx.Projectile.identity))
            return;

        AdvanceChargePool(owner, owner.HeldItem, charges, ReductionTicks);
    }

    public static void AdvanceChargePool(Player player, Item item, ItemChargesProfile charges, int reductionTicks)
    {
        if (reductionTicks <= 0)
            return;

        var state = player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(item, charges);
        int max = Math.Max(1, charges.MaxCharges);
        int rechargeReq = Math.Max(1, charges.RechargeTicks);

        if (state.CooldownTimer > 0)
            state.CooldownTimer = Math.Max(0, state.CooldownTimer - reductionTicks);

        if (state.Charges >= max)
            return;

        state.RechargeTimer += reductionTicks;
        bool gainedCharge = false;
        while (state.Charges < max && state.RechargeTimer >= rechargeReq)
        {
            state.RechargeTimer -= rechargeReq;
            state.Charges = charges.RechargeAllAtOnce ? max : Math.Min(max, state.Charges + 1);
            gainedCharge = true;
        }

        if (state.Charges >= max)
            state.RechargeTimer = 0;

        if (gainedCharge && player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            SoundStyle sound = charges.ReadySound ?? (SoundID.MaxMana with { Pitch = 0.42f, Volume = 0.65f });
            SoundEngine.PlaySound(sound, player.Center);

            string label = charges.ReadyLabel ?? item.Name;
            Color color = charges.ReadyColor ?? new Color(44, 232, 214);
            CombatText.NewText(player.Hitbox, color, $"{label} ({state.Charges}/{max})", dramatic: false);
        }
    }
}

public sealed class MeleeChargeRefundTracker : ModPlayer
{
    private int _lastProjectileIdentity = -1;
    private ulong _lastRefundTick;

    public bool TryConsumeRefundSlot(int projectileIdentity)
    {
        if (_lastProjectileIdentity == projectileIdentity && Main.GameUpdateCount - _lastRefundTick < 40)
            return false;

        _lastProjectileIdentity = projectileIdentity;
        _lastRefundTick = Main.GameUpdateCount;
        return true;
    }

    public override void UpdateDead()
    {
        _lastProjectileIdentity = -1;
        _lastRefundTick = 0;
    }
}
