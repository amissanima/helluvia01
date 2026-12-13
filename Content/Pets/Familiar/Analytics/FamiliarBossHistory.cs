using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Pets.Familiar;

// NPC slot indices are reused. The spawn token identifies a particular boss instance.
public sealed class FamiliarBossIdentity : GlobalNPC
{
    private static long next;
    public override bool InstancePerEntity=>true;
    internal long Token {get;private set;}
    public override void OnSpawn(NPC npc,IEntitySource source)=>Token=++next;
    public override void OnKill(NPC npc)
    {
        if(Main.netMode==NetmodeID.SinglePlayer)
            Main.LocalPlayer.GetModPlayer<FamiliarPlayer>().Bosses.Confirm(Token);
    }
}
public sealed class FamiliarPotionCounter : GlobalItem
{
    public override void OnConsumeItem(Item item,Player player)
    {
        if(Main.netMode==NetmodeID.SinglePlayer && player.whoAmI==Main.myPlayer && item.consumable && (item.healLife>0 || item.healMana>0 || (item.buffType>0 && item.buffTime>0 && item.type<ItemID.Sets.IsFood.Length && !ItemID.Sets.IsFood[item.type])))
            player.GetModPlayer<FamiliarPlayer>().Bosses.Potion();
    }
}
internal sealed record FamiliarBossResult(string Key,string Name,int Outcome,int Ticks,long Damage,long Taken,int Hits,int HurtHits,int Potions,int SafeTicks,float Peak,int WorldMode)
{
    public float Dps=>Damage*60f/Math.Max(1,Ticks);
    public string Summary=>FamiliarText.Get("BossSummary",Name,FamiliarText.Get(Outcome==1?"BossWin":Outcome==2?"BossDeath":"BossEnded"),Ticks/60);
    public TagCompound Save()=>new(){{"key",Key},{"name",Name},{"outcome",Outcome},{"ticks",Ticks},{"damage",Damage},{"taken",Taken},{"hits",Hits},{"hurtHits",HurtHits},{"potions",Potions},{"safe",SafeTicks},{"peak",Peak},{"worldMode",WorldMode}};
    public static FamiliarBossResult Load(TagCompound t)=>new(t.GetString("key"),t.GetString("name"),Math.Clamp(t.GetInt("outcome"),0,2),Math.Max(1,t.GetInt("ticks")),Math.Max(0,t.GetLong("damage")),Math.Max(0,t.GetLong("taken")),Math.Max(0,t.GetInt("hits")),Math.Max(0,t.GetInt("hurtHits")),Math.Max(0,t.GetInt("potions")),Math.Max(0,t.GetInt("safe")),Math.Max(0,t.GetFloat("peak")),Math.Clamp(t.GetInt("worldMode"),0,2));
}
// Tracks a nearby encounter as a group, not every segment of a worm as a separate boss.
// No "win" is inferred solely from disappearance. Unconfirmed/despawned fights are neutral.
internal sealed class FamiliarBossHistory
{
    private const int MaxHistory=24, Grace=120, Range=2400;
    private readonly List<FamiliarBossResult> history=new();
    private readonly Dictionary<long,(string key,string name)> seen=new();
    private readonly HashSet<long> confirmed=new();
    private ulong start,lastSeen,lastHurt;
    private long damage,taken;
    private int hits,hurtHits,potions,safeTicks,worldMode;
    private bool presentLastTick;
    private readonly FamiliarCombat window=new();
    public IReadOnlyList<FamiliarBossResult> History=>history;
    public bool Active {get;private set;}
    private static bool IsBoss(NPC n)=>n.active && !n.friendly && (n.boss || n.type==NPCID.EaterofWorldsHead) && (n.realLife<0 || n.realLife==n.whoAmI);
    private static int Elapsed(ulong a,ulong b)=>(int)Math.Min((ulong)int.MaxValue,a>=b?a-b:0);
    public FamiliarBossResult Tick(Player owner,bool petActive)
    {
        if(Main.netMode!=NetmodeID.SinglePlayer)return null;
        ulong now=Main.GameUpdateCount;
        if(Active && owner.dead)return Finish(2,now);
        if(!petActive){if(Active)return Finish(0,now);return null;}
        bool present=false;
        foreach(var npc in Main.ActiveNPCs)
        {
            if(!IsBoss(npc))continue;
            long token=npc.GetGlobalNPC<FamiliarBossIdentity>().Token;
            // Avoid pulling unrelated distant bosses into the same attempt.
            if(!seen.ContainsKey(token) && npc.Distance(owner.Center)>Range)continue;
            if(!Active){Active=true;start=lastSeen=lastHurt=now;damage=taken=0;hits=hurtHits=potions=safeTicks=0;worldMode=Main.masterMode?2:Main.expertMode?1:0;window.Reset();}
            if(npc.Distance(owner.Center)>Range*1.5f)continue;
            present=true;lastSeen=now;
            if(token!=0 && !seen.ContainsKey(token))seen[token]=(npc.ModNPC?.FullName??NPCID.Search.GetName(npc.type),npc.TypeName);
        }
        presentLastTick=present;
        if(Active)window.Tick();
        if(Active && !present && now-lastSeen>=Grace)
            return Finish(seen.Count>0 && seen.Keys.All(confirmed.Contains)?1:0,lastSeen);
        return null;
    }
    public void Confirm(long token){if(Active && seen.ContainsKey(token)){confirmed.Add(token);lastSeen=Main.GameUpdateCount;}}
    public void Hit(int amount){if(Active&&presentLastTick){damage+=amount;hits++;window.Hit(amount,false);}}
    public void Hurt(int amount)
    {
        if(!Active||!presentLastTick)return;
        ulong now=Main.GameUpdateCount;safeTicks=Math.Max(safeTicks,Elapsed(now,lastHurt));lastHurt=now;taken+=amount;hurtHits++;
    }
    public void Potion(){if(Active&&presentLastTick)potions++;}
    public FamiliarBossResult Finish(int outcome,ulong end)
    {
        if(!Active)return null;
        safeTicks=Math.Max(safeTicks,Elapsed(end,lastHurt));
        string key=string.Join("+",seen.Values.Select(x=>x.key).Distinct().OrderBy(x=>x,StringComparer.Ordinal));
        string name=string.Join(" + ",seen.Values.Select(x=>x.name).Distinct());
        var result=new FamiliarBossResult(key,name,outcome,Math.Max(1,Elapsed(end,start)),damage,taken,hits,hurtHits,potions,safeTicks,window.Peak,worldMode);
        history.Insert(0,result);if(history.Count>MaxHistory)history.RemoveAt(MaxHistory);
        ResetAttempt();return result;
    }
    public FamiliarBossResult Previous(FamiliarBossResult r)=>r==null?null:history.SkipWhile(x=>x!=r).Skip(1).FirstOrDefault(x=>x.Key==r.Key && x.WorldMode==r.WorldMode);
    public string Compare(FamiliarBossResult r)
    {
        var p=Previous(r);if(p==null)return FamiliarText.Get("BossNoPrevious");
        return FamiliarText.Get("BossComparison",(r.Ticks-p.Ticks)/60f,r.Dps-p.Dps,r.Taken-p.Taken,(r.SafeTicks-p.SafeTicks)/60f);
    }
    public void ResetAttempt(){Active=false;presentLastTick=false;seen.Clear();confirmed.Clear();}
    public List<TagCompound> Save()=>history.Select(x=>x.Save()).ToList();
    public void Load(IList<TagCompound> data){ResetAttempt();history.Clear();foreach(var tag in data.Take(MaxHistory))history.Add(FamiliarBossResult.Load(tag));}
}
