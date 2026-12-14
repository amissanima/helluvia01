using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Cathedral;

[AutoloadEquip(EquipType.Head)]
public sealed class CathedralCrown : CustomArmor<CathedralArmorProfile>
{
    public override CathedralArmorProfile Profile => CathedralArmorProfile.Crown;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        if (Item.headSlot < 0) return;
        ArmorIDs.Head.Sets.DrawFullHair[Item.headSlot] = true;
    }
}
