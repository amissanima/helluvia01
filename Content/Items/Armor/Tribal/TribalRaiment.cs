using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Tribal;

[AutoloadEquip(EquipType.Body)]
public sealed class TribalRaiment : CustomArmor<TribalArmorProfile>
{
    public override TribalArmorProfile Profile => TribalArmorProfile.Raiment;
}
