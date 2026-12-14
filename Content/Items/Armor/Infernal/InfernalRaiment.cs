using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Infernal;

[AutoloadEquip(EquipType.Body)]
public sealed class InfernalRaiment : CustomArmor<InfernalArmorProfile>
{
    public override InfernalArmorProfile Profile => InfernalArmorProfile.Raiment;
}
