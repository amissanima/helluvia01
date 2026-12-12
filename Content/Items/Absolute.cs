using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using ParticleStyle = helluvia01.Content.Mechanics.ParticleStyle;

namespace helluvia01.Content.Items;

public sealed class Absolute : CustomMeleeWeapon
{
    protected override int SwingType => ModContent.ProjectileType<AbsoluteSwing>();
    private const string Slash = AbsoluteArt.Root + "Slash/";
    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AbsoluteArt.Root + "Sword/Item", ItemSize = new(46, 66),
        Damage = 195, Crit = 9, Knockback = 6, UseTicks = 49, AutoReuse = true,
        Value = Terraria.Item.sellPrice(gold: 25), Rarity = ItemRarityID.Red,
        Length = 105, Scale = 1.05f, ComboWindowTicks = 52,
        Arcs = new BladeArc[] {
            new(Slash + "swing_04_fade", new(166,120), new(154,411), 407, .125f, 1.07f, .13f, AbsoluteArt.Lilac, Emission: true),
            new(Slash + "swing_03_peak", new(242,120), new(230,411), 407, .078f, 1.035f, .25f, AbsoluteArt.Gold, Emission: true),
            new(Slash + "swing_02_extend", new(166,120), new(154,411), 407, .039f, .98f, .36f, AbsoluteArt.Ivory, Emission: true),
            new(Slash + "swing_01_start", new(242,120), new(230,411), 407, 0, 1f, .54f, Color.White, Emission: true) },
        SwingDust = new(DustID.GoldFlame, DustID.WhiteTorch, CountPerTick: 2, Scale: .65f,
            MinBladeRatio: .63f, MaxBladeRatio: .99f, TangentialSpeed: 1.55f, SecondaryNoGravity: true),
        LaunchEffect = new(FlashTexture: AbsoluteArt.Root + "Throne/Effects/CrossFlash",
            FlashOpacity: .58f, FlashScale: .57f, FlashDuration: 12, FlashColor: AbsoluteArt.Gold,
            FlashDarkColor: AbsoluteArt.Lilac, FlashCoreColor: Color.White, DustType: DustID.GoldFlame,
            DustCount: 6, DustSpeed: 3.4f, DustScale: .75f, TipSparkScale: .46f, TipSparkOpacity: .52f),
        Combo = new MeleeStroke[] {
            new(.2f, 1.65f, -1.55f, -.9f, WindupEnd: .29f, CutEnd: .66f,
                TipTrail: new TrailSettings {
                    TexturePath = "helluvia01/Content/Particles/ShotgunTrailGradient",
                    MaxLength = 165f,
                    RadiusAt = static (t, _) => (2f + 16f * MathF.Sin(t * MathHelper.Pi)) * (1 - t),
                    ColorAt = static (t, _) => Color.Lerp(new Color(255, 217, 146, 211), new Color(213, 123, 46, 0), t)
                }),
            new(-.9f, 0, 0, 0, WindupEnd: .30f, CutEnd: .56f, ActionTime: .49f),
            new(0, 2f, -2.1f, -1.8f, WindupEnd: .36f, CutEnd: .70f, ActionTime: .53f) },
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
