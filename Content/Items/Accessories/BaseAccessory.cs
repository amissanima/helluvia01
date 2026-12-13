#nullable enable
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories;

/// <summary>Ordinary accessory contract; intentionally unrelated to IChallengeAccessory.</summary>
public abstract class BaseAccessory : ModItem, ICustomTooltipItem
{
    public abstract AccessoryProfile Profile { get; }
    public new abstract TooltipProfile? Tooltip { get; }

    public override void SetDefaults() => Item.accessory = true;
    public override void UpdateAccessory(Player player, bool hideVisual) =>
        player.GetModPlayer<AccessoryPlayer>().Equip(Profile, !hideVisual);
    public override void UpdateVanity(Player player) =>
        player.GetModPlayer<AccessoryPlayer>().Show(Profile);
}
