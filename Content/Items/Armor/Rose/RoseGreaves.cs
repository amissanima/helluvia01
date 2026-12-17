using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Rose;

[AutoloadEquip(EquipType.Legs)]
public sealed class RoseGreaves : CustomArmor<RoseArmorProfile>
{
    public override RoseArmorProfile Profile => RoseArmorProfile.Greaves;
}
