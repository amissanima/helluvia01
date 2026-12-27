#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

/// <summary>
/// Особые стрелы бездны для лука Abyssal Nadir (эксклюзивный ammo-класс).
/// </summary>
public sealed class NadirRiftArrow : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/NadirRiftArrow";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/NadirRiftArrow_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= BuildProfile();

    protected override int DefaultProjectileType => ModContent.ProjectileType<AbyssalNadirDepthLance>();

    private static AmmoItemProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(36, 88),
        WorldScale = 0.44f,
        Damage = 20,
        Knockback = 3.5f,
        ShootSpeed = 4.5f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Lime,
        Value = Item.sellPrice(silver: 2),
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        GlowTint = new Color(238, 22, 54),
        ExclusiveAmmoType = true,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(224, 24, 56),
            DarkColor: new Color(18, 4, 12),
            HighlightColor: new Color(255, 206, 214),
            AuraColor: new Color(165, 16, 44),
            OutlineColor: new Color(10, 2, 6),
            WaveSpeed: 3.4f,
            BobAmplitude: 0.40f,
            EmberCount: 6,
            ShowDivider: true,
            DividerWidth: 330f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            Entries: new[]
            {
                TooltipEntry.Ability("Abyssal Anchor", new Color(248, 72, 96)),
                TooltipEntry.Bullet("Exclusive ammunition for [c/FF6880:Abyssal Nadir] and deep-rift bows."),
                TooltipEntry.Bullet("Marks a dimensional entry vector so depth-lances dive from beyond the horizon."),
                TooltipEntry.Quote("«Carved from cold iron and quenched in something that remembers gravity as a suggestion.»")
            }
        )
    };

    public override void AddRecipes()
    {
        CreateRecipe(150)
            .AddIngredient(ItemID.WoodenArrow, 150)
            .AddIngredient(ItemID.SoulofNight, 1)
            .AddIngredient(ItemID.Ichor, 2)
            .AddTile(TileID.MythrilAnvil)
            .Register();

        CreateRecipe(150)
            .AddIngredient(ItemID.WoodenArrow, 150)
            .AddIngredient(ItemID.SoulofNight, 1)
            .AddIngredient(ItemID.CursedFlame, 2)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
