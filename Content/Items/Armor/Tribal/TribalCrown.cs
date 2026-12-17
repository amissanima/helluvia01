using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Tribal;

[AutoloadEquip(EquipType.Head)]
public sealed class TribalCrown : CustomArmor<TribalArmorProfile>
{
    public override TribalArmorProfile Profile => TribalArmorProfile.Crown;
}
