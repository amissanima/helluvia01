using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

internal static class FamiliarStorage
{
    public static bool IsSpecial(int id)
    {
        if (id<0 || id>=Main.chest.Length || Main.chest[id] is not {} c || c.item == null || !WorldGen.InWorld(c.x,c.y,2)) return false;
        var tile = Main.tile[c.x,c.y];
        return tile.HasTile && tile.TileType == ModContent.TileType<FamiliarChestTile>() && tile.TileFrameX==0 && tile.TileFrameY==0;
    }
    public static Vector2 Center(int id) => new(Main.chest[id].x*16+16,Main.chest[id].y*16+16);
    public static int At(Point p) { int id=Chest.FindChest(p.X,p.Y); return IsSpecial(id)?id:-1; }
    public static Point Coordinates(int id) => new(Main.chest[id].x,Main.chest[id].y);
    public static List<int> Nearby(Vector2 anchor)
    {
        var result=new List<(int id,float dist)>(); float range=FamiliarSettings.WorkRange;
        for(int i=0;i<Main.chest.Length;i++)
        {
            if(Main.chest[i] is not {} c) continue;
            float dist=Vector2.DistanceSquared(anchor,new Vector2(c.x*16+16,c.y*16+16));
            if(dist<=range*range && IsSpecial(i)) result.Add((i,dist));
        }
        return result.OrderBy(x=>x.dist).ThenBy(x=>x.id).Take(FamiliarSettings.MaxChestGroup).Select(x=>x.id).ToList();
    }
    // broad, deterministic groups; unrecognized mod items are still grouped by ID.
    private static int Category(Item i)
    {
        if(i.createTile>=0 && i.createTile<TileID.Sets.Ore.Length && TileID.Sets.Ore[i.createTile]) return 0;
        if(i.type is ItemID.CopperBar or ItemID.TinBar or ItemID.IronBar or ItemID.LeadBar or ItemID.SilverBar or ItemID.TungstenBar or ItemID.GoldBar or ItemID.PlatinumBar or ItemID.DemoniteBar or ItemID.CrimtaneBar or ItemID.HellstoneBar or ItemID.CobaltBar or ItemID.PalladiumBar or ItemID.MythrilBar or ItemID.OrichalcumBar or ItemID.AdamantiteBar or ItemID.TitaniumBar or ItemID.HallowedBar or ItemID.ChlorophyteBar or ItemID.LunarBar) return 0;
        if(i.potion || i.buffType>0 && i.consumable) return 1;
        if(i.bait>0 || i.fishingPole>0) return 2;
        if(i.damage>0 || i.accessory || i.headSlot>=0 || i.bodySlot>=0 || i.legSlot>=0) return 3;
        if(i.material) return 4;
        if(i.createTile>=0 || i.createWall>=0) return 5;
        return 6;
    }
    public static int ChooseDeposit(List<int> group,Item item)
    {
        int best=-1, score=-1;
        foreach(int id in group)
        {
            if(!IsSpecial(id) || !FamiliarInventory.CanFit(item,Main.chest[id].item,true)) continue;
            int rank=0;
            foreach(var entry in Main.chest[id].item)
            {
                if(entry==null || entry.IsAir) continue;
                if(FamiliarInventory.Compatible(entry,item)) {rank=3;break;}
                if(entry.type==item.type) rank=Math.Max(rank,2);
                else if(Category(entry)==Category(item)) rank=Math.Max(rank,1);
            }
            if(rank>score) {best=id;score=rank;}
        }
        return best;
    }
    public static int Deposit(FamiliarPlayer player,int bagSlot,Point destination)
    {
        if(!FamiliarActivity.MayWork(player,player.ActivePet?.Brain.BossActive??true) || !player.AutoDeposit || player.Player.chest!=-1 || Main.playerInventory || !Main.mouseItem.IsAir) return 0;
        int id=At(destination);
        if(id<0 || (uint)bagSlot >= (uint)player.Bag.Length || Vector2.DistanceSquared(player.Player.Center,Center(id))>FamiliarSettings.WorkRange*FamiliarSettings.WorkRange) return 0;
        int count=FamiliarInventory.Transfer(ref player.Bag[bagSlot],Main.chest[id].item);
        if(count>0) {Chest.AskForChestToEatItem(Center(id),25); Recipe.FindRecipes();}
        return count;
    }
    // One atomic, synchronous rearrangement: no intermediate deletion of chest contents,
    // no player inventory access. Only the exact custom tile ID is ever admitted.
    // Preserve original Item references and all global/mod data; no virtual restacking.
    public static bool Sort(FamiliarPlayer player,Point anchor,out int chests,out int stacks)
    {
        chests=stacks=0;
        if(!FamiliarActivity.MayWork(player,player.ActivePet?.Brain.BossActive??true) || !Main.mouseItem.IsAir) return false;
        int id=At(anchor);
        if(id<0 || (player.Player.chest>=0 && player.Player.chest!=id) || player.Player.chest < -1 ||
            Vector2.DistanceSquared(player.Player.Center,Center(id))>FamiliarSettings.WorkRange*FamiliarSettings.WorkRange) return false;
        var group=Nearby(Center(id));
        // spatial order, anchor first on equal coordinates; stable on repeat sorts
        group.Sort((a,b)=>{var x=Coordinates(a);var y=Coordinates(b);int cmp=x.Y.CompareTo(y.Y);return cmp!=0?cmp:x.X.CompareTo(y.X);});
        var items=new List<Item>(); var seen=new HashSet<Item>(System.Collections.Generic.ReferenceEqualityComparer.Instance); int capacity=0;
        foreach(int chest in group)
        {
            if(!IsSpecial(chest)) return false;
            var arr=Main.chest[chest].item; capacity+=arr.Length;
            foreach(var item in arr)
            {
                if(item==null)return false;
                if(item.IsAir)continue;
                if(item.stack<=0||!seen.Add(item))return false;
                items.Add(item);
            }
        }
        // Sorting is deliberately lossless: no assumptions about modded stack metadata.
        // The transfer helper handles merging when the cat deposits its bag.
        var ordered=items.OrderBy(Category).ThenBy(i=>i.type).ThenBy(i=>i.prefix).ThenByDescending(i=>i.stack).ToArray();
        if(ordered.Length>capacity) return false;
        // Allocate first, commit only once the plan is complete.
        var plan=new List<Item[]>(group.Count); int next=0;
        foreach(int chest in group)
        {
            var slots=FamiliarInventory.Empty(Main.chest[chest].item.Length);
            for(int i=0;i<slots.Length && next<ordered.Length;i++) slots[i]=ordered[next++];
            plan.Add(slots);
        }
        for(int i=0;i<group.Count;i++) Array.Copy(plan[i],Main.chest[group[i]].item,plan[i].Length);
        chests=group.Count;stacks=ordered.Length;Recipe.FindRecipes();return true;
    }
}
