using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Pets.Familiar;

internal enum FamiliarWorkKind : byte { None, Torch, Plant, Deliver, Garden, Fetch, FetchReturn }

// A separate supply inventory: never drained by auto-deposit or ground loot.
// A job references a slot, not a copied stack. Revalidate at the point of use.
internal sealed class FamiliarWork
{
    public const int TorchSlot=0, SeedSlot=1, BuildingSlot=2, SupplyCount=3;
    private const float Range=16*16;
    private const ulong AimTimeout=600, JobTimeout=360, AutoInterval=1200;
    public Item[] Supplies=FamiliarInventory.Empty(SupplyCount);
    public bool AutoTorch;
    // The garden is deliberately session-local: never apply old world coordinates in a different world.
    public Point? GardenAnchor {get;private set;}
    public bool AutoGarden;
    private ulong nextGarden;
    public Item FetchSample {get;private set;}=new Item();
    private int fetchSlot=-1;
    private Point fetchChest;
    public void ClearGarden(){AutoGarden=false;GardenAnchor=null;if(Pending==FamiliarWorkKind.Plant&&automatic)Cancel();}
    public bool SetFetchSample(Item item)
    {
        if(!item.IsAir&&!Accept(BuildingSlot,item))return false;
        if(Pending is FamiliarWorkKind.Fetch or FamiliarWorkKind.FetchReturn)Cancel();
        FetchSample=item.IsAir?new Item():item.Clone();
        if(!FetchSample.IsAir){FetchSample.stack=1;FetchSample.favorited=false;}return true;
    }
    public FamiliarWorkKind Aim {get;private set;}
    public FamiliarWorkKind Pending {get;private set;}
    public Point Tile {get;private set;}
    private bool ready, automatic;
    private ulong expires, nextScan, nextTorch;
    private Item expected;
    private int expectedType, arrivedTicks;
    private int Slot=>Pending==FamiliarWorkKind.Torch?TorchSlot:Pending==FamiliarWorkKind.Plant?SeedSlot:BuildingSlot;
    public int CarryType=>Pending==FamiliarWorkKind.None?0:Pending==FamiliarWorkKind.Fetch?0:Supplies[Slot].type;
    public bool Manual=>Pending!=FamiliarWorkKind.None&&!automatic;
    public static bool Accept(int slot,Item item)
    {
        if(item.IsAir)return true;
        if(item.favorited || item.stack<=0 || item.maxStack<=1)return false;
        return slot switch {
            TorchSlot=>item.type==ItemID.Torch && item.createTile==TileID.Torches,
            SeedSlot=>item.ModItem==null && item.createTile==TileID.ImmatureHerbs && item.placeStyle>=0 && item.placeStyle<=6,
            BuildingSlot=>item.createTile>=0 || item.createWall>=0,
            _=>false
        };
    }
    private static bool CanRequest(FamiliarPlayer data)=>Main.netMode==NetmodeID.SinglePlayer && data.ActivePet is {} pet && pet.MemeTicks==0 && !pet.Brain.BossActive && !data.Bosses.Active && !data.Player.dead && data.Player.chest==-1 && Main.mouseItem.IsAir;
    private static bool CanRun(FamiliarPlayer data)=>CanRequest(data)&&!Main.playerInventory&&!data.JournalOpen&&!data.LightMode&&!data.StayMode&&!data.SortingRequested&&!data.Player.lavaWet && Main.hasFocus && !Main.blockInput && !Main.mapFullscreen && !Main.ingameOptionsWindow;
    private static Vector2 Center(Point t)=>t.ToVector2()*16+new Vector2(8,8);
    private static bool HasSupply(Item item,int slot)=>!item.IsAir&&Accept(slot,item);
    private void Message(string key)=>Main.NewText(FamiliarText.Get(key),Color.Wheat);
    public void Cancel(){Aim=Pending=FamiliarWorkKind.None;ready=false;expected=null;expectedType=arrivedTicks=0;automatic=false;fetchSlot=-1;}
    public void ResetSession(){Cancel();nextScan=nextTorch=nextGarden=0;ClearGarden();FetchSample=new Item();}
    public void Save(TagCompound tag)
    {
        tag["familiarWorkV1"]=new TagCompound{{"supplies",FamiliarInventory.Save(Supplies)},{"autoTorch",AutoTorch}};
    }
    public void Load(TagCompound tag)
    {
        if(!tag.ContainsKey("familiarWorkV1"))return;
        var saved=tag.GetCompound("familiarWorkV1");Supplies=FamiliarInventory.Load(saved,"supplies",SupplyCount);AutoTorch=saved.GetBool("autoTorch");
    }
    private void Interrupt(FamiliarPlayer data)
    {
        data.ActivePet?.CancelJob();Cancel();data.LightMode=data.StayMode=data.SortingRequested=false;data.SortAnchor=null;
        data.JournalOpen=false;Main.playerInventory=false;Recipe.FindRecipes();
    }
    public bool Arm(FamiliarPlayer data,FamiliarWorkKind kind)
    {
        if(!CanRequest(data) || kind is not (FamiliarWorkKind.Torch or FamiliarWorkKind.Plant or FamiliarWorkKind.Garden)){Message("WorkUnavailable");return false;}
        int slot=kind==FamiliarWorkKind.Torch?TorchSlot:SeedSlot;
        if(kind!=FamiliarWorkKind.Garden&&!HasSupply(Supplies[slot],slot)){Message("WorkNoSupply");return false;}
        Interrupt(data);Aim=kind;expires=Main.GameUpdateCount+AimTimeout;ready=false;Message(kind==FamiliarWorkKind.Garden?"GardenAim":"WorkAim");return true;
    }
    // Returns true only for the actual world click that must not use a held tool.
    public void CheckAim(FamiliarPlayer data)
    {if(Aim!=FamiliarWorkKind.None && (!CanRun(data)||Main.GameUpdateCount>=expires))Cancel();}
    public bool HandleAim(FamiliarPlayer data,bool left,bool right,bool leftEdge,bool rightEdge)
    {
        if(Aim==FamiliarWorkKind.None)return false;
        if(!CanRun(data)||Main.GameUpdateCount>=expires){Cancel();return false;}
        if(!left&&!right)ready=true;
        if(!ready)return false;
        if(rightEdge){Cancel();Message("WorkCancelled");return true;}
        if(!leftEdge||data.Player.mouseInterface)return false;
        var kind=Aim;Point point=Main.MouseWorld.ToTileCoordinates();Cancel();
        if(kind==FamiliarWorkKind.Garden)
        {
            if(!GardenSite(data,point)){Message("GardenInvalid");return true;}
            GardenAnchor=point;AutoGarden=true;Message("GardenMarked");return true;
        }
        if(!ValidSite(data,point,kind,false)){Message("WorkBadSite");return true;}
        Queue(kind,point,false);return true;
    }
    public bool RequestDelivery(FamiliarPlayer data)
    {
        if(!CanRequest(data)){Message("WorkUnavailable");return false;}
        var item=Supplies[BuildingSlot];
        if(!HasSupply(item,BuildingSlot)){Message("WorkNoSupply");return false;}
        if(FamiliarInventory.Matches(item,data.Filters)&&data.AutoCollect){Message("WorkFilterConflict");return false;}
        if(!FamiliarInventory.CanFit(item,data.Player.inventory,true,10,50,true)){Message("WorkNoRoom");return false;}
        Interrupt(data);Queue(FamiliarWorkKind.Deliver,default,false);Message("WorkDeliverQueued");return true;
    }
    private static bool GardenSite(FamiliarPlayer data,Point point)
    {
        if(!WorldGen.InWorld(point.X,point.Y,10)||data.Player.Distance(Center(point))>Range)return false;
        var floor=Main.tile[point.X,point.Y+1];
        return floor.HasTile&&!floor.IsActuated&&floor.TileType==TileID.PlanterBox;
    }
    private bool InGarden(FamiliarPlayer data,Point point)
    {
        if(!GardenAnchor.HasValue||!AutoGarden||data.Care.Autonomy==0)return false;
        var anchor=GardenAnchor.Value;
        if(point.Y!=anchor.Y||Math.Abs(point.X-anchor.X)>3)return false;
        for(int x=Math.Min(anchor.X,point.X);x<=Math.Max(anchor.X,point.X);x++)
            if(!GardenSite(data,new Point(x,point.Y)))return false;
        return true;
    }
    private bool TryGarden(FamiliarPlayer data)
    {
        if(!AutoGarden||!GardenAnchor.HasValue||data.Care.Autonomy==0||Main.GameUpdateCount<nextGarden||!HasSupply(Supplies[SeedSlot],SeedSlot))return false;
        nextGarden=Main.GameUpdateCount+600;
        var a=GardenAnchor.Value;
        for(int d=0;d<=3;d++)for(int sign=-1;sign<=1;sign+=2)
        {
            if(d==0&&sign==1)continue;
            Point point=new(a.X+d*sign,a.Y);
            if(InGarden(data,point)&&ValidSite(data,point,FamiliarWorkKind.Plant,false))
            {Queue(FamiliarWorkKind.Plant,point,true);return true;}
        }
        return false;
    }
    private bool FetchMatches(Item item)=>!FetchSample.IsAir&&item!=null&&!item.IsAir&&Accept(BuildingSlot,item)&&item.type==FetchSample.type&&item.prefix==FetchSample.prefix&&ItemLoader.CanStack(FetchSample,item);
    private int FetchCapacity(Item source)
    {
        var dest=Supplies[BuildingSlot];
        if(dest.IsAir)return Math.Min(100,source.stack);
        return FamiliarInventory.Compatible(dest,source)?Math.Min(100,Math.Min(source.stack,dest.maxStack-dest.stack)):0;
    }
    public bool RequestFetch(FamiliarPlayer data)
    {
        if(!CanRequest(data)||FetchSample.IsAir){Message("FetchNoSample");return false;}
        foreach(int id in FamiliarStorage.Nearby(data.Player.Center))
        {
            if(!FamiliarStorage.IsSpecial(id))continue;
            var items=Main.chest[id].item;
            for(int i=0;i<items.Length;i++)
            {
                var source=items[i];
                if(!FetchMatches(source)||FetchCapacity(source)<=0)continue;
                Point pos=FamiliarStorage.Coordinates(id);
                Interrupt(data);Pending=FamiliarWorkKind.Fetch;fetchChest=pos;fetchSlot=i;expected=source;expectedType=source.type;arrivedTicks=0;expires=Main.GameUpdateCount+JobTimeout;
                Message("FetchQueued");return true;
            }
        }
        Message("FetchMissing");return false;
    }
    private bool FetchTarget(FamiliarPlayer data,out int id,out Vector2 target)
    {
        id=FamiliarStorage.At(fetchChest);target=default;
        if(id<0||fetchSlot<0||fetchSlot>=Main.chest[id].item.Length)return false;
        var source=Main.chest[id].item[fetchSlot];
        if(!ReferenceEquals(source,expected)||!FetchMatches(source)||FetchCapacity(source)<=0)return false;
        target=FamiliarStorage.Center(id)-Vector2.UnitY*16;
        return data.Player.Distance(target)<=FamiliarSettings.WorkRange;
    }
    private void Queue(FamiliarWorkKind kind,Point point,bool auto)
    {
        Aim=FamiliarWorkKind.None;Pending=kind;Tile=point;automatic=auto;
        expected=Supplies[Slot];expectedType=expected.type;arrivedTicks=0;expires=Main.GameUpdateCount+JobTimeout;
    }
    private static bool Natural(ushort t)=>t is TileID.Dirt or TileID.Stone or TileID.Mud or TileID.Grass;
    private static bool HasTorchNear(Point point)
    {
        for(int x=point.X-8;x<=point.X+8;x++)for(int y=point.Y-8;y<=point.Y+8;y++)
        {if(!WorldGen.InWorld(x,y,2))continue;var t=Main.tile[x,y];if(t.HasTile&&t.TileType==TileID.Torches)return true;}
        return false;
    }
    private static bool ValidSite(FamiliarPlayer data,Point point,FamiliarWorkKind kind,bool auto,bool checkNearby=true)
    {
        if(!WorldGen.InWorld(point.X,point.Y,10) || data.Player.Distance(Center(point))>Range)return false;
        var t=Main.tile[point.X,point.Y];
        if(t.HasTile || t.LiquidAmount!=0 || t.HasActuator || t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire)return false;
        if(!Collision.CanHitLine(data.Player.Center,1,1,Center(point),1,1))return false;
        var floor=Main.tile[point.X,point.Y+1];
        if(!floor.HasTile || floor.IsActuated || floor.BlockType!=BlockType.Solid)return false;
        if(kind==FamiliarWorkKind.Plant)
        {
            // Vanilla PlaceTile validates which herb can grow on which substrate.
            return floor.TileType is TileID.Dirt or TileID.Grass or TileID.Mud or TileID.JungleGrass or TileID.CorruptGrass or TileID.CrimsonGrass or TileID.Sand or TileID.Ebonsand or TileID.Crimsand or TileID.Pearlsand or TileID.Ebonstone or TileID.Crimstone or TileID.SnowBlock or TileID.IceBlock or TileID.Ash or TileID.ClayPot or TileID.PlanterBox;
        }
        if(!WorldGen.SolidTile(point.X,point.Y+1))return false;
        if(!auto)return true;
        if(!data.AutoTorchAllowed() || t.WallType!=0 || !Natural(floor.TileType))return false;
        Color c=Lighting.GetColor(point.X,point.Y);
        return Math.Max(c.R,Math.Max(c.G,c.B))<60 && (!checkNearby || !HasTorchNear(point));
    }
    public bool TryAuto(FamiliarPlayer data)
    {
        ulong now=Main.GameUpdateCount;
        if(Pending!=FamiliarWorkKind.None||Aim!=FamiliarWorkKind.None||now<nextScan||Main.drawingPlayerChat||!CanRun(data))return false;
        if(TryGarden(data))return true;
        if(now<nextTorch||!data.AutoTorchAllowed()||!HasSupply(Supplies[TorchSlot],TorchSlot))return false;
        nextScan=now+120;
        Point center=data.Player.Center.ToTileCoordinates();Point best=default;float score=float.MaxValue;
        // Bounded near-player search. Skip backgrounds, constructed floors, liquids and occupied cells.
        for(int x=center.X-7;x<=center.X+7;x++)for(int y=center.Y-4;y<=center.Y+5;y++)
        {
            Point candidate=new(x,y);
            float distance=Vector2.DistanceSquared(data.Player.Center,Center(candidate));
            if(distance<24*24||distance>=score||!ValidSite(data,candidate,FamiliarWorkKind.Torch,true))continue;
            score=distance;best=candidate;
        }
        if(score==float.MaxValue)return false;
        nextTorch=now+AutoInterval;Queue(FamiliarWorkKind.Torch,best,true);return true;
    }
    public bool Track(FamiliarPlayer data,out Vector2 target,bool final=false)
    {
        target=default;
        if(Pending==FamiliarWorkKind.None)return false;
        if(!CanRun(data)||Main.GameUpdateCount>=expires||(automatic&&data.Care.Autonomy==0))return false;
        if(Pending==FamiliarWorkKind.Fetch)return FetchTarget(data,out _,out target);
        if(!ReferenceEquals(expected,Supplies[Slot])||expected.type!=expectedType||!HasSupply(expected,Slot))return false;
        if(Pending==FamiliarWorkKind.FetchReturn){target=data.Player.Center-new Vector2(0,12);return true;}
        if(Pending==FamiliarWorkKind.Plant&&automatic&&!InGarden(data,Tile))return false;
        if(Pending==FamiliarWorkKind.Deliver)
        {
            if(data.AutoCollect&&FamiliarInventory.Matches(expected,data.Filters)||!FamiliarInventory.CanFit(expected,data.Player.inventory,true,10,50,true))return false;
            target=data.Player.Center-new Vector2(0,12);return true;
        }
        if(!ValidSite(data,Tile,Pending,automatic&&Pending==FamiliarWorkKind.Torch,final||Main.GameUpdateCount%15==0))return false;
        target=Center(Tile);return true;
    }
    public bool Arrived(Projectile pet,Vector2 target)
    {
        // A short visible pause with the item in the paws before doing the work.
        if(pet.Distance(target)>20){arrivedTicks=0;return false;}
        return ++arrivedTicks>=(Pending is FamiliarWorkKind.Deliver or FamiliarWorkKind.FetchReturn?10:18);
    }
    public void Finish(FamiliarPlayer data,FamiliarPet pet)
    {
        if(!Track(data,out var target,true)||pet.Projectile.Distance(target)>FamiliarSettings.WorkReach){Fail(pet);return;}
        var kind=Pending;bool manual=!automatic;
        if(kind==FamiliarWorkKind.Fetch)
        {
            if(!FetchTarget(data,out int id,out _)){Fail(pet);return;}
            var source=Main.chest[id].item[fetchSlot];var dest=Supplies[BuildingSlot];int amount=FetchCapacity(source);
            if(amount<=0){Fail(pet);return;}
            if(dest.IsAir)Supplies[BuildingSlot]=ItemLoader.TransferWithLimit(source,amount);
            else ItemLoader.StackItems(dest,source,out _,numToTransfer:amount);
            if(source.stack<=0)source.TurnToAir();
            // Commit the transfer to the saved supply slot before starting the return leg.
            // Cancellation/death on the way back cannot lose the fetched items.
            Recipe.FindRecipes();Pending=FamiliarWorkKind.FetchReturn;expected=Supplies[BuildingSlot];expectedType=expected.type;
            arrivedTicks=0;expires=Main.GameUpdateCount+JobTimeout;fetchSlot=-1;return;
        }
        if(kind==FamiliarWorkKind.FetchReturn)
        {
            Cancel();pet.Joy();pet.Say(FamiliarSpeech.WorkDelivered);Message("FetchDone");return;
        }
        if(kind==FamiliarWorkKind.Deliver)
        {
            int moved=FamiliarInventory.Transfer(ref Supplies[BuildingSlot],data.Player.inventory,true,10,50,true);
            if(moved>0){Recipe.FindRecipes();pet.Say(FamiliarSpeech.WorkDelivered);pet.Joy();}
            if(manual)Message(moved>0?"WorkDelivered":"WorkNoRoom");Cancel();return;
        }
        int slot=Slot;var item=Supplies[slot];int type=item.createTile,style=item.placeStyle;
        // Check the consume hook BEFORE placement; only consume after observing an actual tile.
        if(!ItemLoader.ConsumeItem(item,data.Player)||!Track(data,out _,true)){Fail(pet);return;}
        WorldGen.PlaceTile(Tile.X,Tile.Y,type,mute:false,forced:false,plr:data.Player.whoAmI,style:style);
        var placed=Main.tile[Tile.X,Tile.Y];
        if(!placed.HasTile||placed.TileType!=type){Fail(pet);return;}
        if(--item.stack<=0)item.TurnToAir();
        Recipe.FindRecipes();pet.Joy();pet.Say(kind==FamiliarWorkKind.Torch?FamiliarSpeech.WorkTorch:FamiliarSpeech.WorkPlant);
        if(manual)Message(kind==FamiliarWorkKind.Torch?"WorkTorchDone":"WorkPlantDone");
        if(kind==FamiliarWorkKind.Torch)nextTorch=Main.GameUpdateCount+AutoInterval;Cancel();
    }
    public void Fail(FamiliarPet pet)
    {bool notify=Manual;Cancel();if(notify){Message("WorkFailed");pet.Say(FamiliarSpeech.Cancelled);}}
}
