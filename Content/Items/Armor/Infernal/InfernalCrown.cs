using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Infernal;

[AutoloadEquip(EquipType.Head)]
public sealed class InfernalCrown : CustomArmor<InfernalArmorProfile>
{
    public override InfernalArmorProfile Profile => InfernalArmorProfile.Crown;
}
