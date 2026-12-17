using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;

namespace helluvia01.Content.Items.Armor.Undertaker;

[AutoloadEquip(EquipType.Body)]
public sealed class UndertakerRaiment : CustomArmor<UndertakerArmorProfile>, IHasMensCoat
{
    public override UndertakerArmorProfile Profile => UndertakerArmorProfile.Raiment;
    public MensCoatVisualProfile CoatVisual => UndertakerArmorProfile.Coat;
}
