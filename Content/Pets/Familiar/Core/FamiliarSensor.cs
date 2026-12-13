using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

// Bounded incremental scan. Remember several recent finds, not just the last one,
// so two nearby veins cannot make the cat alternate between the same two lines.
internal sealed class FamiliarSensor
{
    private const int RecentLimit=48;
    private const ulong MemoryTicks=18000;
    private readonly List<(Point tile,bool chest,ulong tick)> recent=new();
    private Point origin;
    private int index;
    private Point? best;
    private bool bestChest,oldOre,oldChests;
    private float bestDistance;
    private ulong nextScan,nextPolicyCheck;
    private FamiliarOrePolicy orePolicy;
    private FamiliarOreRules rules;
    private int revision=-1;
    private readonly Dictionary<ushort,bool> oreCache=new();

    private bool RelevantOre(Point p)
    {
        if(!IsTarget(p,false))return false;
        ushort type=Main.tile[p.X,p.Y].TileType;
        if(!oreCache.TryGetValue(type,out bool allowed))
        {
            allowed=rules.Allows(type,orePolicy);
            oreCache[type]=allowed;
        }
        return allowed;
    }
    public static bool IsTarget(Point p,bool chest)
    {
        if(!WorldGen.InWorld(p.X,p.Y,5))return false;
        var t=Main.tile[p.X,p.Y];if(!t.HasTile)return false;
        if(!chest)return t.TileType<TileID.Sets.Ore.Length && TileID.Sets.Ore[t.TileType];
        return t.TileType<TileID.Sets.BasicChest.Length && TileID.Sets.BasicChest[t.TileType] && t.TileFrameX%36==0 && t.TileFrameY%38==0 && t.TileType!=ModContent.TileType<FamiliarChestTile>();
    }
    public bool Tick(FamiliarPlayer data,out Point found,out bool chest)
    {
        Player owner=data.Player;bool oreEnabled=data.SearchOre,chestEnabled=data.SearchChests;
        found=default;chest=false;
        rules=data.OreRules;
        ulong now=Main.GameUpdateCount;
        if(oldOre!=oreEnabled || oldChests!=chestEnabled){index=0;nextScan=0;oldOre=oreEnabled;oldChests=chestEnabled;nextPolicyCheck=0;}
        if(oreEnabled && (now>=nextPolicyCheck || revision!=rules.Revision))
        {
            nextPolicyCheck=now+30;
            var currentPolicy=FamiliarOrePolicy.For(owner);
            if(currentPolicy!=orePolicy || revision!=rules.Revision)
            {
                orePolicy=currentPolicy;revision=rules.Revision;oreCache.Clear();index=0;nextScan=0;
            }
        }
        if(now<nextScan || (!oreEnabled&&!chestEnabled))return false;
        Point current=owner.Center.ToTileCoordinates();
        int radius=FamiliarSettings.SensorRadius,width=radius*2+1;
        if(index==0 || Vector2.DistanceSquared(current.ToVector2(),origin.ToVector2())>64)
        {
            origin=current;index=0;best=null;bestDistance=float.MaxValue;
            recent.RemoveAll(x=>now-x.tick>=MemoryTicks);
        }
        int limit=data.LightMode?FamiliarSettings.SensorBudget:Math.Max(24,FamiliarSettings.SensorBudget*data.Care.Autonomy/100);
        for(int budget=0;budget<limit && index<width*width;budget++,index++)
        {
            int x=origin.X+index%width-radius,y=origin.Y+index/width-radius;
            var p=new Point(x,y);
            bool container=chestEnabled && IsTarget(p,true);
            bool ore=oreEnabled && RelevantOre(p);
            if(!container&&!ore)continue;
            float distance=Vector2.DistanceSquared(p.ToVector2(),current.ToVector2());
            if(distance>radius*radius || distance<9 || Seen(p,container))continue;
            if(container)distance*=.65f;
            if(distance>=bestDistance)continue;
            best=p;bestChest=container;bestDistance=distance;
        }
        if(index<width*width)return false;
        index=0;nextScan=now+180;
        if(!best.HasValue || !(bestChest?IsTarget(best.Value,true):RelevantOre(best.Value)))return false;
        float finalDistance=Vector2.DistanceSquared(best.Value.ToVector2(),current.ToVector2());
        if(finalDistance>radius*radius || finalDistance<9)return false;
        found=best.Value;chest=bestChest;
        if(recent.Count>=RecentLimit)recent.RemoveAt(0);
        recent.Add((found,chest,now));nextScan=now+900;return true;
    }
    private bool Seen(Point p,bool chest)
    {
        foreach(var x in recent)
        {
            if(x.chest!=chest)continue;
            if(chest ? x.tile==p : Vector2.DistanceSquared(x.tile.ToVector2(),p.ToVector2())<64)return true;
        }
        return false;
    }
}
