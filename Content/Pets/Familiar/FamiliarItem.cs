using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

public sealed class FamiliarItem : BasePetItem<FamiliarPet,FamiliarBuff>
{
    protected override PetProfile Profile => FamiliarSkins.Munchkin.Profile;
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Silk,5)
        .AddIngredient(ItemID.Bass,2).AddIngredient(ItemID.GoldCoin,1).AddTile(TileID.WorkBenches).Register();
}
public sealed class FamiliarBuff : BasePetBuff<FamiliarPet>
{
    protected override PetProfile Profile => FamiliarSkins.Munchkin.Profile;
}
