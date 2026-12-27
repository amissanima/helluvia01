#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles.Weapons;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

public sealed class JestersBolt : CustomAmmoItem
{
    public const string AssetPath = "helluvia01/Content/Assets/Items/Ammo/JestersBolt";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Items/Ammo/JestersBolt_Glow";

    private static AmmoItemProfile? _profile;
    public override AmmoItemProfile Profile => _profile ??= new AmmoItemProfile
    {
        Texture = AssetPath,
        GlowTexture = GlowAssetPath,
        ItemSize = new Point(38, 88),
        WorldScale = 0.42f,
        Damage = 15,
        Knockback = 4.2f,
        ShootSpeed = 3.6f,
        MaxStack = 9999,
        Rarity = ItemRarityID.Blue,
        Value = Item.sellPrice(copper: 45),
        DamageType = DamageClass.Ranged,
        GlowTint = new Color(255, 224, 118),
        ExclusiveAmmoType = false,
        SharedAmmoResolver = static () => CrossbowBoltAmmo.AmmoId,
        Tooltip = new TooltipProfile(
            PrimaryColor: new Color(255, 224, 120),
            DarkColor: new Color(24, 18, 8),
            HighlightColor: Color.White,
            AuraColor: new Color(228, 174, 58),
            OutlineColor: new Color(12, 8, 2),
            WaveSpeed: 4.6f,
            BobAmplitude: 0.42f,
            EmberCount: 10,
            ShowDivider: true,
            DividerWidth: 340f,
            Entries: new[]
            {
                TooltipEntry.Ability("Starlight Bolt", new Color(255, 232, 148)),
                TooltipEntry.Bullet("Weightless crossbow bolt unaffected by gravity that [c/FFF2A8:pierces infinitely] in a streak of starlight.")
            }
        )
    };

    protected override int DefaultProjectileType => ModContent.ProjectileType<JestersBoltProjectile>();

    public override void AddRecipes()
    {
        CreateRecipe(20)
            .AddIngredient<IronBolt>(20)
            .AddIngredient(ItemID.FallenStar, 1)
            .Register();
    }
}
