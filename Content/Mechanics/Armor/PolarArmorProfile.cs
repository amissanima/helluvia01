#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record PolarArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Polar")
    {
        BonusKey = "Mods.helluvia01.Items.PolarCrown.SetBonus",
        ApplyBonus = player => { player.endurance += .07f; player.GetAttackSpeed(DamageClass.Melee) += .12f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(147, 174, 218), new Color(191, 226, 218), new Color(212, 199, 236), .72f, .57f, .06f, .48f, .55f) { TexturedSheen = true, ReflectiveOnly = true, EmissionStrength = 0f, HaloStrength = 0f, GpuEmissionStrength = 0f, TexturedGpuMix = 0f, PaletteStrength = .66f, ReflectionLift = .065f };
    public static readonly MensCoatVisualProfile Coat = new("Polar", ClothPattern.Aurora,
        new(Segments: 18, SegmentLength: 2.05f, ClothWidth: 28f, AnchorX: 5.5f, AnchorY: -10f, Drag: .89f, Gravity: .21f, Wind: .10f, ConstraintIterations: 8, Opacity: 1f, ResetDistance: 110f), MaterialDefinition);

    public static readonly PolarArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly PolarArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly PolarArmorProfile Greaves = new(ArmorSlot.Legs);

    private PolarArmorProfile(ArmorSlot slot)
    {
        Slot = slot;
        Set = SetDefinition;
        Material = MaterialDefinition;
        Vanity = false;
        DrawHatHair = false;
        Rarity = ItemRarityID.Pink;
        Value = Item.sellPrice(gold: 4);
        Defense = slot switch { ArmorSlot.Head => 13, ArmorSlot.Body => 20, _ => 13 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofMight;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        Silk = slot == ArmorSlot.Body ? 8 : 4;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.GetCritChance(DamageClass.Melee) += 6f; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Melee) += .18f; },
            _ => player => { player.moveSpeed += .10f; }
        };
    }
}
