#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

public sealed class IronBolt : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/IronBolt";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        ItemSize = new Point(16, 88),
        WorldScale = 0.42f,
        Damage = 10,
        Knockback = 3.2f,
        ShootSpeed = 2.0f,
        MaxStack = 9999,
        Rarity = ItemRarityID.White,
        Value = Item.sellPrice(copper: 12),
        DamageType = DamageClass.Ranged,
        ExclusiveAmmoType = false,
        SharedAmmoResolver = static () => CrossbowBoltAmmo.AmmoId,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(185, 198, 214),
            DarkColor: new Color(18, 22, 28),
            HighlightColor: Color.White,
            AuraColor: new Color(115, 130, 148),
            OutlineColor: new Color(8, 10, 14),
            WaveSpeed: 3.2f,
            BobAmplitude: 0.35f,
            EmberCount: 4,
            ShowDivider: true,
            DividerWidth: 320f,
            Entries: new[]
            {
                TooltipEntry.Ability("Heavy Bodkin Bolt", new Color(208, 218, 232)),
                TooltipEntry.Bullet("Standard forged steel ammunition for [c/D4E4FF:Crossbows & Arbalests]."),
                TooltipEntry.Bullet("Ignores [c/FFF2A8:5 enemy defense] on impact.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<IronBoltProjectile>();

    public override void AddRecipes()
    {
        CreateRecipe(50)
            .AddRecipeGroup(RecipeGroupID.IronBar, 1)
            .AddRecipeGroup(RecipeGroupID.Wood, 10)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
