using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Polar;

[AutoloadEquip(EquipType.Body)]
public sealed class PolarRaiment : CustomArmor<PolarArmorProfile>
{
    public override PolarArmorProfile Profile => PolarArmorProfile.Raiment;
}
