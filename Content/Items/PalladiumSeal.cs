using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

public sealed class PalladiumSeal : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 2);
        Item.scale = 0.5f;
    }

    public override void AddRecipes()
    {
        RegisterSealRecipe(ItemID.PalladiumBar);
        RegisterSealRecipe(ItemID.CobaltBar);
    }

    private void RegisterSealRecipe(int metalBar) => CreateRecipe()
        .AddIngredient(metalBar, 8)
        .AddIngredient(ItemID.Obsidian, 6)
        .AddIngredient(ItemID.SoulofNight, 4)
        .AddTile(TileID.MythrilAnvil)
        .Register();
}
