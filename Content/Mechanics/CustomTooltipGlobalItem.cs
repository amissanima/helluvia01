#nullable enable
using System.Collections.Generic;
using helluvia01.Content.UI;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class CustomTooltipGlobalItem : GlobalItem
{
    public override bool AppliesToEntity(Item entity, bool lateInstantiation)
        => entity.ModItem is ICustomTooltipItem;

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (item.ModItem is ICustomTooltipItem { Tooltip: { } cfg })
            CustomTooltipRenderer.ModifyTooltips(Mod, tooltips, cfg);
    }

    public override bool PreDrawTooltipLine(Item item, DrawableTooltipLine line, ref int yOffset)
    {
        if (item.ModItem is ICustomTooltipItem { Tooltip: { } cfg })
            return CustomTooltipRenderer.PreDrawLine(Mod, line, cfg, ref yOffset);

        return true;
    }
}