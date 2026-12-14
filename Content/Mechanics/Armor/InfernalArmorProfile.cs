#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record InfernalArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Infernal")
    {
        BonusKey = "Mods.helluvia01.Items.InfernalCrown.SetBonus",
        ApplyBonus = player => { player.GetDamage(DamageClass.Generic) += .10f; player.GetCritChance(DamageClass.Generic) += 5f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(36, 27, 38), new Color(120, 27, 46), new Color(205, 59, 76), .94f, .72f, .09f, .40f, .60f) { TexturedSheen = true, ReflectiveOnly = true, EmissionStrength = 0f, HaloStrength = 0f, GpuEmissionStrength = 0f, TexturedGpuMix = 0f, PaletteStrength = .78f, ReflectionLift = .10f };

    public static readonly InfernalArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly InfernalArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly InfernalArmorProfile Greaves = new(ArmorSlot.Legs);

    private InfernalArmorProfile(ArmorSlot slot)
    {
        Slot = slot;
        Set = SetDefinition;
        Material = MaterialDefinition;
        Vanity = false;
        Rarity = ItemRarityID.Pink;
        Value = Item.sellPrice(gold: 4);
        Defense = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 19, _ => 12 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofFright;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.GetCritChance(DamageClass.Generic) += 6f; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Generic) += .10f; },
            _ => player => { player.GetArmorPenetration(DamageClass.Generic) += 6f; }
        };
        Silk = slot == ArmorSlot.Body ? 5 : 3;
    }
}
