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
/// Особые тёмные стрелы для Pre-Hardmode оккультного лука Umbral Eclipse (эксклюзивный ammo-класс).
/// </summary>
public sealed class UmbralArrow : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/UmbralArrow";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/UmbralArrow_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= BuildProfile();

    protected override int DefaultProjectileType => ModContent.ProjectileType<UmbralEclipseComet>();

    private static AmmoItemProfile BuildProfile() => new()
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(36, 88),
        WorldScale = 0.44f,
        Damage = 9,
        Knockback = 2.5f,
        ShootSpeed = 6.2f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(copper: 65),
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        GlowTint = new Color(224, 22, 52),
        ExclusiveAmmoType = true,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(216, 26, 58),
            DarkColor: new Color(10, 12, 30),
            HighlightColor: new Color(255, 168, 184),
            AuraColor: new Color(28, 42, 112),
            OutlineColor: new Color(4, 2, 8),
            WaveSpeed: 4.2f,
            BobAmplitude: 0.45f,
            EmberCount: 8,
            ShowDivider: true,
            DividerWidth: 340f,
            ShowRuneWatermark: false,
            ShowCornerFlares: true,
            Entries: new[]
            {
                TooltipEntry.Ability("Umbral Core", new Color(248, 62, 92)),
                TooltipEntry.Bullet("Exclusive dark-plasma ammunition for [c/FF4A6E:Umbral Eclipse]."),
                TooltipEntry.Bullet("Ignites into an accelerating 3D umbral comet that detonates in a [c/8AA8FF:150px] dark blast."),
                TooltipEntry.Quote("«Forged in shadow so thick that even fire bleeds blue.»")
            }
        )
    };

    public override void AddRecipes()
    {
        CreateRecipe(150)
            .AddIngredient(ItemID.WoodenArrow, 150)
            .AddIngredient(ItemID.Obsidian, 2)
            .AddIngredient(ItemID.ShadowScale, 1)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe(150)
            .AddIngredient(ItemID.WoodenArrow, 150)
            .AddIngredient(ItemID.Obsidian, 2)
            .AddIngredient(ItemID.TissueSample, 1)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
