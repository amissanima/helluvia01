#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

/// <summary>
/// Базовый класс для подкласса парных Кинжалов (Daggers):
/// - ЛКМ: буря одновременных сверхбыстрых ударов обоими кинжалами + частые дальние колющие выпады;
/// - ПКМ: можно кинуть до 2 кинжалов (попавшие в тайл сразу возвращаются к игроку);
/// - ЛКМ по воткнутым во врагов кинжалам: теневая казнь (2 цели -> 2 прыжка подряд; 2 метки на 1 цели -> двойной урон!).
/// </summary>
public abstract class CustomDaggerWeapon : CustomMeleeWeapon
{
    private static readonly Dictionary<int, CustomDaggerWeapon> _registry = new();

    public abstract DaggerProfile Dagger { get; }

    protected override DamageClass DefaultDamageType => ModContent.GetInstance<DaggerDamageClass>();

    public virtual DamageClass LodgedTickDamageType => ModContent.GetInstance<DaggerDamageClass>();

    protected override int SwingType => ModContent.ProjectileType<DaggerLmbSlashHoldout>();

    public static CustomDaggerWeapon? InstanceFor(int itemType) =>
        _registry.TryGetValue(itemType, out CustomDaggerWeapon? inst) ? inst : null;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.DamageType = ModContent.GetInstance<DaggerDamageClass>();
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        _registry[Type] = this;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void Unload()
    {
        _registry.Clear();
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<DaggerShadowExecutionHoldout>()] > 0)
            return false;

        var dp = player.GetModPlayer<DaggerPlayer>();
        bool isRmb = player.altFunctionUse == 2;
        DaggerProfile cfg = Dagger;

        if (isRmb)
        {
            if (!dp.CanThrowAnotherNow)
                return false;

            if (Profile.Charges is { } charges && !player.GetModPlayer<ItemChargePlayer>().CanUse(Item, charges))
                return false;

            int activeDaggers = dp.CountActiveThrownDaggers(Type);
            return activeDaggers < Math.Max(1, cfg.MaxActiveDaggers);
        }

        // ЛКМ: если есть хоть один воткнутый во врага кинжал -> сразу разрешаем теневую казнь!
        if (dp.CollectLodgedNpcDaggers(Type).Count > 0)
            return true;

        // Иначе ЛКМ-буря в ближнем бою (если хотя бы 1 кинжал в руках — не ждём возврата промахнувшегося!)
        if (dp.CountActiveThrownDaggers(Type) >= Math.Max(1, cfg.MaxActiveDaggers))
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<DaggerLmbSlashHoldout>()] > 0)
            return false;

        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        var dp = player.GetModPlayer<DaggerPlayer>();
        bool isRmb = player.altFunctionUse == 2;
        DaggerProfile cfg = Dagger;

        // =====================================================================
        // ВЕТКА 1: ПКМ — БРОСОК 1-ГО ИЛИ 2-ГО КИНЖАЛА!
        // =====================================================================
        if (isRmb)
        {
            int activeCount = dp.CountActiveThrownDaggers(Type);
            if (activeCount >= Math.Max(1, cfg.MaxActiveDaggers))
                return false;

            dp.StartThrowCadence(cfg.ThrowCadenceTicks);
            player.GetModPlayer<MeleeComboPlayer>().ResetCombo();

            Vector2 aimThrow = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = activeCount == 0 ? 0.35f : 0.52f, Volume = 0.85f }, player.MountedCenter);

            Projectile.NewProjectile(
                source,
                player.MountedCenter + aimThrow * 16f,
                aimThrow * cfg.ThrowSpeed,
                ModContent.ProjectileType<DaggerThrownProjectile>(),
                damage,
                knockback * 0.9f,
                player.whoAmI,
                ai0: Type,
                ai1: activeCount // 0 = первый кинжал, 1 = второй кинжал
            );
            return false;
        }

        // =====================================================================
        // ВЕТКА 2: ЛКМ ПО ВОТКНУТЫМ ВО ВРАГОВ КИНЖАЛАМ — ОДИНАРНАЯ / ДВОЙНАЯ ТЕНЕВАЯ КАЗНЬ!
        // =====================================================================
        var lodged = dp.CollectLodgedNpcDaggers(Type);
        if (lodged.Count > 0)
        {
            bool isGraze = dp.CheckGrazeNow(cfg.GrazeRadiusPx, out Vector2 grazePos);

            // Запускаем КД навыка (8с обычно, 4с [-50%] при Graze!)
            if (Profile.Charges is { } charges)
            {
                player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges);
                if (isGraze)
                {
                    int refundTicks = Math.Max(0, cfg.ExecutionCooldownTicks - cfg.GrazeCooldownTicks);
                    ReduceChargeCooldownOnHitLayer.AdvanceChargePool(player, Item, charges, refundTicks);
                }
            }

            if (isGraze && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.90f }, player.Center);
                CombatText.NewText(player.Hitbox, cfg.ResolvedCore, "GRAZE STEP!", dramatic: true);
                EffectDrawing.SpawnParallaxNeedleWave(grazePos, 18, 10f, 34f, cfg.ResolvedPrimary, cfg.ResolvedCore, 0.89f, 8, 16, 1.25f);
            }

            // Сортируем по расстоянию от игрока, чтобы при 2 разных целях первым прыгнуть к ближайшей!
            lodged.Sort((a, b) =>
                Vector2.DistanceSquared(player.MountedCenter, a.Proj.Center)
                .CompareTo(Vector2.DistanceSquared(player.MountedCenter, b.Proj.Center)));

            int firstNpc = lodged[0].Mod.LodgedNpcIndex;
            int secondNpc = -1;
            bool doubleDamageSingle = false;

            if (lodged.Count >= 2)
            {
                int candSecond = lodged[1].Mod.LodgedNpcIndex;
                if (candSecond == firstNpc)
                    doubleDamageSingle = true; // Обе метки на одной цели -> ДВОЙНОЙ УРОН!
                else
                    secondNpc = candSecond;    // 2 разные цели -> 2 последовательных теневых прыжка!
            }

            Vector2 firstPos = lodged[0].Proj.Center;
            for (int i = 0; i < lodged.Count; i++)
                lodged[i].Mod.ConsumeForShadowExecution();

            player.GetModPlayer<MeleeComboPlayer>().ResetCombo();

            // Пакуем флаги в ai2 (бит 0 = isGraze, бит 1 = doubleDamageSingle) и secondNpc в Projectile.localAI[0] после спавна!
            int flags = (isGraze ? 1 : 0) | (doubleDamageSingle ? 2 : 0);
            int idx = Projectile.NewProjectile(
                source,
                player.MountedCenter,
                (firstPos - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction),
                ModContent.ProjectileType<DaggerShadowExecutionHoldout>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type,
                ai1: firstNpc,
                ai2: flags
            );
            if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is DaggerShadowExecutionHoldout exec)
                exec.ConfigureSecondTarget(secondNpc);

            return false;
        }

        // =====================================================================
        // ВЕТКА 3: ЛКМ — СВЕРХБЫСТРАЯ БУРЯ ОБОИХ КИНЖАЛОВ + ЧАСТЫЕ ДАЛЬНИЕ ВЫПАДЫ!
        // =====================================================================
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        int duration = Math.Max(7, player.itemAnimationMax);
        int step = player.GetModPlayer<MeleeComboPlayer>().AdvanceCustomCombo(
            Type,
            comboCount: 6,
            durationTicks: duration,
            comboWindowTicks: 30
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<DaggerLmbSlashHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: duration
        );
        return false;
    }
}
