using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Undertaker;

[AutoloadEquip(EquipType.Legs)]
public sealed class UndertakerGreaves : CustomArmor<UndertakerArmorProfile>
{
    public override UndertakerArmorProfile Profile => UndertakerArmorProfile.Greaves;
}
