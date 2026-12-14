#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;
using helluvia01.Content.UI;

namespace helluvia01.Content.Mechanics.Armor;

public enum ArmorSlot { Head, Body, Legs }

public interface IHasArmorProfile
{
    ModArmorProfile ArmorProfile { get; }
}

/// <summary>Shared identity and optional gameplay bonus. No bonus is active for vanity sets.</summary>
public sealed record ArmorSetProfile(string Id)
{
    public string? BonusKey { get; init; }
    public Action<Player>? ApplyBonus { get; init; }

    public bool Matches(Item head, Item body, Item legs) =>
        MatchesPiece(head, ArmorSlot.Head) && MatchesPiece(body, ArmorSlot.Body) && MatchesPiece(legs, ArmorSlot.Legs);

    private bool MatchesPiece(Item item, ArmorSlot slot) =>
        !item.IsAir && !item.vanity && item.ModItem is IHasArmorProfile armor &&
        armor.ArmorProfile.Slot == slot && ReferenceEquals(armor.ArmorProfile.Set, this);
}

/// <summary>Armor equivalent of ModWeaponProfile. Contains data, never graphics resources or player state.</summary>
public abstract record ModArmorProfile
{
    public ArmorSlot Slot { get; init; }
    public ArmorSetProfile? Set { get; init; }
    public Point ItemSize { get; init; } = new(20, 20);
    public int Rarity { get; init; } = ItemRarityID.Blue;
    public int Value { get; init; } = Item.sellPrice(silver: 50);
    public int Defense { get; init; }
    public bool Vanity { get; init; }
    public bool DrawHatHair { get; init; } = true;
    public bool PreserveFullHair { get; init; } = true;
    public bool DrawHead { get; init; } = true;
    public bool DrawFullHair { get; init; }
    public int Silk { get; init; } = 3;
    public int Bars { get; init; }
    public int SoulType { get; init; }
    public int Souls { get; init; }
    public int CraftingTile { get; init; } = TileID.Loom;
    public EquipmentMaterialProfile? Material { get; init; }
    public TooltipProfile? Tooltip { get; init; }
    public Action<Player>? EquipEffect { get; init; }

    internal static ModArmorProfile? For(int type) =>
        type >= ItemID.Count && type < ItemLoader.ItemCount && ItemLoader.GetItem(type) is IHasArmorProfile item
            ? item.ArmorProfile : null;
}
