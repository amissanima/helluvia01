using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Porcelain;

[AutoloadEquip(EquipType.Body)]
public sealed class PorcelainRaiment : CustomArmor<PorcelainArmorProfile>
{
    public override PorcelainArmorProfile Profile => PorcelainArmorProfile.Raiment;
}
