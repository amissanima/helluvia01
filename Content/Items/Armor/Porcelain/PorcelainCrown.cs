using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Porcelain;

[AutoloadEquip(EquipType.Head)]
public sealed class PorcelainCrown : CustomArmor<PorcelainArmorProfile>
{
    public override PorcelainArmorProfile Profile => PorcelainArmorProfile.Crown;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        if (Item.headSlot < 0) return;
        ArmorIDs.Head.Sets.DrawFullHair[Item.headSlot] = true;
    }
}
