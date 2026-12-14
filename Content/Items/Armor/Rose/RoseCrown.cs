using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Rose;

[AutoloadEquip(EquipType.Head)]
public sealed class RoseCrown : CustomArmor<RoseArmorProfile>
{
    public override RoseArmorProfile Profile => RoseArmorProfile.Crown;
}
