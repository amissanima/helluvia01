#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Mechanics.Equipment;
using helluvia01.Content.UI;

namespace helluvia01.Content.Mechanics.Accessories;

public abstract record WardrobeAccessoryProfile : AccessoryProfile
{
    public Point ItemSize { get; init; } = new(20, 20);
    public int Rarity { get; init; } = ItemRarityID.Blue;
    public int Value { get; init; } = Item.sellPrice(silver: 50);
    public int Silk { get; init; } = 3;
    public bool Vanity { get; init; } = true;
    public EquipmentMaterialProfile? Material { get; init; }
    public TooltipProfile? Tooltip { get; init; }
    public abstract string EquipTextureSuffix { get; }
}
