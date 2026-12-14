using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Seraph;

[AutoloadEquip(EquipType.Head)]
public sealed class SeraphCrown : CustomArmor<SeraphArmorProfile>
{
    public override SeraphArmorProfile Profile => SeraphArmorProfile.Crown;
}
