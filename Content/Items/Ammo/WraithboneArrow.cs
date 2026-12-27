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
/// Особые оккультные стрелы Wraithbone Arrow — эксклюзивные боеприпасы для готического лука Epitaph.
/// </summary>
public sealed class WraithboneArrow : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/WraithboneArrow";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/WraithboneArrow_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(20, 92),
        WorldScale = 0.44f,
        Damage = 18,
        Knockback = 4.5f,
        ShootSpeed = 2.0f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Pink,
        Value = Item.sellPrice(silver: 1, copper: 20),
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        GlowTint = new Color(242, 22, 52),
        ExclusiveAmmoType = true,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(242, 24, 54),
            DarkColor: new Color(8, 2, 6),
            HighlightColor: new Color(255, 214, 220),
            AuraColor: new Color(165, 14, 34),
            OutlineColor: new Color(4, 1, 4),
            WaveSpeed: 4.4f,
            BobAmplitude: 0.42f,
            EmberCount: 10,
            ShowDivider: true,
            DividerWidth: 375f,
            Entries: new[]
            {
                TooltipEntry.Ability("Cursed Occult Arrow — Exclusive to Epitaph", new Color(255, 86, 108)),
                TooltipEntry.Bullet("Carved from blackened bone & bloodstone; fuels [c/FF5A74:Epitaph's Shadow Clones] to unleash unavoidable black comets.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<EpitaphBlackComet>();

    public override void AddRecipes()
    {
        CreateRecipe(50)
            .AddIngredient(ItemID.WoodenArrow, 50)
            .AddIngredient(ItemID.HallowedBar, 1)
            .AddIngredient(ItemID.SoulofNight, 1)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
