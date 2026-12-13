using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

public sealed class FamiliarFishTreat : ModItem
{
    public override string Texture => Mod.Name + "/Content/Pets/Familiar/Inventory/FamiliarFishTreat";
    public override void SetDefaults()
    {
        Item.width=24;Item.height=24;Item.maxStack=9999;Item.consumable=true;
        Item.rare=ItemRarityID.White;Item.value=Item.sellPrice(copper:10);
    }
    public override void AddRecipes()=>CreateRecipe(3).AddIngredient(ItemID.CookedFish).AddTile(TileID.CookingPots).Register();
}
public sealed class FamiliarMeatTreat : ModItem
{
    public override string Texture => Mod.Name + "/Content/Pets/Familiar/Inventory/FamiliarMeatTreat";
    public override void SetDefaults()
    {
        Item.width=24;Item.height=24;Item.maxStack=9999;Item.consumable=true;
        Item.rare=ItemRarityID.White;Item.value=Item.sellPrice(copper:10);
    }
    public override void AddRecipes()=>CreateRecipe(3).AddIngredient(ItemID.Bacon).AddTile(TileID.CookingPots).Register();
}
