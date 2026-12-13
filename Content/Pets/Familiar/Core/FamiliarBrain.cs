using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Pets.Familiar;

// Task selection is separate from movement and animation. Only the local pet owner
// selects visual tasks; all world/inventory mutations are explicitly SP-gated.
internal sealed class FamiliarBrain
{
    public FamiliarTask Task {get;private set;}
    public Vector2 Target {get;private set;}
    public int CarryType {get;private set;}
    private Point destination;
    private int bagSlot=-1, age, cooldown;
    private Item depositItem;
    private readonly FamiliarSensor sensor=new();
    private readonly FamiliarLoot loot=new();
    private readonly FamiliarExploration exploration=new();
    internal string GuidanceLabel=>exploration.GuidanceLabel;
    internal void ResetLight()=>exploration.ClearLight();
    internal bool DiscoveryIsChest=>discoveryChest;
    private int investigateTicks;
    public Point? Discovery {get;private set;}
    public int DiscoveryTicks {get;private set;}
    public bool BossActive {get;private set;}
    private int bossScan;
    private bool discoveryChest;
    public void CancelJob()
    {
        loot.Cancel();Task=FamiliarTask.Follow;CarryType=0;bagSlot=-1;depositItem=null;age=0;investigateTicks=0;cooldown=60;
    }
    public void Step(FamiliarPet pet,FamiliarPlayer data)
    {
        Player owner=data.Player; Projectile p=pet.Projectile;
        if(cooldown>0)cooldown--;
        if(DiscoveryTicks>0)DiscoveryTicks--;
        if(Discovery.HasValue && DiscoveryTicks==0){Discovery=null;investigateTicks=0;}
        if(Discovery.HasValue && (!(discoveryChest?data.SearchChests:data.SearchOre) || !FamiliarSensor.IsTarget(Discovery.Value,discoveryChest)))
        {Discovery=null;DiscoveryTicks=0;investigateTicks=0;if(Task==FamiliarTask.Investigate)Set(FamiliarTask.Follow);}
        if(bossScan--<=0)
        {
            bossScan=29; BossActive=false;
            foreach(var npc in Main.ActiveNPCs) if((npc.boss || npc.type==NPCID.EaterofWorldsHead) && !npc.friendly && npc.Distance(owner.Center)<4000){BossActive=true;break;}
        }
        bool combat=BossActive||data.Bosses.Active;
        bool workAllowed=FamiliarActivity.MayWork(data,combat);
        if(combat || p.Distance(owner.Center)>FamiliarSettings.WorkRange+160)
        {
            if(!combat)data.StayMode=false;
            data.SortingRequested=false;data.SortAnchor=null;data.Work.Cancel();
            if(Task!=FamiliarTask.Follow)CancelJob();return;
        }
        // Paused game, menus or text entry must never cause a transfer. Cancel only
        // pending jobs; cargo and supply slots remain owned by the player.
        if(!FamiliarActivity.WorldInput || pet.MemeTicks>0)
        {
            data.SortingRequested=false;data.SortAnchor=null;data.Work.Cancel();
            if(Task!=FamiliarTask.Follow)CancelJob();return;
        }
        data.Work.CheckAim(data);
        if(!BossActive && !Main.playerInventory && !data.JournalOpen)
        {
            exploration.Danger(pet,data,false);
            bool relevant=!Discovery.HasValue || discoveryChest || Main.GameUpdateCount%30!=0 || data.OreRules.Allows(Main.tile[Discovery.Value.X,Discovery.Value.Y].TileType,FamiliarOrePolicy.For(owner));
            if(!relevant || exploration.Guide(pet,data,Discovery,DiscoveryTicks>0))
            {Discovery=null;DiscoveryTicks=0;investigateTicks=0;}
        }
        if(data.SortingRequested && data.SortAnchor.HasValue && workAllowed)
        {
            data.Work.Cancel();
            if(Task!=FamiliarTask.Sort || destination!=data.SortAnchor.Value)
            {
                destination=data.SortAnchor.Value; Set(FamiliarTask.Sort); age=0; CarryType=0;
                if(pet.IsManul)pet.Say(FamiliarSpeech.ManulSorting,true);
            }
            int id=FamiliarStorage.At(destination);
            if(id<0 || owner.Distance(FamiliarStorage.Center(id))>FamiliarSettings.WorkRange || ++age>FamiliarSettings.TaskTimeout ||
                owner.chest < -1 || (owner.chest>=0 && owner.chest!=id))
            {data.SortingRequested=false;data.SortAnchor=null;Set(FamiliarTask.Follow);pet.Say(FamiliarSpeech.Cancelled);return;}
            Target=FamiliarStorage.Center(id)-Vector2.UnitY*16;
            if(p.Distance(Target)<FamiliarSettings.WorkReach && Main.mouseItem.IsAir && !Main.editChest)
            {
                if(FamiliarStorage.Sort(data,destination,out _,out _)){pet.Say(FamiliarSpeech.Sorted);pet.Joy();}
                else pet.Say(FamiliarSpeech.Cancelled);
                data.SortingRequested=false;data.SortAnchor=null; Set(FamiliarTask.Follow);cooldown=60;
            }
            return;
        }
        if(data.SortingRequested){data.SortingRequested=false;data.SortAnchor=null;pet.Say(FamiliarSpeech.Cancelled);}

        // Explicit requests outrank automatic collection/deposit and exploration.
        if(data.Work.Pending!=FamiliarWorkKind.None)
        {
            if(!workAllowed || !data.Work.Track(data,out var workTarget))
            {data.Work.Fail(pet);Set(FamiliarTask.Follow);return;}
            Set(FamiliarTask.Work);Target=workTarget;CarryType=data.Work.CarryType;
            if(data.Work.Arrived(p,Target)){data.Work.Finish(data,pet);Set(FamiliarTask.Follow);cooldown=60;}
            return;
        }
        if(Task==FamiliarTask.Work)Set(FamiliarTask.Follow);
        // Do not change the world or pursue loot while the player is choosing a site.
        if(data.Work.Aim!=FamiliarWorkKind.None){Set(FamiliarTask.Follow);return;}
        if(Task==FamiliarTask.Deposit)
        {
            int id=FamiliarStorage.At(destination);
            if(!workAllowed || data.Care.Autonomy==0 || !data.AutoDeposit || Main.playerInventory || owner.chest!=-1 || data.LightMode || data.StayMode ||
                id<0 || (uint)bagSlot>=(uint)data.Bag.Length || !ReferenceEquals(data.Bag[bagSlot],depositItem) || data.Bag[bagSlot].IsAir || data.Bag[bagSlot].favorited || owner.Distance(FamiliarStorage.Center(id))>FamiliarSettings.WorkRange || ++age>FamiliarSettings.TaskTimeout)
            {Set(FamiliarTask.Follow);cooldown=45;return;}
            Target=FamiliarStorage.Center(id)-Vector2.UnitY*16;
            if(p.Distance(Target)<FamiliarSettings.WorkReach)
            {
                int moved=FamiliarStorage.Deposit(data,bagSlot,destination);
                if(moved>0){pet.Joy();if(Array.TrueForAll(data.Bag,i=>i.IsAir))pet.Say(FamiliarSpeech.Deposited);}
                else pet.Say(FamiliarSpeech.Full);
                Set(FamiliarTask.Follow);cooldown=30;
            }
            return;
        }
        if(data.LightMode)
        {
            if(Main.playerInventory || owner.chest!=-1){Set(FamiliarTask.Follow);return;}
            if(data.LightStyle==FamiliarLightStyle.Point && owner.Distance(data.LightPoint)>480)
            {data.LightMode=false;Set(FamiliarTask.Follow);return;}
            Set(FamiliarTask.Light); Target=exploration.LightTarget(data); Scan(data,pet,false); return;
        }
        if(data.StayMode)
        {
            if(owner.Distance(data.StayPoint)>FamiliarSettings.WorkRange)data.StayMode=false;
            else {Set(FamiliarTask.Wait);Target=data.StayPoint;return;}
        }
        if(Main.GameUpdateCount<data.ManualPauseUntil || Main.playerInventory || owner.chest!=-1 || !Main.mouseItem.IsAir)
        {Set(FamiliarTask.Follow);return;}
        // Deliver in-transit cargo before starting another job; if full, let
        // existing deposit work free bag space. The cargo remains saved.
        bool lootWork=workAllowed && loot.Allowed(data);
        if(Task==FamiliarTask.Collect)
        {
            if(!lootWork || !loot.Track(data,out var pickup))
            {loot.Cancel();Set(FamiliarTask.Follow);return;}
            Target=pickup;
            if(p.Distance(Target)<FamiliarSettings.WorkReach)
            {
                if(loot.Take(data,pet)){Set(FamiliarTask.Deliver);CarryType=data.Care.Cargo.type;Target=owner.Center-new Vector2(0,12);}
                else {loot.Cancel();Set(FamiliarTask.Follow);}
            }
            return;
        }
        if(lootWork && loot.CanDeliver(data))
        {
            Set(FamiliarTask.Deliver);CarryType=data.Care.Cargo.type;Target=owner.Center-new Vector2(0,12);
            if(p.Distance(Target)<FamiliarSettings.WorkReach)
            {if(loot.Deliver(data)>0)pet.Say(FamiliarSpeech.Delivered);Set(FamiliarTask.Follow);}
            return;
        }
        if(Task==FamiliarTask.Deliver)Set(FamiliarTask.Follow);
        if(workAllowed && data.Care.Autonomy>0 && cooldown==0 && data.AutoDeposit && !Main.playerInventory && owner.chest==-1 && Main.mouseItem.IsAir)
        {
            // A base is any cluster of explicitly crafted familiar chests within 60 tiles.
            // Never scan chests while the bag is empty.
            bool hasItems=Array.Exists(data.Bag,i=>!i.IsAir);
            if(hasItems)
            {
                List<int> group=FamiliarStorage.Nearby(owner.Center);
                for(int slot=0;slot<data.Bag.Length;slot++)
                {
                    if(data.Bag[slot].IsAir || data.Bag[slot].favorited)continue;
                    int id=FamiliarStorage.ChooseDeposit(group,data.Bag[slot]);
                    if(id<0)continue;
                    Set(FamiliarTask.Deposit); bagSlot=slot;depositItem=data.Bag[slot]; destination=FamiliarStorage.Coordinates(id);
                    CarryType=data.Bag[slot].type; Target=FamiliarStorage.Center(id)-Vector2.UnitY*16;return;
                }
                if(group.Count>0)pet.Say(FamiliarSpeech.Full);
                cooldown=180;
            }
            else cooldown=45;
        }
        if(lootWork && loot.Find(data,out var lootTarget)){Set(FamiliarTask.Collect);Target=lootTarget;return;}
        if(workAllowed && data.Work.TryAuto(data) && data.Work.Track(data,out var autoTarget))
        {Set(FamiliarTask.Work);Target=autoTarget;CarryType=data.Work.CarryType;return;}
        if(Task==FamiliarTask.Investigate && investigateTicks>0 && Discovery.HasValue && owner.Distance(Discovery.Value.ToVector2()*16)<400)
        {
            investigateTicks--; Target=Discovery.Value.ToVector2()*16+new Vector2(8,-16);return;
        }
        if(data.Habits.TryRest(data,pet,out var rest))
        {if(Task!=FamiliarTask.Rest)pet.Say(FamiliarSpeech.Rest);Set(FamiliarTask.Rest);Target=rest;return;}
        Set(FamiliarTask.Follow);
        Scan(data,pet,true);
    }
    private void Scan(FamiliarPlayer data,FamiliarPet pet,bool canInvestigate)
    {
        if((data.Care.Autonomy==0 && !data.LightMode) || (!data.SearchOre && !data.SearchChests) || (!data.Player.ZoneDirtLayerHeight && !data.Player.ZoneRockLayerHeight && !data.Player.ZoneUnderworldHeight && !data.LightMode))return;
        if(sensor.Tick(data,out var tile,out bool chest))
        {
            Discovery=tile;discoveryChest=chest;DiscoveryTicks=FamiliarExploration.GuideDuration;data.Discoveries.Add(tile,chest);pet.Say(chest?FamiliarSpeech.FoundChest:FamiliarSpeech.FoundOre);
            if(canInvestigate && data.Player.velocity.LengthSquared()<4)
            {Set(FamiliarTask.Investigate);investigateTicks=90;Target=tile.ToVector2()*16+new Vector2(8,-16);}
        }
    }
    private void Set(FamiliarTask task)
    {
        if(Task==task)return;
        if(Task==FamiliarTask.Collect)loot.Cancel();
        Task=task;age=0;CarryType=0;bagSlot=-1;depositItem=null;
    }
}
