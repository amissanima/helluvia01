#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record SeraphArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Seraph")
    {
        BonusKey = "Mods.helluvia01.Items.SeraphCrown.SetBonus",
        ApplyBonus = player => { player.endurance += .08f; player.manaCost -= .12f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(203, 222, 250), new Color(255, 241, 207), new Color(235, 219, 251), .78f, .85f, .06f, .48f, .55f) { TexturedSheen = true, ReflectiveOnly = true, EmissionStrength = 0f, HaloStrength = 0f, GpuEmissionStrength = 0f, TexturedGpuMix = 0f, PaletteStrength = .82f, ReflectionLift = .105f };

    public static readonly SeraphArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly SeraphArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly SeraphArmorProfile Greaves = new(ArmorSlot.Legs);

    private SeraphArmorProfile(ArmorSlot slot)
    {
        Slot = slot;
        Set = SetDefinition;
        Material = MaterialDefinition;
        Vanity = false;
        Rarity = ItemRarityID.Pink;
        Value = Item.sellPrice(gold: 4);
        Defense = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 19, _ => 12 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofSight;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.statManaMax2 += 60; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Magic) += .15f; },
            _ => player => { player.moveSpeed += .10f; }
        };
        Silk = slot == ArmorSlot.Body ? 5 : 3;
    }
}
