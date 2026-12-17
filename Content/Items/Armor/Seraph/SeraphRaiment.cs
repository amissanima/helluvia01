using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Seraph;

[AutoloadEquip(EquipType.Body)]
public sealed class SeraphRaiment : CustomArmor<SeraphArmorProfile>
{
    public override SeraphArmorProfile Profile => SeraphArmorProfile.Raiment;
}
