using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Tribal;

[AutoloadEquip(EquipType.Legs)]
public sealed class TribalGreaves : CustomArmor<TribalArmorProfile>
{
    public override TribalArmorProfile Profile => TribalArmorProfile.Greaves;
}
