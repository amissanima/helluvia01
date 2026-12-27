#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.UI;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Декларативный профиль особых боеприпасов (стрел, болтов, гильз) мода helluvia01.
/// </summary>
public sealed record AmmoItemProfile
{
    public string? Texture { get; init; }
    public string? GlowTexture { get; init; }
    public Point ItemSize { get; init; } = new(24, 48);
    public float WorldScale { get; init; } = 0.50f;
    public int Damage { get; init; } = 16;
    public float Knockback { get; init; } = 3f;
    public float ShootSpeed { get; init; } = 4f;
    public int MaxStack { get; init; } = 9999;
    public int Rarity { get; init; } = ItemRarityID.Lime;
    public int Value { get; init; } = Item.sellPrice(silver: 2);
    public DamageClass? DamageType { get; init; }
    public Color GlowTint { get; init; } = new(235, 22, 52);
    public bool ExclusiveAmmoType { get; init; } = true;
    public int SharedAmmoId { get; init; } = AmmoID.Arrow;
    /// <summary>Опциональный резолвер общей группы боеприпасов (например, CrossbowBoltAmmo.AmmoId для всех болтов).</summary>
    public Func<int>? SharedAmmoResolver { get; init; }
    public TooltipProfile? Tooltip { get; init; }
}
