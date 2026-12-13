using System;
using System.Collections.Generic;
using Terraria;

namespace helluvia01.Content.Pets.Familiar;

internal sealed record FamiliarTestResult(string Weapon,string Target,int TargetDefense,int TargetTypes,bool MixedWeapon,
    int Seconds,long Damage,long Taken,int Hits,int Critical, FamiliarBuildSnapshot Build,bool BuildChanged,string[] Sources)
{
    public float Dps=>Damage/(float)Seconds;
    public string Summary=>FamiliarText.Get("TestResult",Seconds,Weapon,(long)Dps,Damage);
}

// A timed whole-build test, not a claim that every hit came from the held weapon.
// Minions, accessories, secondary projectiles and modded effects count if they
// reach the existing player hit hook. Conditions are displayed alongside results.
internal sealed class FamiliarTimedTests
{
    internal Action<string> Log;
    public FamiliarTestResult Latest {get;private set;}
    public FamiliarTestResult Previous {get;private set;}
    public bool Active {get;private set;}
    private ulong end;
    private int seconds,weaponType,weaponPrefix,hits,crits,defense;
    private long damage,taken;
    private string weapon,target;
    private bool mixed,buildChanged;
    private FamiliarBuildSnapshot build;
    private readonly FamiliarSourceBook sources=new();
    private ulong nextSnapshot;
    private readonly HashSet<int> targets=new();
    public int Remaining=>Active && Main.GameUpdateCount<end?(int)((end-Main.GameUpdateCount+59)/60):0;
    public bool Begin(Player player,int duration)
    {
        if(Active || duration<5 || duration>300 || player.dead)return false;
        seconds=duration;end=Main.GameUpdateCount+(ulong)(duration*60);
        var held=player.HeldItem;weapon=held.IsAir?FamiliarText.Get("EmptyHand"):held.AffixName();
        weaponType=held.type;weaponPrefix=held.prefix;target="";defense=0;mixed=false;
        damage=taken=0;hits=crits=0;targets.Clear();sources.Clear();build=FamiliarBuildSnapshot.Capture(player);buildChanged=false;nextSnapshot=Main.GameUpdateCount+30;Active=true;Log?.Invoke(FamiliarText.Get("TestStarted",duration));return true;
    }
    private void CheckWeapon(Player player)
    {if(player.HeldItem.type!=weaponType || player.HeldItem.prefix!=weaponPrefix)mixed=true;}
    public bool Tick(Player player)
    {
        if(!Active)return false;
        if(Main.GameUpdateCount<end){CheckWeapon(player);if(Main.GameUpdateCount>=nextSnapshot){nextSnapshot=Main.GameUpdateCount+30;buildChanged|=FamiliarBuildSnapshot.Capture(player)!=build;}return false;}
        CheckWeapon(player);buildChanged|=FamiliarBuildSnapshot.Capture(player)!=build;
        Active=false;Previous=Latest;
        Latest=new FamiliarTestResult(weapon,target,defense,targets.Count,mixed,seconds,damage,taken,hits,crits,build,buildChanged,sources.Top(6));
        Log?.Invoke(Latest.Summary);return true;
    }
    public void Hit(Player player,NPC npc,int amount,bool crit)
    {
        if(!Active || Main.GameUpdateCount>=end)return;
        CheckWeapon(player);damage+=amount;hits++;if(crit)crits++;
        if(targets.Count==0){target=npc.TypeName;defense=npc.defense;}
        targets.Add(npc.type);
    }
    public void Source(FamiliarDamageSource source,int amount){if(Active && Main.GameUpdateCount<end)sources.Add(source,amount);}
    public string Conditions()=>Latest==null||Previous==null?"":FamiliarText.Get(Latest.Build!=Previous.Build||Latest.BuildChanged||Previous.BuildChanged||Latest.Target!=Previous.Target||Latest.TargetDefense!=Previous.TargetDefense||Latest.TargetTypes!=Previous.TargetTypes||Latest.Seconds!=Previous.Seconds||Latest.MixedWeapon||Previous.MixedWeapon?"ConditionsDiffer":"ConditionsSimilar");
    public void Hurt(int amount){if(Active && Main.GameUpdateCount<end)taken+=amount;}
    public bool Cancel(){bool was=Active;Active=false;if(was)Log?.Invoke(FamiliarText.Get("TestCancelled"));return was;}
    public void Clear(){Cancel();Latest=Previous=null;targets.Clear();}
    public string Comparison()
    {
        if(Latest==null || Previous==null)return FamiliarText.Get("NeedTwoTests");
        if(Previous.Dps<=0)return FamiliarText.Get("ComparisonZero",(long)Previous.Dps,(long)Latest.Dps);
        float change=(Latest.Dps-Previous.Dps)/Previous.Dps*100;
        return FamiliarText.Get("Comparison",(long)Previous.Dps,(long)Latest.Dps,change);
    }
}
