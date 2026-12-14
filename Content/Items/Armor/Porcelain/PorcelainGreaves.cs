using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Porcelain;

[AutoloadEquip(EquipType.Legs)]
public sealed class PorcelainGreaves : CustomArmor<PorcelainArmorProfile>
{
    public override PorcelainArmorProfile Profile => PorcelainArmorProfile.Greaves;
}
