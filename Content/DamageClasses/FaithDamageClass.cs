#nullable enable
using System;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.DamageClasses;

/// <summary>
/// Класс святого урона (FaithDamage).
/// Не наследует сырой Generic/Summon напрямую — вместо этого FaithDamagePlayer берёт ЛУЧШИЙ показатель
/// урона игрока среди Melee, Ranged и Magic (строго игнорируя Summon!) и умножает сухой урон
/// на (1 + 0.08 * уровень Праведности, начиная с 1: Devout +8%, Consecrated +16%, Sanctified +24%, Exalted +32%).
/// </summary>
public sealed class FaithDamageClass : DamageClass
{
    public override LocalizedText DisplayName =>
        Language.GetOrRegister("Mods.helluvia01.DamageClasses.FaithDamageClass.DisplayName", () => "faith damage");

    public override StatInheritanceData GetModifierInheritance(DamageClass damageClass)
    {
        if (damageClass == this)
            return StatInheritanceData.Full;

        return StatInheritanceData.None;
    }

    public override bool GetEffectInheritance(DamageClass damageClass) => false;
    public override bool UseStandardCritCalcs => true;
}

public sealed class FaithDamagePlayer : ModPlayer
{
    public const float DamageBonusPerRighteousLevel = 0.08f;

    public static int GetPositiveRighteousnessLevel(Player player)
    {
        if (!player.TryGetModPlayer(out RighteousnessPlayer rp))
            return 0;

        return rp.Phase > AlignmentPhase.Unmarked ? (int)rp.Phase : 0;
    }

    /// <summary>
    /// Возвращает лучший модификатор урона игрока среди Melee, Ranged и Magic (исключая Summon!).
    /// </summary>
    public static StatModifier GetBestNonSummonDamageModifier(Player player, float sampleBaseDamage, out string sourceLabel)
    {
        float probe = MathF.Max(1f, sampleBaseDamage);
        StatModifier melee = player.GetTotalDamage(DamageClass.Melee);
        StatModifier ranged = player.GetTotalDamage(DamageClass.Ranged);
        StatModifier magic = player.GetTotalDamage(DamageClass.Magic);

        float vMelee = melee.ApplyTo(probe);
        float vRanged = ranged.ApplyTo(probe);
        float vMagic = magic.ApplyTo(probe);

        StatModifier best = melee;
        float bestVal = vMelee;
        sourceLabel = "Melee";

        if (vRanged > bestVal)
        {
            best = ranged;
            bestVal = vRanged;
            sourceLabel = "Ranged";
        }

        if (vMagic > bestVal)
        {
            best = magic;
            sourceLabel = "Magic";
        }

        return best;
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        if (!item.DamageType.CountsAsClass<FaithDamageClass>())
            return;

        StatModifier bestClassMod = GetBestNonSummonDamageModifier(Player, item.damage, out _);
        damage = damage.CombineWith(bestClassMod);

        int level = GetPositiveRighteousnessLevel(Player);
        if (level > 0)
            damage *= (1f + DamageBonusPerRighteousLevel * level);
    }
}
