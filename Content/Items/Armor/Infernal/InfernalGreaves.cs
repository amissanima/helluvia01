using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Infernal;

[AutoloadEquip(EquipType.Legs)]
public sealed class InfernalGreaves : CustomArmor<InfernalArmorProfile>
{
    public override InfernalArmorProfile Profile => InfernalArmorProfile.Greaves;
}
