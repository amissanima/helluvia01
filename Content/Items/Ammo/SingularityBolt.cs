#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

/// <summary>
/// Эндгейм-болт сингулярности (Post-Moon Lord) для под-класса арбалетов.
/// </summary>
public sealed class SingularityBolt : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/SingularityBolt";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/SingularityBolt_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(30, 96),
        WorldScale = 0.44f,
        Damage = 28,
        Knockback = 5.5f,
        ShootSpeed = 5.0f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(silver: 4),
        DamageType = DamageClass.Ranged,
        GlowTint = new Color(255, 112, 42),
        ExclusiveAmmoType = false,
        SharedAmmoResolver = static () => CrossbowBoltAmmo.AmmoId,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 62, 68),
            DarkColor: new Color(14, 2, 8),
            HighlightColor: new Color(255, 232, 162),
            AuraColor: new Color(224, 24, 52),
            OutlineColor: new Color(6, 1, 4),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.48f,
            EmberCount: 14,
            ShowDivider: true,
            DividerWidth: 380f,
            ShowRuneWatermark: true,
            ShowCornerFlares: true,
            Entries: new[]
            {
                TooltipEntry.Ability("Event-Horizon Bolt", new Color(255, 206, 108)),
                TooltipEntry.Bullet("End-game crossbow bolt ignoring [c/FFF2A8:25 defense], piercing up to [c/FF6878:3 foes] with zero gravity."),
                TooltipEntry.Bullet("Triggers a localized [c/FF8C42:singularity micro-collapse] on every impact.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<SingularityBoltProjectile>();

    public override void AddRecipes()
    {
        CreateRecipe(100)
            .AddIngredient<IronBolt>(100)
            .AddIngredient(ItemID.LunarBar, 1)
            .AddIngredient(ItemID.FragmentSolar, 1)
            .AddIngredient(ItemID.FragmentVortex, 1)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
