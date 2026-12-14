#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record CathedralArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Cathedral")
    {
        BonusKey = "Mods.helluvia01.Items.CathedralCrown.SetBonus",
        ApplyBonus = player => { player.manaCost -= .12f; player.GetDamage(DamageClass.Magic) += .08f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(125, 53, 77), new Color(174, 80, 84), new Color(230, 185, 125), .66f, .58f, .06f, .48f, .55f) { TexturedSheen = true, ReflectiveOnly = true, EmissionStrength = 0f, HaloStrength = 0f, GpuEmissionStrength = 0f, TexturedGpuMix = 0f, PaletteStrength = .64f, ReflectionLift = .055f };
    public static readonly MensCoatVisualProfile Coat = new("Cathedral", ClothPattern.Glass,
        new(Segments: 20, SegmentLength: 1.95f, ClothWidth: 30f, AnchorX: 6f, AnchorY: -10f, Drag: .92f, Gravity: .24f, Wind: .08f, ConstraintIterations: 8, Opacity: 1f, ResetDistance: 110f), MaterialDefinition);

    public static readonly CathedralArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly CathedralArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly CathedralArmorProfile Greaves = new(ArmorSlot.Legs);

    private CathedralArmorProfile(ArmorSlot slot)
    {
        Slot = slot;
        Set = SetDefinition;
        Material = MaterialDefinition;
        Vanity = false;
        DrawHatHair = false;
        Rarity = ItemRarityID.Pink;
        Value = Item.sellPrice(gold: 4);
        Defense = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 18, _ => 12 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofFright;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        Silk = slot == ArmorSlot.Body ? 8 : 4;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.statManaMax2 += 40; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Magic) += .20f; },
            _ => player => { player.GetCritChance(DamageClass.Magic) += 6f; }
        };
    }
}
