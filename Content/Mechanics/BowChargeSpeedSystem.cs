#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Единая система скейлинга скорости натяжения/зарядки всех луков и арбалетов от Attack Speed игрока.
/// Формула по умолчанию (AttackSpeedWeight = 0.20f):
///   chargeSpeedMult = 1.0 + (rawAttackSpeed - 1.0) * weight
///   resolvedTicks   = Round(baseTicks / chargeSpeedMult)
/// Пример: если Attack Speed даёт ×2.0 скорость стрельбы (+100%), скорость зарядки/натяжения получает +20% (×1.20).
/// Учитывает особенности классов helluvia01:
/// - Ranged / прочие: player.GetWeaponAttackSpeed(item);
/// - OccultDamageClass: max(Occult/Generic, Ranged) без двойного сложения Generic;
/// - FaithDamageClass: max(Faith, Melee, Ranged, Magic) в унисон с FaithDamagePlayer!
/// </summary>
public static class BowChargeSpeedSystem
{
    public static float GetEffectiveAttackSpeed(Player? player, BowWeaponProfile? profile, Item? item = null)
    {
        if (player == null || !player.active)
            return 1f;

        Item? effectiveItem = item ?? (player.HeldItem is { IsAir: false } held ? held : null);
        DamageClass dmgClass = effectiveItem?.DamageType ?? profile?.DamageType ?? DamageClass.Ranged;

        float raw = effectiveItem != null
            ? player.GetWeaponAttackSpeed(effectiveItem)
            : player.GetTotalAttackSpeed(dmgClass);

        if (dmgClass.CountsAsClass<FaithDamageClass>())
        {
            // FaithDamageClass не наследует Generic напрямую — берём лучшую скорость среди Melee/Ranged/Magic!
            float bestClassSpeed = MathF.Max(
                player.GetTotalAttackSpeed(DamageClass.Melee),
                MathF.Max(
                    player.GetTotalAttackSpeed(DamageClass.Ranged),
                    player.GetTotalAttackSpeed(DamageClass.Magic)
                )
            );
            raw = MathF.Max(raw, bestClassSpeed);
        }
        else if (dmgClass.CountsAsClass<OccultDamageClass>())
        {
            // OccultDamageClass наследует Generic, но не Ranged — позволяем луковым/рейндж-аксессуарам тоже ускорять натяжение без дабл-дипа Generic!
            raw = MathF.Max(raw, player.GetTotalAttackSpeed(DamageClass.Ranged));
        }

        return float.IsFinite(raw) ? MathF.Max(0.1f, raw) : 1f;
    }

    public static float GetChargeSpeedMultiplier(
        Player? player,
        BowWeaponProfile? profile,
        Item? item = null,
        bool isRmb = false)
    {
        BowChargeSpeedProfile cfg = profile?.ChargeSpeed ?? BowChargeSpeedProfile.Default;
        if (cfg.AttackSpeedWeight <= 0f || (isRmb && !cfg.ScaleRmbCharge))
            return 1f;

        float rawAttackSpeed = GetEffectiveAttackSpeed(player, profile, item);
        float mult = 1f + (rawAttackSpeed - 1f) * cfg.AttackSpeedWeight;
        return Math.Clamp(mult, cfg.MinSpeedMultiplier, cfg.MaxSpeedMultiplier);
    }

    public static int ResolveChargeTicks(
        Player? player,
        int baseTicks,
        BowWeaponProfile? profile,
        Item? item = null,
        bool isRmb = false,
        int minTicksOverride = -1)
    {
        if (baseTicks <= 1)
            return Math.Max(1, baseTicks);

        BowChargeSpeedProfile cfg = profile?.ChargeSpeed ?? BowChargeSpeedProfile.Default;
        float mult = GetChargeSpeedMultiplier(player, profile, item, isRmb);
        int minTicks = minTicksOverride > 0 ? minTicksOverride : Math.Max(1, cfg.MinResolvedTicks);
        int floorCap = Math.Min(baseTicks, minTicks);

        int resolved = (int)MathF.Round(baseTicks / mult);
        return Math.Max(floorCap, resolved);
    }

    public static int ResolveChargeTicks(
        Player? player,
        int baseTicks,
        int sourceItemType,
        bool isRmb = false,
        int minTicksOverride = -1)
    {
        BowWeaponProfile? profile = BowWeaponProfile.For(sourceItemType);
        Item? item = player != null && player.active && player.HeldItem.type == sourceItemType
            ? player.HeldItem
            : null;
        return ResolveChargeTicks(player, baseTicks, profile, item, isRmb, minTicksOverride);
    }
}
