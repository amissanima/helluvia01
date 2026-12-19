using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.TinkerWands.Items.Wands
{
    // Only the editor can produce a chassis, from the particular wand it inspected.
    // Distinct types let vanilla crafting safely select ingredients even in mixed inventories.
    public abstract class WandChassis : ModItem
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name[..^7]}";
        public override void ModifyTooltips(List<TooltipLine> tooltips) => tooltips.Add(new TooltipLine(Mod, "ChassisSource",
            "Seal an empty, unfavorited wand in its editor to make this crafting material."));

        public override void SetDefaults()
        {
            Item.width = 44;
            Item.height = 18;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = ItemRarityID.Blue;
        }
    }
    public class CrackedMinesWandChassis : WandChassis { }
    public class WandOfSwiftnessChassis : WandChassis { }
    public class WandOfMultitudesChassis : WandChassis { }
    public class WandOfDestructionChassis : WandChassis { }
    public class SauvanYdinWandChassis : WandChassis { }
}