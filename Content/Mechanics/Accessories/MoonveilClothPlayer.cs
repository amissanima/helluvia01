#nullable enable
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>Separate per-player state; uses the wardrobe-specific angular cloth spine.</summary>
public sealed class MoonveilClothPlayer : ModPlayer
{
    internal WardrobeCapeCloth? Cloth { get; private set; }
    public override void PostUpdate()
    {
        if (Main.dedServ) return;
        var profile = Player.GetModPlayer<AccessoryPlayer>().GetVisual<MoonveilCloakProfile>();
        if (profile == null || Player.dead || Player.invis || Player.ghost)
        { Cloth = null; return; }
        Cloth ??= new WardrobeCapeCloth();
        Cloth.Update(Player, profile.Cloth);
    }
    public override void UpdateDead() => Cloth = null;
}
