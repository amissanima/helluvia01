using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Pets.Familiar;

internal enum FamiliarLightStyle : byte { Cursor, Player, Point, Dark }

// Stable internal names survive mod load-order changes. Samples are ghost rules;
// the cursor item is never consumed or moved.
internal sealed class FamiliarOreRules
{
    private const int Limit=12;
    private readonly List<(string key,bool allow)> rules=new();
    public IReadOnlyList<(string key,bool allow)> Entries=>rules;
    public bool OnlyAllowed {get;private set;}
    public int Revision {get;private set;}
    internal static string Key(int type)=>TileLoader.GetTile(type)?.FullName??TileID.Search.GetName(type);
    internal static string Display(string key)
    {
        if(string.IsNullOrEmpty(key))return "—";
        int slash=key.LastIndexOf('/');return slash<0?key:key.Substring(slash+1);
    }
    public static bool IsSample(Item item)=>!item.IsAir && item.createTile>=0 && item.createTile<TileID.Sets.Ore.Length && TileID.Sets.Ore[item.createTile];
    public bool SetSample(Item item,bool allow)
    {if(!IsSample(item))return false;return Set(Key(item.createTile),allow);}
    public bool Set(string key,bool allow)
    {
        if(string.IsNullOrEmpty(key))return false;
        int i=rules.FindIndex(x=>x.key==key);
        if(i>=0){rules[i]=(key,allow);Revision++;return true;}
        if(rules.Count>=Limit)return false;
        rules.Add((key,allow));Revision++;return true;
    }
    public void Remove(int index){if(index>=0&&index<rules.Count){rules.RemoveAt(index);Revision++;}}
    public void ToggleOnly(){OnlyAllowed=!OnlyAllowed;Revision++;}
    public void Clear(){rules.Clear();OnlyAllowed=false;Revision++;}
    public bool Allows(ushort type,FamiliarOrePolicy policy)
    {
        string key=Key(type);
        foreach(var rule in rules)if(rule.key==key)return rule.allow;
        return !OnlyAllowed&&policy.Allows(type);
    }
    public void Save(TagCompound tag)
    {
        var list=new List<TagCompound>();foreach(var rule in rules)list.Add(new TagCompound{{"key",rule.key},{"allow",rule.allow}});
        tag["oreRulesV1"]=list;tag["oreOnlyAllowed"]=OnlyAllowed;
    }
    public void Load(TagCompound tag)
    {
        Clear();if(tag.ContainsKey("oreRulesV1"))foreach(var r in tag.GetList<TagCompound>("oreRulesV1"))Set(r.GetString("key"),r.GetBool("allow"));
        OnlyAllowed=tag.GetBool("oreOnlyAllowed");Revision++;
    }
}
internal sealed class FamiliarExploration
{
    internal const int GuideDuration=60*30;
    private int darkTimer,dangerTimer,guideTimer;
    private Vector2 darkPoint;
    private float lastDistance;
    private Point? guided;
    private int trend;
    public string GuidanceLabel=>FamiliarText.Get(trend>0?"GuideWarmer":trend<0?"GuideColder":"GuideSteady");
    public void ClearLight(){darkTimer=0;}
    public Vector2 LightTarget(FamiliarPlayer data)
    {
        var owner=data.Player;Vector2 center=owner.Center;
        switch(data.LightStyle)
        {
            case FamiliarLightStyle.Player:return center+new Vector2(owner.direction*28,-28);
            case FamiliarLightStyle.Point:return data.LightPoint;
            case FamiliarLightStyle.Dark:
                if(darkTimer--<=0 || owner.Distance(darkPoint)>480)
                {
                    darkTimer=89;darkPoint=center+new Vector2(owner.direction*24,-28);
                    float best=.55f;
                    // A fixed small grid, at most 48 samples per 90 ticks. Use a lit
                    // traversable candidate rather than arbitrary black tiles inside rock.
                    for(int dx=-5;dx<=5;dx+=2)for(int dy=-3;dy<=3;dy+=2)
                    {
                        Vector2 point=center+new Vector2(dx*64,dy*64);
                        Point tile=point.ToTileCoordinates();
                        if(!WorldGen.InWorld(tile.X,tile.Y,5) || Collision.SolidCollision(point-new Vector2(18,12),36,24) || !Collision.CanHitLine(center,1,1,point,1,1))continue;
                        var t=Main.tile[tile.X,tile.Y];if(t.LiquidAmount>0)continue;
                        Color c=Lighting.GetColor(tile.X,tile.Y);float darkness=(c.R+c.G+c.B)/(3f*255f)+Vector2.Distance(center,point)/2800f;
                        if(darkness<best){best=darkness;darkPoint=point;}
                    }
                }
                return darkPoint;
            default:
                Vector2 delta=Main.MouseWorld-center;
                if(delta.LengthSquared()>480*480)delta=Vector2.Normalize(delta)*480;
                return center+delta;
        }
    }
    public void Danger(FamiliarPet pet,FamiliarPlayer data,bool boss)
    {
        if(!data.DangerWarnings||boss||--dangerTimer>0)return;
        dangerTimer=30;var owner=data.Player;
        foreach(var npc in Main.ActiveNPCs)
        {
            if(npc.friendly || npc.damage<=0 || npc.dontTakeDamage || npc.Distance(owner.Center)>240)continue;
            // No x-ray danger spam: only approaching or currently visible hostiles.
            if(!Collision.CanHitLine(owner.position,owner.width,owner.height,npc.position,npc.width,npc.height))continue;
            if(npc.Distance(owner.Center)>100 && Vector2.Dot(npc.velocity,owner.Center-npc.Center)<=0)continue;
            pet.Warn();pet.Say(FamiliarSpeech.Danger);dangerTimer=720;return;
        }
    }
    public bool Guide(FamiliarPet pet,FamiliarPlayer data,Point? point,bool active)
    {
        if(!active||!point.HasValue){guided=null;trend=0;return false;}
        float dist=data.Player.Distance(point.Value.ToVector2()*16+new Vector2(8,8));
        if(guided!=point){guided=point;guideTimer=59;lastDistance=dist;trend=0;}
        if(dist>640)return true;
        if(dist<48)
        {if(data.Guidance)pet.Say(FamiliarSpeech.NearFind);return true;}
        if(--guideTimer>0)return false;
        guideTimer=59;float delta=lastDistance-dist;lastDistance=dist;
        int next=delta>40?1:delta< -40?-1:0;
        if(data.Guidance && next!=0 && trend!=next)pet.Say(next>0?FamiliarSpeech.Warmer:FamiliarSpeech.Colder);
        trend=next;return false;
    }
}
