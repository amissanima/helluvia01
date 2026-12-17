using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Cathedral;

[AutoloadEquip(EquipType.Legs)]
public sealed class CathedralGreaves : CustomArmor<CathedralArmorProfile>
{
    public override CathedralArmorProfile Profile => CathedralArmorProfile.Greaves;
}
