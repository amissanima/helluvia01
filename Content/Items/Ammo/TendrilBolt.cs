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
/// Специальные баллистические болты для оккультного арбалета Nethermaw:
/// при попадании в тайл прорастают гнёздами багрово-чёрных щупалец!
/// </summary>
public sealed class TendrilBolt : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/TendrilBolt";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/TendrilBolt_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(24, 92),
        WorldScale = 0.44f,
        Damage = 14,
        Knockback = 4.2f,
        ShootSpeed = 1.5f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Orange,
        Value = Item.sellPrice(copper: 65),
        DamageType = ModContent.GetInstance<OccultDamageClass>(),
        GlowTint = new Color(215, 18, 46),
        ExclusiveAmmoType = true,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(224, 24, 52),
            DarkColor: new Color(10, 2, 6),
            HighlightColor: new Color(255, 206, 198),
            AuraColor: new Color(148, 12, 30),
            OutlineColor: new Color(6, 1, 4),
            WaveSpeed: 4.2f,
            BobAmplitude: 0.42f,
            EmberCount: 10,
            ShowDivider: true,
            DividerWidth: 360f,
            Entries: new[]
            {
                TooltipEntry.Ability("Parasitic Crossbow Bolt — Exclusive to Nethermaw", new Color(245, 72, 92)),
                TooltipEntry.Bullet("Heavy eldritch spore bolt that [c/FF6878:burrows into solid tiles] to sprout writhing crimson-black tentacles.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<NethermawTendrilBoltProjectile>();

    public override void AddRecipes()
    {
        CreateRecipe(40)
            .AddIngredient<IronBolt>(40)
            .AddIngredient(ItemID.CrimtaneBar, 1)
            .AddIngredient(ItemID.TissueSample, 2)
            .AddTile(TileID.Anvils)
            .Register();

        CreateRecipe(40)
            .AddIngredient<IronBolt>(40)
            .AddIngredient(ItemID.DemoniteBar, 1)
            .AddIngredient(ItemID.ShadowScale, 2)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
