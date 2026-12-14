using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Cathedral;

[AutoloadEquip(EquipType.Body)]
public sealed class CathedralRaiment : CustomArmor<CathedralArmorProfile>
{
    public override CathedralArmorProfile Profile => CathedralArmorProfile.Raiment;
}
