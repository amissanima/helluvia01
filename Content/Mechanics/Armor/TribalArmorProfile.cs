#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record TribalArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Tribal")
    {
        BonusKey = "Mods.helluvia01.Items.TribalCrown.SetBonus",
        ApplyBonus = player => { player.GetDamage(DamageClass.Melee) += .12f; player.GetAttackSpeed(DamageClass.Melee) += .10f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(165, 121, 145), new Color(238, 210, 185), new Color(255, 239, 221), 1.65f, .94f, .65f, .12f, 1.2f) { FallbackDye = ItemID.ShiftingSandsDye };

    public static readonly TribalArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly TribalArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly TribalArmorProfile Greaves = new(ArmorSlot.Legs);

    private TribalArmorProfile(ArmorSlot slot)
    {
        Slot = slot;
        DrawHead = true;
        DrawHatHair = false;
        DrawFullHair = slot == ArmorSlot.Head;
        Set = SetDefinition;
        Material = MaterialDefinition;
        Vanity = false;
        Rarity = ItemRarityID.Pink;
        Value = Item.sellPrice(gold: 4);
        Defense = slot switch { ArmorSlot.Head => 13, ArmorSlot.Body => 20, _ => 13 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofMight;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.GetCritChance(DamageClass.Melee) += 8f; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Melee) += .10f; },
            _ => player => { player.moveSpeed += .12f; }
        };
        Silk = slot == ArmorSlot.Body ? 5 : 3;
    }
}

