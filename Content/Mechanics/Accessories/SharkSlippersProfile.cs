using Microsoft.Xna.Framework;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed record SharkSlippersProfile : WardrobeAccessoryProfile
{
    public static readonly SharkSlippersProfile Default = new();
    public override string EquipTextureSuffix => "_Shoes";
    private SharkSlippersProfile() {  }
}
