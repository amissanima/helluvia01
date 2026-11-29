using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Items;

public class qwe : CustomMeleeWeapon
{
    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Damage = 50,
        Knockback = 6,
        UseTicks = 20,
        AutoReuse = true,
        Rarity = ItemRarityID.Blue,
        Value = Terraria.Item.buyPrice(silver: 1),
        Grip = new Vector2(4, 36),
        TipAngle = -MathHelper.PiOver4,
        Length = 45,
        SwingSound = SoundID.Item1
    };

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.DirtBlock, 10)
        .AddTile(TileID.WorkBenches).Register();
}
