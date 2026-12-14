using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Polar;

[AutoloadEquip(EquipType.Legs)]
public sealed class PolarGreaves : CustomArmor<PolarArmorProfile>
{
    public override PolarArmorProfile Profile => PolarArmorProfile.Greaves;
}
