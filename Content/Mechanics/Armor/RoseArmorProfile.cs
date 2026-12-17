#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;

namespace helluvia01.Content.Mechanics.Armor;

public sealed record RoseArmorProfile : ModArmorProfile
{
    public static readonly ArmorSetProfile SetDefinition = new("Rose")
    {
        BonusKey = "Mods.helluvia01.Items.RoseCrown.SetBonus",
        ApplyBonus = player => { player.maxMinions += 1; player.GetDamage(DamageClass.Summon) += .12f; }
    };
    public static readonly EquipmentMaterialProfile MaterialDefinition = new(new Color(221, 130, 177), new Color(255, 226, 225), new Color(209, 195, 255), 1.65f, .94f, .65f, .12f, 1.2f) { FallbackDye = ItemID.PinkGelDye };

    public static readonly RoseArmorProfile Crown = new(ArmorSlot.Head);
    public static readonly RoseArmorProfile Raiment = new(ArmorSlot.Body);
    public static readonly RoseArmorProfile Greaves = new(ArmorSlot.Legs);

    private RoseArmorProfile(ArmorSlot slot)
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
        Defense = slot switch { ArmorSlot.Head => 9, ArmorSlot.Body => 15, _ => 10 };
        Bars = slot switch { ArmorSlot.Head => 12, ArmorSlot.Body => 24, _ => 18 };
        SoulType = ItemID.SoulofSight;
        Souls = slot == ArmorSlot.Body ? 6 : 3;
        CraftingTile = TileID.MythrilAnvil;
        EquipEffect = slot switch
        {
            ArmorSlot.Head => player => { player.maxMinions += 1; },
            ArmorSlot.Body => player => { player.GetDamage(DamageClass.Summon) += .14f; },
            _ => player => { player.moveSpeed += .12f; }
        };
        Silk = slot == ArmorSlot.Body ? 5 : 3;
    }
}

