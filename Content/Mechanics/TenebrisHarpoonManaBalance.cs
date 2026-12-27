#nullable enable
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Увеличивает расход маны на ЛКМ лука Tenebris Harpoon ровно в 4 раза (на старте и при поддержании портала).
/// </summary>
public sealed class TenebrisHarpoonLmbManaGlobalItem : GlobalItem
{
    public override void ModifyManaCost(Item item, Player player, ref float reduce, ref float mult)
    {
        if (item.type == ModContent.ItemType<TenebrisHarpoon>() && player.altFunctionUse != 2)
            mult *= 4f;
    }
}
