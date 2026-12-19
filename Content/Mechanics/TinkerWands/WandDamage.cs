using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.TinkerWands;
public sealed class WandDamage : DamageClass
{
    public override StatInheritanceData GetModifierInheritance(DamageClass damageClass)
    {
        if (damageClass == Generic)
            return StatInheritanceData.Full;
        return damageClass == Magic
            ? new StatInheritanceData(damageInheritance: .6f, critChanceInheritance: .6f)
            : StatInheritanceData.None;
    }

    public override bool GetEffectInheritance(DamageClass damageClass) => false;
    public override bool UseStandardCritCalcs => false;
}