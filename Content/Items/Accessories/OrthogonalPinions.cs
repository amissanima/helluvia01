#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Accessories;

[AutoloadEquip(EquipType.Wings)]
public sealed class OrthogonalPinions : BaseAccessory
{
    public override AccessoryProfile Profile => OrthogonalPinionsProfile.Default;

    public override TooltipProfile Tooltip { get; } = new(
        PrimaryColor: new Color(72, 224, 255),
        DarkColor: new Color(10, 16, 30),
        HighlightColor: new Color(246, 253, 255),
        AuraColor: new Color(255, 212, 108),
        OutlineColor: new Color(8, 12, 22),
        WaveSpeed: 3.4f,
        BobAmplitude: 0.45f,
        EmberCount: 8,
        ShowDivider: true,
        DividerWidth: 400f,
        ShowRuneWatermark: true,
        ShowCornerFlares: true,
        Entries: new TooltipEntry[]
        {
            TooltipEntry.Ability("Cardinal Absolute Flight", new Color(72, 224, 255)),
            TooltipEntry.Bullet("Grants [c/FFE082:extreme] horizontal and vertical flight speed with [c/A6F4FF:zero friction] and instant acceleration."),
            TooltipEntry.Bullet("Releasing all directional keys locks you in a [c/F6FDFF:dead-stop midair hover]."),
            TooltipEntry.Bullet("Pressing a perpendicular direction snaps cleanly [c/FFE082:90°] without losing momentum."),

            TooltipEntry.Ability("Axiom of the Right Angle", new Color(255, 118, 118)),
            TooltipEntry.Bullet("[c/FF5A6E:Diagonal movement is completely sealed:] you may only travel Left/Right or Up/Down."),
            TooltipEntry.Bullet($"Flight reserve: {OrthogonalPinionsProfile.Default.Flight.FlyTimeTicks / 60f:0.0}s (refills instantly on landing; infinite with Soaring Insignia)."),

            TooltipEntry.Quote(
                "«Curves are for mortals who bargain with inertia.",
                "True velocity knows only the four cardinal laws.»")
        });

    public override void SetStaticDefaults()
    {
        var cfg = OrthogonalPinionsProfile.Default.Flight;
        ArmorIDs.Wing.Sets.Stats[Item.wingSlot] = new WingStats(
            flyTime: cfg.FlyTimeTicks,
            flySpeedOverride: cfg.HorizontalSpeed,
            accelerationMultiplier: 10f,
            hasHoldDownHoverFeatures: false);
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 32;
        Item.height = 32;
        Item.rare = ItemRarityID.Purple;
        Item.value = Item.sellPrice(gold: 25);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        base.UpdateAccessory(player, hideVisual);
        player.noFallDmg = true;
    }

    public override void VerticalWingSpeeds(
        Player player,
        ref float ascentWhenFalling,
        ref float ascentWhenRising,
        ref float maxCanAscendMultiplier,
        ref float maxAscentMultiplier,
        ref float constantAscend)
    {
        // Физикой вертикального и горизонтального полёта полностью управляет OrthogonalPinionsPlayer,
        // чтобы исключить любые ванильные примеси инерции и диагонального дрейфа.
        ascentWhenFalling = 0f;
        ascentWhenRising = 0f;
        maxCanAscendMultiplier = 0f;
        maxAscentMultiplier = 0f;
        constantAscend = 0f;
    }

    public override void HorizontalWingSpeeds(Player player, ref float speed, ref float acceleration)
    {
        speed = OrthogonalPinionsProfile.Default.Flight.HorizontalSpeed;
        acceleration = 0f;
    }

    public override bool WingUpdate(Player player, bool inUse)
    {
        // Кадры крыльев синхронизируются в OrthogonalPinionsPlayer.PostUpdate().
        return true;
    }

    public override void PostDrawInInventory(
        SpriteBatch sb,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        var vis = OrthogonalPinionsProfile.Default.Visual;
        float pulse = 0.84f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f);
        var bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(
            bloom, position, null,
            EffectDrawing.Emission(vis.PrimaryColor, vis.BloomIntensity * pulse),
            0f, bloom.Size() * 0.5f,
            38f * scale / bloom.Width,
            SpriteEffects.None, 0);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 10)
            .AddIngredient(ItemID.FragmentVortex, 12)
            .AddIngredient(ItemID.SoulofFlight, 20)
            .AddIngredient(ItemID.Cog, 30)
            .AddTile(TileID.LunarCraftingStation)
            .Register();
    }
}
