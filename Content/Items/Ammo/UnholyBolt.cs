#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

public sealed class UnholyBolt : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/UnholyBolt";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/UnholyBolt_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(20, 88),
        WorldScale = 0.42f,
        Damage = 16,
        Knockback = 4.0f,
        ShootSpeed = 3.2f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Blue,
        Value = Item.sellPrice(copper: 35),
        DamageType = DamageClass.Ranged,
        GlowTint = new Color(172, 64, 248),
        ExclusiveAmmoType = false,
        SharedAmmoResolver = static () => CrossbowBoltAmmo.AmmoId,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(178, 78, 252),
            DarkColor: new Color(16, 6, 28),
            HighlightColor: new Color(235, 206, 255),
            AuraColor: new Color(108, 32, 186),
            OutlineColor: new Color(6, 2, 12),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.40f,
            EmberCount: 8,
            ShowDivider: true,
            DividerWidth: 330f,
            Entries: new[]
            {
                TooltipEntry.Ability("Shadow-Barbed Bolt", new Color(196, 124, 255)),
                TooltipEntry.Bullet("Heavy corrupted crossbow bolt that [c/D49EFF:pierces up to 3 enemies] at high velocity.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<UnholyBoltProjectile>();

    public override void AddRecipes()
    {
        CreateRecipe(25)
            .AddIngredient<IronBolt>(25)
            .AddIngredient(ItemID.WormTooth, 1)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe(25)
            .AddIngredient<IronBolt>(25)
            .AddIngredient(ItemID.Vertebrae, 1)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
