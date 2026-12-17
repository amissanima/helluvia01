using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Items.Accessories.Wardrobe;

[AutoloadEquip(EquipType.Back)]
public sealed class MoonveilCloak : BaseWardrobeAccessory<MoonveilCloakProfile>
{
    public override MoonveilCloakProfile WardrobeProfile => MoonveilCloakProfile.Default;
}
