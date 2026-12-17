#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record PorcelainArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Porcelain")
    {
        BonusKey = "Mods.helluvia01.Items.PorcelainCrown.SetBonus",
        ApplyBonus = player => { player.maxMinions += 1; player.GetDamage(DamageClass.Summon) += .08f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(184, 203, 242), new Color(249, 226, 195), new Color(224, 213, 242), .67f, .66f, .06f, .48f, .55f) { TexturedSheen = true, ReflectiveOnly = true, EmissionStrength = 0f, HaloStrength = 0f, GpuEmissionStrength = 0f, TexturedGpuMix = 0f, PaletteStrength = .62f, ReflectionLift = .06f };

    public static readonly PorcelainArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly PorcelainArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly PorcelainArmorProfile Greaves = new(ArmorSlot.Legs);

    private PorcelainArmorProfile(ArmorSlot slot)
    {
        Slot = slot;
        Set = SetDefinition;
        Material = MaterialDefinition;
        Vanity = false;
        DrawHatHair = false;
        Rarity = ItemRarityID.Pink;
        Value = Item.sellPrice(gold: 4);
        Defense = slot switch { ArmorSlot.Head => 9, ArmorSlot.Body => 15, _ => 10 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofSight;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        Silk = slot == ArmorSlot.Body ? 8 : 4;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.maxMinions += 1; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Summon) += .18f; },
            _ => player => { player.moveSpeed += .12f; }
        };
    }
}
