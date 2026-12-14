#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record UndertakerArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Undertaker")
    {
        BonusKey = "Mods.helluvia01.Items.UndertakerCrown.SetBonus",
        ApplyBonus = player => { player.GetDamage(DamageClass.Ranged) += .10f; player.GetArmorPenetration(DamageClass.Ranged) += 5f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(100, 91, 145), new Color(147, 139, 192), new Color(187, 176, 216), .62f, .63f, .06f, .48f, .55f) { TexturedSheen = true, ReflectiveOnly = true, EmissionStrength = 0f, HaloStrength = 0f, GpuEmissionStrength = 0f, TexturedGpuMix = 0f, PaletteStrength = .66f, ReflectionLift = .055f };
    public static readonly MensCoatVisualProfile Coat = new("Undertaker", ClothPattern.Stars,
        new(Segments: 20, SegmentLength: 1.9f, ClothWidth: 27f, AnchorX: 7f, AnchorY: -9f, Drag: .90f, Gravity: .18f, Wind: .055f, ConstraintIterations: 8, Opacity: 1f, ResetDistance: 110f), MaterialDefinition) { EmbroideryStrength = .28f, StarCount = 12 };

    public static readonly UndertakerArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly UndertakerArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly UndertakerArmorProfile Greaves = new(ArmorSlot.Legs);

    private UndertakerArmorProfile(ArmorSlot slot)
    {
        Slot = slot;
        Set = SetDefinition;
        Material = MaterialDefinition;
        Vanity = false;
        DrawHatHair = true;
        Rarity = ItemRarityID.Pink;
        Value = Item.sellPrice(gold: 4);
        Defense = slot switch { ArmorSlot.Head => 11, ArmorSlot.Body => 18, _ => 11 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofSight;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        Silk = slot == ArmorSlot.Body ? 8 : 4;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.GetCritChance(DamageClass.Ranged) += 7f; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Ranged) += .18f; },
            _ => player => { player.moveSpeed += .12f; }
        };
    }
}
