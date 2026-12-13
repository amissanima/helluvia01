using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

// Capture origin at spawn, not the item currently held at the time of impact.
// A projectile with an unknown origin stays unknown; it is never credited to the held item.
public sealed class FamiliarProjectileOrigin : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    internal string Weapon;
    internal int WeaponType,WeaponPrefix;
    internal bool SummonOrigin;
    public override void OnSpawn(Projectile projectile,IEntitySource source)
    {
        Weapon=null;WeaponType=WeaponPrefix=0;SummonOrigin=projectile.IsMinionOrSentryRelated;
        if(source is IEntitySource_WithStatsFromItem item && item.Player.whoAmI==projectile.owner && item.Item.damage>0)
        {Weapon=item.Item.AffixName();WeaponType=item.Item.type;WeaponPrefix=item.Item.prefix;}
        else if(source is EntitySource_Parent parent && parent.Entity is Projectile previous && previous.owner==projectile.owner)
        {var parentOrigin=previous.GetGlobalProjectile<FamiliarProjectileOrigin>();Weapon=parentOrigin.Weapon;WeaponType=parentOrigin.WeaponType;WeaponPrefix=parentOrigin.WeaponPrefix;SummonOrigin|=parentOrigin.SummonOrigin||previous.IsMinionOrSentryRelated;}
    }
}
internal readonly record struct FamiliarDamageSource(string Kind,string Name,int ItemType=0,int Prefix=0,int ProjectileType=0)
{
    public static FamiliarDamageSource Direct(Item item)=>new("SourceDirect",item.AffixName(),item.type,item.prefix);
    public static FamiliarDamageSource Projectile(Projectile projectile)
    {
        var origin=projectile.GetGlobalProjectile<FamiliarProjectileOrigin>();string name=origin.Weapon;
        // Summons keep a separate bucket even if their summoning weapon is known.
        if(projectile.IsMinionOrSentryRelated || origin.SummonOrigin)
            return new("SourceSummon",name??FamiliarText.Get("SourceUnknown"),origin.WeaponType,origin.WeaponPrefix,name==null?projectile.type:0);
        return name!=null?new("SourceProjectile",name,origin.WeaponType,origin.WeaponPrefix):new("SourceOther",projectile.Name,ProjectileType:projectile.type);
    }
    public string Label=>FamiliarText.Get(Kind)+": "+Name;
}
internal sealed class FamiliarSourceBook
{
    private const int Limit=64;
    private readonly Dictionary<FamiliarDamageSource,long> values=new();
    public void Add(FamiliarDamageSource source,int damage)
    {
        if(damage<=0)return;
        if(!values.ContainsKey(source) && values.Count>=Limit-1)source=new("SourceOther",FamiliarText.Get("SourceOverflow"));
        values.TryGetValue(source,out long old);values[source]=old+damage;
    }
    public string[] Top(int count)=>values.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key.Label,StringComparer.Ordinal)
        .Take(count).Select(x=>x.Key.Label+" · "+x.Value.ToString("N0")).ToArray();
    public string WeaponSummary(Item item)
    {
        if(item.IsAir)return FamiliarText.Get("EmptyHand");
        long direct=0,projectiles=0,summons=0;
        foreach(var x in values)
        {
            if(x.Key.ItemType!=item.type||x.Key.Prefix!=item.prefix)continue;
            if(x.Key.Kind=="SourceDirect")direct+=x.Value;
            else if(x.Key.Kind=="SourceProjectile")projectiles+=x.Value;
            else if(x.Key.Kind=="SourceSummon")summons+=x.Value;
        }
        return FamiliarText.Get("WeaponBreakdown",item.AffixName(),direct+projectiles,summons);
    }
    public long Total=>values.Values.Sum();
    public void Clear()=>values.Clear();
}
internal sealed record FamiliarBuildSnapshot(string Equipment,string Buffs)
{
    public static FamiliarBuildSnapshot Capture(Player player)
    {
        var equipment=new List<string>();var buffs=new List<string>();
        // Functional slots only; the tML mod-slot properties access Main.CurrentPlayer.
        for(int i=0;i<Math.Min(10,player.armor.Length);i++)
            if(player.IsItemSlotUnlockedAndUsable(i) && !player.armor[i].IsAir)
                equipment.Add((i+1)+": "+player.armor[i].AffixName());
        if(ModAccessorySlot.Player==player)
            foreach(var slot in ModContent.GetContent<ModAccessorySlot>())
                if(slot.IsEnabled() && !slot.FunctionalItem.IsAir)equipment.Add(slot.FullName+": "+slot.FunctionalItem.AffixName());
        for(int i=0;i<Math.Min(player.buffType.Length,player.buffTime.Length);i++)
        {
            int type=player.buffType[i];
            if(type>0 && type<Main.vanityPet.Length && type<Main.lightPet.Length && player.buffTime[i]>0 && !Main.vanityPet[type] && !Main.lightPet[type])buffs.Add(Lang.GetBuffName(type));
        }
        buffs.Sort(StringComparer.Ordinal);
        return new(equipment.Count==0?"—":string.Join("; ",equipment),buffs.Count==0?"—":string.Join("; ",buffs));
    }
}
