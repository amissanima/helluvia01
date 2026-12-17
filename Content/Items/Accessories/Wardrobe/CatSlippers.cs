using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Items.Accessories.Wardrobe;

[AutoloadEquip(EquipType.Shoes)]
public sealed class CatSlippers : BaseWardrobeAccessory<CatSlippersProfile>
{
    public override CatSlippersProfile WardrobeProfile => CatSlippersProfile.Default;
}
