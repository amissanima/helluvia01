using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor;

[AutoloadEquip(EquipType.Head)]
public sealed class FawnBonnet : CustomArmor<FawnBonnetProfile>
{
    public override FawnBonnetProfile Profile => FawnBonnetProfile.Default;
}
