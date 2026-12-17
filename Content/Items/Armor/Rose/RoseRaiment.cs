using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Rose;

[AutoloadEquip(EquipType.Body)]
public sealed class RoseRaiment : CustomArmor<RoseArmorProfile>
{
    public override RoseArmorProfile Profile => RoseArmorProfile.Raiment;
}
