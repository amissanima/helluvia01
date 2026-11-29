using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items;

public sealed class Absolute : CustomMeleeWeapon
{
    protected override int SwingType => ModContent.ProjectileType<AbsoluteSwing>();
    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AbsoluteArt.Root + "Sword/Item", ItemSize = new(46, 66),
        Damage = 195, Crit = 9, Knockback = 6, UseTicks = 49, AutoReuse = true,
        Value = Terraria.Item.sellPrice(gold: 25), Rarity = ItemRarityID.Red,
        Length = 105, Scale = 1.05f, ComboWindowTicks = 52,
        Combo = new MeleeStroke[] {
            new(.2f, 1.65f, -1.55f, -.9f, WindupEnd: .29f, CutEnd: .66f,
                Arcs: new BladeArc[] {
                    new(AbsoluteArt.Root + "Slash/Exclusive/Core", new(210,98), new(102,410),
                        Depth: 486, Lag: .012f, Radius: .98f, Opacity: .38f, Tint: AbsoluteArt.Ivory) },
                TipTrail: new TrailSettings {
                    TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
                    MaxLength = 165f,
                    RadiusAt = static (t, _) => (2f + 16f * MathF.Sin(t * MathHelper.Pi)) * (1 - t),
                    ColorAt = static (t, _) => Color.Lerp(new Color(255, 217, 146, 211), new Color(213, 123, 46, 0), t)
                }),
            new(-.9f, 0, 0, 0, WindupEnd: .30f, CutEnd: .56f, ActionTime: .49f),
            new(0, 2f, -2.1f, -1.8f, WindupEnd: .36f, CutEnd: .70f, ActionTime: .53f,
                Arcs: new BladeArc[] {
                    new(AbsoluteArt.Root + "Slash/Exclusive/Outer", new(210,98), new(102,410),
                        Depth: 486, Lag: .024f, Radius: 1.06f, Opacity: .32f, Tint: AbsoluteArt.Gold),
                    new(AbsoluteArt.Root + "Slash/Exclusive/Core", new(210,98), new(102,410),
                        Depth: 486, Radius: 1f, Opacity: .48f, Tint: AbsoluteArt.Ivory) }) },
        Alternate = new(ContactDamage: false),
        TipTrail = new TrailSettings {
            TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient", MaxLength = 125,
            RadiusAt = static (t, _) => 3.3f * (1 - t),
            ColorAt = static (t, _) => Color.Lerp(AbsoluteArt.Gold, new Color(213, 123, 46, 0), t) },
        SwingSound = SoundID.Item1, BladeLight = new(.85f,.50f,.15f),
        SheenColor = AbsoluteArt.Ivory, ChargeTexture = AbsoluteArt.Root + "Particles/Star"
    };

    public override bool CanUseItem(Player player) => base.CanUseItem(player) &&
        player.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteAfterstroke>()] == 0 &&
        player.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteThrone>()] == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse != 2)
            return base.Shoot(player, source, position, velocity, type, damage, knockback);
        if (player.whoAmI == Main.myPlayer)
        {
            player.GetModPlayer<MeleeComboPlayer>().Begin(true, Math.Max(1, player.itemAnimationMax), Profile);
            Vector2 delta = Main.MouseWorld - player.Center;
            Vector2 target = player.Center + delta.SafeNormalize(Vector2.UnitX * player.direction) * Math.Min(delta.Length(), 520f);
            target.X = Math.Clamp(target.X, 32, Main.maxTilesX * 16 - 32);
            target.Y = Math.Clamp(target.Y, 32, Main.maxTilesY * 16 - 32);
            // Keep the crown near the chosen target even when casting over an abyss.
            float groundY = (Main.maxTilesY - 1) * 16;
            for (int tileY = (int)(target.Y / 16); tileY < Main.maxTilesY - 1; tileY++)
            {
                if (!WorldGen.SolidTile((int)(target.X / 16), tileY)) continue;
                groundY = tileY * 16;
                if (groundY - target.Y < 192) target.Y = groundY;
                break;
            }
            Projectile.NewProjectile(source, target, Vector2.Zero, ModContent.ProjectileType<AbsoluteThrone>(),
                damage, knockback, player.whoAmI, groundY);
        }
        return false;
    }

    public override void HoldItem(Player player)
    {
        if (!player.ItemAnimationActive && !player.dead)
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, player.GetModPlayer<AbsolutePresence>().ArmAngle);
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Meowmere)
        .AddIngredient(ItemID.FragmentNebula, 18).AddIngredient(ItemID.LunarBar, 12)
        .AddTile(TileID.LunarCraftingStation).Register();
}
