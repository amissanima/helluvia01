using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Seraph;

[AutoloadEquip(EquipType.Legs)]
public sealed class SeraphGreaves : CustomArmor<SeraphArmorProfile>
{
    public override SeraphArmorProfile Profile => SeraphArmorProfile.Greaves;
}
