#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

public sealed class FrostburnBolt : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/FrostburnBolt";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/FrostburnBolt_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(24, 88),
        WorldScale = 0.42f,
        Damage = 13,
        Knockback = 3.5f,
        ShootSpeed = 2.8f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Blue,
        Value = Item.sellPrice(copper: 22),
        DamageType = DamageClass.Ranged,
        GlowTint = new Color(96, 222, 255),
        ExclusiveAmmoType = false,
        SharedAmmoResolver = static () => CrossbowBoltAmmo.AmmoId,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(108, 224, 255),
            DarkColor: new Color(8, 20, 34),
            HighlightColor: new Color(235, 252, 255),
            AuraColor: new Color(46, 152, 232),
            OutlineColor: new Color(4, 10, 20),
            WaveSpeed: 4.0f,
            BobAmplitude: 0.40f,
            EmberCount: 8,
            ShowDivider: true,
            DividerWidth: 330f,
            Entries: new[]
            {
                TooltipEntry.Ability("Rime-Piercer Bolt", new Color(138, 236, 255)),
                TooltipEntry.Bullet("Crossbow ammunition that inflicts [c/8CEAFF:Frostburn] and shatters into freezing splinters on impact.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<FrostburnBoltProjectile>();

    public override void AddRecipes()
    {
        CreateRecipe(25)
            .AddIngredient<IronBolt>(25)
            .AddIngredient(ItemID.IceTorch, 1)
            .Register();
    }
}
