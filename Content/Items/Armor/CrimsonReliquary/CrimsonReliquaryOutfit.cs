using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;
using helluvia01.Content.Mechanics.Equipment;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Items.Armor.CrimsonReliquary;

public sealed record CrimsonReliquaryProfile : ModArmorProfile
{
    public override string ToString() => $"Crimson Reliquary {Slot}";
    internal static CrimsonReliquaryProfile ForSlot(ArmorSlot slot) => new()
    {
        Slot = slot, Vanity = true, CraftingTile = TileID.Loom,
        ItemSize = new Point(24, 24), Value = Item.sellPrice(silver: 40)
    };
}

public abstract class CrimsonReliquaryPiece : CustomArmor<CrimsonReliquaryProfile>
{
    protected abstract int SilkCost { get; }

    public sealed override void AddRecipes() => CreateRecipe()
        .AddIngredient(ItemID.Silk, SilkCost)
        .AddIngredient(ItemID.Ruby)
        .AddRecipeGroup(RecipeGroupID.IronBar, 2)
        .AddTile(Profile.CraftingTile)
        .Register();
}

[AutoloadEquip(EquipType.Head)]
public sealed class CrimsonReliquaryHood : CrimsonReliquaryPiece
{
    public override CrimsonReliquaryProfile Profile { get; } = CrimsonReliquaryProfile.ForSlot(ArmorSlot.Head);
    protected override int SilkCost => 4;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        int slot = Item.headSlot;
        ArmorIDs.Head.Sets.DrawHead[slot] = false;
        ArmorIDs.Head.Sets.DrawFullHair[slot] = false;
        ArmorIDs.Head.Sets.DrawHatHair[slot] = false;
        ArmorIDs.Head.Sets.DrawsBackHairWithoutHeadgear[slot] = false;
    }
}

[AutoloadEquip(EquipType.Body)]
public sealed class CrimsonReliquaryMantle : CrimsonReliquaryPiece
{
    // Extra padded-atlas row; vanilla's native composite sheet is unchanged.
    internal const int RunningArmRow = 4;
    internal const int RunningFrontArmCell = 9 * RunningArmRow;
    internal const int RunningBackArmCell = RunningFrontArmCell + 1;

    internal static bool UsesRunningArms(Player player)
    {
        int row = player.legFrame.Y / GarmentVisualProfile.NativeHeight;
        return row is >= 7 and <= 19 && player.velocity.Y == 0f && MathF.Abs(player.velocity.X) > 0f &&
            player.itemAnimation == 0 && player.itemTime == 0 && !player.mount.Active && !player.pulley &&
            !player.sitting.isSitting && !player.sleeping.isSleeping;
    }

    public override CrimsonReliquaryProfile Profile { get; } = CrimsonReliquaryProfile.ForSlot(ArmorSlot.Body);
    protected override int SilkCost => 6;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        int slot = Item.bodySlot;
        ArmorIDs.Body.Sets.HidesTopSkin[slot] = true;
        ArmorIDs.Body.Sets.HidesArms[slot] = true;
        ArmorIDs.Body.Sets.HidesHands[slot] = true;
    }
}

[AutoloadEquip(EquipType.Legs)]
public sealed class CrimsonReliquaryTreads : CrimsonReliquaryPiece
{
    public override CrimsonReliquaryProfile Profile { get; } = CrimsonReliquaryProfile.ForSlot(ArmorSlot.Legs);
    protected override int SilkCost => 5;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ArmorIDs.Legs.Sets.HidesBottomSkin[Item.legSlot] = true;
    }
}

/// <summary>Animated outer cape is attached to the visible mantle, not a fourth item.</summary>
public sealed class CrimsonReliquaryCapeLayer : PlayerDrawLayer
{
    private const string CapeAsset = "helluvia01/Content/Items/Armor/CrimsonReliquary/CrimsonReliquaryCape";
    private static Texture2D Art => EffectDrawing.Texture(CapeAsset).Value;
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Wings);

    public override bool GetDefaultVisibility(PlayerDrawSet info) =>
        !Main.dedServ && !info.headOnlyRender && !info.drawPlayer.dead && !info.drawPlayer.invis && !info.drawPlayer.ghost &&
        info.drawPlayer.body == ModContent.GetInstance<CrimsonReliquaryMantle>().Item.bodySlot;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player p = info.drawPlayer;
        const int density = GarmentVisualProfile.Density;
        const int w = GarmentVisualProfile.FrameWidth * density, h = GarmentVisualProfile.FrameHeight * density;
        int row = Math.Clamp(p.legFrame.Y / GarmentVisualProfile.NativeHeight, 0, 19);
        var frame = new Rectangle(row % 5 * w, row / 5 * h, w, h);
        var bodyTopLeft = info.Position - Main.screenPosition + new Vector2((p.width - p.bodyFrame.Width) / 2f,
            p.height - p.bodyFrame.Height + 4f);
        var anchor = bodyTopLeft.Floor() + p.bodyPosition + info.bodyVect + new Vector2(0, info.torsoOffset);
        var pivot = (info.bodyVect + new Vector2(GarmentVisualProfile.PaddingX, GarmentVisualProfile.PaddingY)) * density;
        info.DrawDataCache.Add(new DrawData(Art, anchor, frame, info.colorArmorBody, p.bodyRotation,
            pivot, 1f / density, info.playerEffect) { shader = info.cBody });
    }

    internal static void AlignToMantle(List<DrawData> cache, in DrawData torso)
    {
        // The cape is drawn early for depth. Once the actual torso submission
        // exists, inherit its vanilla bob, pivot and rotation rather than
        // approximating the walk offset from the leg frame.
        Texture2D art = Art;
        for (int i = 0; i < cache.Count; i++)
        {
            DrawData cape = cache[i];
            if (cape.texture != art) continue;
            const int density = GarmentVisualProfile.Density;
            cape.position = torso.position;
            cape.origin = (torso.origin + new Vector2(GarmentVisualProfile.PaddingX, GarmentVisualProfile.PaddingY)) * density;
            cape.scale = torso.scale / density;
            cape.rotation = torso.rotation;
            cape.effect = torso.effect;
            cache[i] = cape;
            break;
        }
    }
}
