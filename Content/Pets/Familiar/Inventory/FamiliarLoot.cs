using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

// Only SP, bounded visible range and one real in-transit stack. World items are
// revalidated on arrival. Never invoke vanilla pickup effects from a pet.
internal sealed class FamiliarLoot
{
    private const float Radius=16*24;
    private const int Timeout=300;
    private ulong nextScan;
    private int index=-1, age, expectedType, expectedPrefix;
    private Item expected;
    public void Cancel(){index=-1;expected=null;age=0;}
    public bool Allowed(FamiliarPlayer data)=>FamiliarActivity.MayWork(data,data.ActivePet?.Brain.BossActive??true) && data.Care.Autonomy>0 && !Main.playerInventory && data.Player.chest==-1 && Main.mouseItem.IsAir && !data.Player.dead && !data.Bosses.Active && !data.Player.preventAllItemPickups;
    private static bool Safe(Item i,FamiliarPlayer data)
    {
        if(i==null || !i.active || i.IsAir || i.noGrabDelay>0 || i.instanced || i.favorited || i.maxStack<=1 || i.stack<=0 || i.type<1 || i.type>=ItemLoader.ItemCount)return false;
        if(i.playerIndexTheItemIsReservedFor!=255 && i.playerIndexTheItemIsReservedFor!=data.Player.whoAmI)return false;
        if(i.type>=ItemID.Sets.IsAPickup.Length || i.type>=ItemID.Sets.ItemsThatShouldNotBeInInventory.Length || i.type>=ItemID.Sets.CommonCoin.Length || ItemID.Sets.IsAPickup[i.type] || ItemID.Sets.ItemsThatShouldNotBeInInventory[i.type])return false;
        bool coin=ItemID.Sets.CommonCoin[i.type];
        return data.Care.LootMode switch
        {
            FamiliarLootMode.Coins=>coin,
            FamiliarLootMode.Materials=>!coin && i.material,
            FamiliarLootMode.Rare=>!coin && i.rare>=ItemRarityID.Green,
            FamiliarLootMode.Filtered=>FamiliarInventory.Matches(i,data.Filters),
            FamiliarLootMode.All=>true,
            _=>false
        };
    }
    private static bool Reachable(Item i,FamiliarPlayer data)=>Vector2.DistanceSquared(i.Center,data.Player.Center)<=Radius*Radius && Collision.CanHitLine(data.Player.position,data.Player.width,data.Player.height,i.position,i.width,i.height);
    private static bool ToPlayer(Item item,FamiliarPlayer data)=>data.Care.DeliverToPlayer && !FamiliarInventory.Matches(item,data.Filters);
    private static bool Space(Item item,FamiliarPlayer data)=>FamiliarInventory.CanFit(item,data.Bag,true,end:data.BagCapacity) || (ToPlayer(item,data)&&FamiliarInventory.CanFit(item,data.Player.inventory,true,10,50,true));
    public bool CanDeliver(FamiliarPlayer data)=>!data.Care.Cargo.IsAir && Space(data.Care.Cargo,data);
    public bool Find(FamiliarPlayer data,out Vector2 target)
    {
        target=default;ulong now=Main.GameUpdateCount;
        if(!Allowed(data)||data.Care.LootMode==FamiliarLootMode.Off||!data.Care.Cargo.IsAir||now<nextScan)return false;
        nextScan=now+(ulong)(20+(100-data.Care.Autonomy)*2);Cancel();float best=Radius*Radius;
        for(int i=0;i<Main.maxItems;i++)
        {
            Item item=Main.item[i];if(!Safe(item,data))continue;
            float dist=Vector2.DistanceSquared(item.Center,data.Player.Center);
            if(dist>=best || !Reachable(item,data) || !Space(item,data))continue;
            best=dist;index=i;expected=item;expectedType=item.type;expectedPrefix=item.prefix;target=item.Center;
        }
        return index>=0;
    }
    public bool Track(FamiliarPlayer data,out Vector2 target)
    {
        target=default;
        if(!Allowed(data)||!data.Care.Cargo.IsAir||++age>Timeout||index<0||index>=Main.maxItems)return false;
        Item item=Main.item[index];
        if(!ReferenceEquals(item,expected)||item.type!=expectedType||item.prefix!=expectedPrefix||!Safe(item,data)||!Reachable(item,data)||!Space(item,data))return false;
        target=item.Center;return true;
    }
    public bool Take(FamiliarPlayer data,FamiliarPet pet)
    {
        if(!Track(data,out var target)||pet.Projectile.Distance(target)>FamiliarSettings.WorkReach)return false;
        Item item=Main.item[index];
        if(!ItemLoader.CanPickup(item,data.Player) || !ReferenceEquals(Main.item[index],item) || !Safe(item,data) || item.type!=expectedType || item.prefix!=expectedPrefix || !Reachable(item,data) || !Space(item,data) || !data.Care.Cargo.IsAir)return false;
        // Clear the world slot first; the original object becomes the sole cargo.
        Main.item[index]=new Item();item.active=false;data.Care.Cargo=item;Cancel();
        if(!ItemID.Sets.CommonCoin[item.type] && item.rare>=ItemRarityID.Green){pet.Joy();pet.Say(FamiliarSpeech.RareLoot);}
        else pet.Say(FamiliarSpeech.GotLoot);
        return true;
    }
    public int Deliver(FamiliarPlayer data)
    {
        if(!Allowed(data)||data.Care.Cargo.IsAir)return 0;
        int moved=0;
        if(ToPlayer(data.Care.Cargo,data))moved+=FamiliarInventory.Transfer(ref data.Care.Cargo,data.Player.inventory,true,10,50,true);
        if(!data.Care.Cargo.IsAir)moved+=FamiliarInventory.Transfer(ref data.Care.Cargo,data.Bag,end:data.BagCapacity);
        if(moved>0)Recipe.FindRecipes();return moved;
    }
}
