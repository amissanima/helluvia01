using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Polar;

[AutoloadEquip(EquipType.Head)]
public sealed class PolarCrown : CustomArmor<PolarArmorProfile>
{
    public override PolarArmorProfile Profile => PolarArmorProfile.Crown;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        if (Item.headSlot < 0) return;
        ArmorIDs.Head.Sets.DrawFullHair[Item.headSlot] = true;
    }
}
