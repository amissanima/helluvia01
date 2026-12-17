#nullable enable
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Armor;
using helluvia01.Content.Mechanics.Equipment;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Armor;

/// <summary>Shared item contract for functional armor and cosmetic armor pieces.</summary>
public abstract class CustomArmor<TProfile> : ModItem, IHasArmorProfile, IHasEquipmentMaterial, ICustomTooltipItem
    where TProfile : ModArmorProfile
{
    public abstract TProfile Profile { get; }
    ModArmorProfile IHasArmorProfile.ArmorProfile => Profile;
    TooltipProfile? ICustomTooltipItem.Tooltip => Profile.Tooltip;
    EquipmentMaterialProfile? IHasEquipmentMaterial.Material => Profile.Material;
    string IHasEquipmentMaterial.EquipTextureSuffix => Profile.Slot switch
    {
        ArmorSlot.Head => "_Head",
        ArmorSlot.Body => "_Body",
        ArmorSlot.Legs => "_Legs",
        _ => throw new System.InvalidOperationException("Unknown armor slot")
    };

    public override void SetStaticDefaults()
    {
        if (Profile.Slot == ArmorSlot.Head && Item.headSlot >= 0)
        {
            int slot = Item.headSlot;
            ArmorIDs.Head.Sets.DrawHead[slot] = true;
            ArmorIDs.Head.Sets.DrawFullHair[slot] = true;
            ArmorIDs.Head.Sets.DrawHatHair[slot] = false;
            ArmorIDs.Head.Sets.DrawsBackHairWithoutHeadgear[slot] = true;
        }
        // Each garment includes its own opaque articulated fabric, including gloves.
        // Never hide the whole Skin or Head layer: mixed equipment and hair remain intact.
        if (Profile.Slot == ArmorSlot.Body && Item.bodySlot >= 0 && !Profile.Vanity)
        {
            ArmorIDs.Body.Sets.HidesTopSkin[Item.bodySlot] = true;
            ArmorIDs.Body.Sets.HidesArms[Item.bodySlot] = true;
            ArmorIDs.Body.Sets.HidesHands[Item.bodySlot] = true;
        }
        // Only hide lower skin for actual armor leggings, not the player's whole skin or hair.
        // Every wardrobe leg atlas includes its own opaque, pose-matched textile lining.
        if (Profile.Slot == ArmorSlot.Legs && Item.legSlot >= 0 && !Profile.Vanity)
            ArmorIDs.Legs.Sets.HidesBottomSkin[Item.legSlot] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Profile.ItemSize.X;
        Item.height = Profile.ItemSize.Y;
        Item.rare = Profile.Rarity;
        Item.value = Profile.Value;
        Item.vanity = Profile.Vanity;
        Item.defense = Profile.Vanity ? 0 : Profile.Defense;
    }

    public override void UpdateEquip(Player player)
    {
        if (!Profile.Vanity) Profile.EquipEffect?.Invoke(player);
    }

    public override bool IsArmorSet(Item head, Item body, Item legs) =>
        !Profile.Vanity && Profile.Slot == ArmorSlot.Head &&
        Profile.Set is { ApplyBonus: not null } set && set.Matches(head, body, legs);

    public override void UpdateArmorSet(Player player)
    {
        if (Profile.Vanity || Profile.Set is not { ApplyBonus: not null } set || Profile.Slot != ArmorSlot.Head) return;
        if (!string.IsNullOrEmpty(set.BonusKey)) player.setBonus = Language.GetTextValue(set.BonusKey);
        set.ApplyBonus(player);
    }

    public override void AddRecipes()
    {
        if (Profile.Silk <= 0 && Profile.Bars <= 0 && Profile.Souls <= 0) return;
        Recipe recipe = CreateRecipe();
        if (Profile.Silk > 0) recipe.AddIngredient(ItemID.Silk, Profile.Silk);
        if (Profile.Bars > 0) recipe.AddIngredient(ItemID.HallowedBar, Profile.Bars);
        if (Profile.Souls > 0 && Profile.SoulType > 0) recipe.AddIngredient(Profile.SoulType, Profile.Souls);
        recipe.AddTile(Profile.CraftingTile).Register();
    }
}
