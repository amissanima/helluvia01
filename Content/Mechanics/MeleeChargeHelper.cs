#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Единый расчёт скорости зарядки для всех заряжаемых melee-оружий.
/// Правило мода: +100% к скорости атаки игрока даёт ровно +20% к скорости зарядки удара.
/// </summary>
public static class MeleeChargeHelper
{
    public const float AttackSpeedToChargeRatio = 0.20f;

    /// <summary>
    /// Возвращает множитель скорости зарядки (1.0 при базовой скорости, 1.2 при +100% attack speed).
    /// </summary>
    public static float GetChargeSpeedMultiplier(Player player, DamageClass? damageClass = null)
    {
        float atkSpeed = player.GetTotalAttackSpeed(damageClass ?? DamageClass.Melee);
        float bonus = (atkSpeed - 1f) * AttackSpeedToChargeRatio;
        return Math.Clamp(1f + bonus, 0.55f, 3.0f);
    }

    /// <summary>
    /// Возвращает длительность зарядки в тиках с учётом скорости атаки игрока.
    /// </summary>
    public static int GetScaledChargeTicks(Player player, int baseTicks, DamageClass? damageClass = null)
    {
        float mult = GetChargeSpeedMultiplier(player, damageClass);
        return Math.Max(4, (int)MathF.Round(baseTicks / mult));
    }
}
