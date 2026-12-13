using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Seal;

public sealed class SealPet : BaseCompanionPet
{
    public override PetProfile Profile => SealProfile.Instance;
    public override int BuffType => ModContent.BuffType<SealBuff>();
}
public sealed class SealBuff : BasePetBuff<SealPet>
{
    protected override PetProfile Profile => SealProfile.Instance;
}
public sealed class SealItem : BasePetItem<SealPet,SealBuff>
{
    protected override PetProfile Profile => SealProfile.Instance;
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Bass, 3).Register();
}

