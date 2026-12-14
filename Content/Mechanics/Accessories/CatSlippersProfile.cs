using Microsoft.Xna.Framework;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed record CatSlippersProfile : WardrobeAccessoryProfile
{
    public static readonly CatSlippersProfile Default = new();
    public override string EquipTextureSuffix => "_Shoes";
    private CatSlippersProfile() {  }
}
