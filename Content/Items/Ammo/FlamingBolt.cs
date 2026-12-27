#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

public sealed class FlamingBolt : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/FlamingBolt";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/FlamingBolt_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(22, 88),
        WorldScale = 0.42f,
        Damage = 12,
        Knockback = 3.4f,
        ShootSpeed = 2.4f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Blue,
        Value = Item.sellPrice(copper: 18),
        DamageType = DamageClass.Ranged,
        GlowTint = new Color(255, 104, 24),
        ExclusiveAmmoType = false,
        SharedAmmoResolver = static () => CrossbowBoltAmmo.AmmoId,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 112, 34),
            DarkColor: new Color(26, 8, 4),
            HighlightColor: new Color(255, 224, 146),
            AuraColor: new Color(214, 48, 16),
            OutlineColor: new Color(10, 4, 2),
            WaveSpeed: 4.2f,
            BobAmplitude: 0.40f,
            EmberCount: 8,
            ShowDivider: true,
            DividerWidth: 330f,
            Entries: new[]
            {
                TooltipEntry.Ability("Incendiary Bolt", new Color(255, 148, 62)),
                TooltipEntry.Bullet("Crossbow ammunition that sets targets [c/FF8C42:On Fire!] and pops in a small ember burst on impact.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<FlamingBoltProjectile>();

    public override void AddRecipes()
    {
        CreateRecipe(25)
            .AddIngredient<IronBolt>(25)
            .AddIngredient(ItemID.Torch, 1)
            .Register();
    }
}
