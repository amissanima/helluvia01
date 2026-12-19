#nullable enable
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

public sealed class BlackAperture : CustomWeapon<WeaponFireProfile>
{
    public override string Texture => "helluvia01/Content/Items/BlackAperture";

    private static WeaponFireProfile? settings;
    public override WeaponFireProfile Profile => settings ??= new()
    {
        Identity = nameof(BlackAperture),
        ItemSize = new Point(42, 42),
        Damage = 180,
        DamageType = DamageClass.Melee,
        Knockback = 5f,
        UseTicks = 24,
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 20),
        ProjectileType = ModContent.ProjectileType<BlackApertureLance>(),
        PelletSpeed = 18f,
        AutoReuse = true
    };

    private static WeaponFireProfile? riftSettings;
    private WeaponFireProfile RiftProfile => riftSettings ??= Profile with
    {
        UseTicks = 62,
        ProjectileType = ModContent.ProjectileType<BlackApertureRift>(),
        PelletSpeed = 1f,
        AutoReuse = false
    };

    private WeaponFireProfile ActiveProfile(Player player) => player.altFunctionUse == 2 ? RiftProfile : Profile;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noUseGraphic = true;
        Item.noMelee = true;
        Item.shoot = Profile.ProjectileType;
        Item.shootSpeed = Profile.PelletSpeed;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? CanAutoReuseItem(Player player) => ActiveProfile(player).AutoReuse;

    public override float UseTimeMultiplier(Player player) => UseAnimationMultiplier(player);

    public override float UseAnimationMultiplier(Player player) =>
        ActiveProfile(player).UseTicks.GetValueOrDefault(24) / (float)Profile.UseTicks.GetValueOrDefault(24);

    public override bool CanUseItem(Player player) => player.ownedProjectileCounts[RiftProfile.ProjectileType] == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI == Main.myPlayer)
        {
            WeaponFireProfile mode = ActiveProfile(player);
            Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(source, player.Center, aim * mode.PelletSpeed,
                mode.ProjectileType, damage, knockback, player.whoAmI);
        }
        return false;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.LunarBar, 10)
        .AddIngredient(ItemID.FragmentVortex, 12).AddTile(TileID.LunarCraftingStation).Register();
}
