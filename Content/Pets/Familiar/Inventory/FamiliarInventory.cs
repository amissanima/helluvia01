using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Pets.Familiar;

internal static class FamiliarInventory
{
    public static Item[] Empty(int count)
    {
        var items = new Item[count];
        for (int i=0;i<count;i++) items[i] = new Item();
        return items;
    }
    public static List<TagCompound> Save(Item[] items)
    {
        var result = new List<TagCompound>(items.Length);
        foreach (var item in items) result.Add(ItemIO.Save(item??new Item()));
        return result;
    }
    public static Item[] Load(TagCompound tag, string key, int count)
    {
        var result = Empty(count);
        if (!tag.ContainsKey(key)) return result;
        var saved = tag.GetList<TagCompound>(key);
        for (int i=0;i<Math.Min(count,saved.Count);i++) result[i] = ItemIO.Load(saved[i]) ?? new Item();
        return result;
    }
    public static bool Matches(Item item, Item[] filters)
    {
        if (item==null || item.IsAir || item.favorited || item.type == ItemID.CopperCoin || item.type == ItemID.SilverCoin ||
            item.type == ItemID.GoldCoin || item.type == ItemID.PlatinumCoin || item.maxStack <= 1) return false;
        foreach (var filter in filters)
            if (filter!=null && !filter.IsAir && filter.type == item.type && filter.prefix == item.prefix && ItemLoader.CanStack(filter,item)) return true;
        return false;
    }
    public static bool Compatible(Item a, Item b) => a!=null && b!=null && !a.IsAir && !b.IsAir && a.type == b.type && a.prefix == b.prefix &&
        a.stack < a.maxStack && ItemLoader.CanStack(a,b);
    public static bool CanFit(Item source, Item[] target, bool allowEmpty, int start=0, int end=int.MaxValue, bool protectFavorites=false)
    {
        if (source==null || source.IsAir || source.stack<=0 || target==null || start<0 || end<=start) return false;
        foreach(var entry in target)if(ReferenceEquals(entry,source))return false;
        for(int i=start;i<Math.Min(end,target.Length);i++)
        {var dest=target[i];if(dest!=null && (!protectFavorites||!dest.favorited) && ((allowEmpty && dest.IsAir) || Compatible(dest,source))) return true;}
        return false;
    }
    // Single-player only. Move an actual object, never create a second live copy.
    // Stacking goes through tML hooks so modded items can reject incompatible stacks.
    public static int Transfer(ref Item source, Item[] target, bool allowEmpty = true, int start=0, int end=int.MaxValue, bool protectFavorites=false)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || source==null || source.IsAir || source.favorited || source.stack<=0 || target==null || start<0 || end<=start) return 0;
        // A live item already present in the destination must never be moved to
        // another empty slot. Reject suspicious aliases rather than deleting data.
        foreach(var entry in target)if(ReferenceEquals(entry,source))return 0;
        int before = source.stack;
        for (int i=start;i<Math.Min(end,target.Length) && !source.IsAir;i++)
        {
            var dest = target[i];
            if (dest==null || ReferenceEquals(dest,source) || (protectFavorites&&dest.favorited) || !Compatible(dest,source)) continue;
            ItemLoader.TryStackItems(dest,source,out _);
            if (source.stack <= 0) source.TurnToAir();
        }
        if (!source.IsAir && allowEmpty)
            for (int i=start;i<Math.Min(end,target.Length);i++)
                if (target[i]!=null && target[i].IsAir)
                {
                    target[i] = source;
                    source = new Item();
                    break;
                }
        return before - (source.IsAir ? 0 : source.stack);
    }
    public static bool IsFilterable(Item item) => !item.IsAir && item.maxStack > 1 &&
        item.type is not (ItemID.CopperCoin or ItemID.SilverCoin or ItemID.GoldCoin or ItemID.PlatinumCoin);
}
