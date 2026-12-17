using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

public static partial class FamiliarSkins
{
    private static PetProfile CreateWeasel()
    {
        PetClip Clip(string name,int frames,int delay,bool loop=true,int pivotY=40)
            => new("Weasel_"+name,56,44,frames,delay,loop,new Vector2(28,pivotY));
        var idle=Clip("Idle",2,32);
        var icon=new PetClip("Weasel_Icon",32,32,1,1,false,new Vector2(16,16));
        var clips=new Dictionary<Pose,PetClip>
        {
            [Pose.Idle]=idle,[Pose.Turn]=Clip("Idle",2,8,false),
            [Pose.HopPrepare]=Clip("Pet",4,4,false),[Pose.Hop]=Clip("Flight",3,6,false,34),
            [Pose.Land]=Clip("Idle",2,5,false),[Pose.Stop]=Clip("Idle",2,5,false),
            [Pose.Run]=Clip("Run",6,4),[Pose.Swim]=Clip("Swim",5,6,true,32),
            [Pose.Sleep]=Clip("Sleep",2,35),[Pose.Petted]=Clip("Pet",4,12,false),
            [Pose.Fly]=Clip("Flight",3,9,true,34),[Pose.Fallback]=idle,
            [FamiliarPose.Walk]=Clip("Run",6,7),[FamiliarPose.Sit]=idle,
            [FamiliarPose.Investigate]=Clip("Peek",3,14,false),[FamiliarPose.Alert]=Clip("Peek",3,8,false),
            [FamiliarPose.Joy]=Clip("Peek",3,9,false),[FamiliarPose.Peek]=Clip("Peek",3,16,false),
            [Pose.Item]=icon,[Pose.Buff]=icon
        };
        return new("Content/Pets/Familiar/Skins/Weasel/Assets",clips.ToImmutableDictionary(),new Point(34,22),
            new(Rest:44,Trail:60,RunDistance:106,FlightDistance:280,RescueDistance:1500),
            new(Gravity:.46f,Height:30,StepHeight:50,Speed:3.4f,RunSpeed:9.5f,Steering:.55f),
            new(15,.095f,.65f,48,-12),new(8,.075f,.4f,48,4),new(IdleDelay:180,SleepDelay:900),
            new VisualSettings(Scale:.82f){ParticlesEnabled=false},new(),new FamiliarPersonality());
    }
}

// Like the familiar's existing work/inventory routines, rewards are single-player only.
// A position discontinuity near spawn or the marked home is used instead of depending
// on a particular recall item; normal walking, death and first spawn do not qualify.
internal sealed class FamiliarWeaselHome
{
    // All times are active gameplay ticks (60 ticks/sec). Existing saved cooldown is reused.
    internal const int SuccessCooldown=10*60*60, AttemptCooldown=2*60*60;
    private const int MinimumTrip=3*60*60, HomeSampleTicks=120, MinimumBiomeTicks=30*60;
    private const int GiftChancePercent=65, BiomeChancePercent=60;
    private const float TeleportDistance=480f, SpawnRadius=144f, RestRadius=160f, ChestHomeRadius=320f;
    private const int PendingLimit=30*60, ShowTicks=42;
    private enum Biome { Other, Jungle, Snow, Underground, Ocean, Underworld, Hallow, Count }
    private enum Tier { Common, Uncommon, Rare, Special, Exceptional }
    private readonly record struct Gift(int Type,int Min=1,int Max=1);
    private readonly int[] biomeTicks=new int[(int)Biome.Count];
    private Vector2 previous,arrival;
    private bool sampled,wasAway;
    private int awayTicks,homeSample,pending,pendingStack,remaining,show;
    public int VisibleGift=>show>0?pending:0;
    public void Reset(){sampled=false;ClearTrip();ClearPending();}
    private void ClearTrip(){awayTicks=homeSample=0;wasAway=false;Array.Clear(biomeTicks,0,biomeTicks.Length);}
    private void ClearPending(){pending=pendingStack=remaining=show=0;}

    public void Tick(FamiliarPet pet,FamiliarPlayer data)
    {
        var owner=data.Player;
        if(!pet.IsWeasel || Main.netMode!=NetmodeID.SinglePlayer || owner.dead)
        {Reset();return;}
        var position=owner.Center;
        bool teleported=sampled&&Vector2.DistanceSquared(previous,position)>=TeleportDistance*TeleportDistance;
        previous=position;sampled=true;
        bool safe=FamiliarActivity.MayWork(data,pet.Brain.BossActive)&&data.Care.Habits&&!owner.wet;
        if(!data.Care.Habits){ClearTrip();ClearPending();return;}
        if(teleported)
        {
            ClearPending();
            // Evaluate the trip BEFORE sampling the arrival biome. Repeated recalls and
            // respawns do not qualify. Walking home clears the trip without a reward.
            if(AtHome(data,position))
            {
                if(safe&&wasAway&&awayTicks>=MinimumTrip&&data.WeaselGiftCooldown==0)
                {
                    data.WeaselGiftCooldown=AttemptCooldown;
                    if(Main.rand.Next(100)<GiftChancePercent)
                    {
                        var gift=ChooseGift(data,TripBiome());
                        pending=gift.Type;pendingStack=Main.rand.Next(gift.Min,gift.Max+1);
                        remaining=PendingLimit;arrival=position;
                        data.WeaselGiftCooldown=SuccessCooldown;
                    }
                }
                ClearTrip();
            }
            homeSample=HomeSampleTicks;
        }
        else if(homeSample--<=0)
        {
            homeSample=HomeSampleTicks-1;
            if(AtHome(data,position)) {ClearTrip();homeSample=HomeSampleTicks-1;}
            else
            {
                // Count complete sampling intervals only, not the first observation.
                if(wasAway && FamiliarActivity.WorldInput)
                {
                    awayTicks=Math.Min(awayTicks+HomeSampleTicks,60*60*60);
                    int b=(int)CurrentBiome(owner);
                    biomeTicks[b]=Math.Min(biomeTicks[b]+HomeSampleTicks,60*60*60);
                }
                wasAway=true;
            }
        }
        if(pending==0)return;
        // Preserve the original gift display/delivery flow and single-player guard.
        if(--remaining<=0||Vector2.DistanceSquared(position,arrival)>200f*200f){ClearPending();return;}
        if(!safe){show=0;return;}
        bool ready=(pet.Task is FamiliarTask.Follow or FamiliarTask.Rest)&&pet.CarryType==0&&
            !data.LightMode&&!data.StayMode&&!Main.playerInventory&&!data.JournalOpen&&owner.chest==-1&&
            Main.mouseItem.IsAir&&pet.Projectile.Distance(owner.Center)<70f&&!pet.Projectile.wet&&Vector2.DistanceSquared(position,arrival)<200f*200f;
        if(!ready){show=0;return;}
        if(show==0){show=ShowTicks;return;}
        if(--show>0)return;
        int type=pending,stack=pendingStack;ClearPending();
        owner.QuickSpawnItem(owner.GetSource_Misc("FamiliarWeaselHomeGift"),type,stack);
        pet.Joy();pet.Say(FamiliarSpeech.WeaselGift,true);
    }
    private static Biome CurrentBiome(Player p)
    {
        if(p.ZoneUnderworldHeight)return Biome.Underworld;
        if(p.ZoneHallow&&Main.hardMode)return Biome.Hallow;
        if(p.ZoneJungle)return Biome.Jungle;
        if(p.ZoneSnow)return Biome.Snow;
        if(p.ZoneBeach)return Biome.Ocean;
        if(p.ZoneRockLayerHeight||p.ZoneDirtLayerHeight||p.ZoneDungeon)return Biome.Underground;
        return Biome.Other;
    }
    private Biome TripBiome()
    {
        int best=0,ticks=MinimumBiomeTicks-1;
        for(int i=1;i<(int)Biome.Count;i++)if(biomeTicks[i]>ticks){best=i;ticks=biomeTicks[i];}
        return (Biome)best;
    }
    private static Tier RollTier(int bond)
    {
        // Base weights 50/30/15/4/1; max bond 40/34/19/5/2.
        int boost=Math.Clamp(bond,0,FamiliarSettings.BondMax)*10/FamiliarSettings.BondMax;
        int roll=Main.rand.Next(100);
        if(roll<50-boost)return Tier.Common;
        if(roll<80-boost*6/10)return Tier.Uncommon;
        if(roll<95-boost*2/10)return Tier.Rare;
        if(roll<99-boost/10)return Tier.Special;
        return Tier.Exceptional;
    }
    // Conservative crate gate also avoids skipping the staged hardmode ores in Calamity.
    private static bool AdvancedCrates=>Main.hardMode&&NPC.downedMechBoss1&&NPC.downedMechBoss2&&NPC.downedMechBoss3;
    private static Gift Pick(params Gift[] gifts)=>gifts[Main.rand.Next(gifts.Length)];
    private static Gift ChooseGift(FamiliarPlayer data,Biome biome)
    {
        var tier=RollTier(data.Bond);
        // Biome gifts replace a general gift of the same rarity, not an additional roll.
        if(biome!=Biome.Other && tier!=Tier.Exceptional && Main.rand.Next(100)<BiomeChancePercent)
        {
            Gift local=BiomeGift(biome,tier);
            if(local.Type>0)return local;
        }
        bool hard=Main.hardMode;
        return tier switch
        {
            Tier.Common=>Pick(new(hard?ItemID.GreaterHealingPotion:NPC.downedBoss1?ItemID.HealingPotion:ItemID.LesserHealingPotion,5,10),
                new(hard?ItemID.GreaterManaPotion:ItemID.ManaPotion,5,10),new(ItemID.Torch,20,40),
                new(ItemID.JourneymanBait,5,10),new(ItemID.Blinkroot,5,10),new(ItemID.Daybloom,5,10)),
            Tier.Uncommon=>Pick(new(ItemID.SpelunkerPotion,3,5),new(ItemID.HunterPotion,3,5),new(ItemID.LuckPotion,2,3),
                new(ItemID.GravitationPotion,2,4),new(ItemID.SwiftnessPotion,4,6),new(ItemID.ObsidianSkinPotion,3,5)),
            Tier.Rare=>Pick(new(ItemID.Diamond,2,4),new(ItemID.Ruby,3,6),new(ItemID.GoldCoin,2,5),
                new(ItemID.IronBar,8,15),new(ItemID.GoldBar,5,9),new(ItemID.MasterBait,5,10)),
            Tier.Special=>Pick(new(ItemID.GoldWorm),new(ItemID.HerbBag,3,5),new(hard?ItemID.StrangePlant1:ItemID.GoldLadyBug,1,1),
                new(AdvancedCrates?ItemID.GoldenCrateHard:ItemID.GoldenCrate)),
            _=>hard?new(ItemID.PlatinumCoin):new(ItemID.GoldCoin,10,20)
        };
    }
    private static Gift BiomeGift(Biome biome,Tier tier)
    {
        bool hard=Main.hardMode;
        switch(biome)
        {
            case Biome.Jungle:
                if(tier==Tier.Common)return Pick(new(ItemID.Moonglow,5,10),new(ItemID.MoonglowSeeds,4,8));
                if(tier==Tier.Uncommon||tier==Tier.Rare)return Pick(new(ItemID.JungleSpores,5,10),new(ItemID.Stinger,4,8));
                break;
            case Biome.Snow:
                if(tier==Tier.Common)return Pick(new(ItemID.Shiverthorn,5,10),new(ItemID.FrostMinnow,3,5));
                if(tier==Tier.Uncommon)return new(ItemID.WarmthPotion,3,5);
                if(tier==Tier.Rare&&hard&&NPC.downedMechBossAny)return new(ItemID.FrostCore);
                if(tier==Tier.Rare||tier==Tier.Special)return new(AdvancedCrates?ItemID.FrozenCrateHard:ItemID.FrozenCrate,tier==Tier.Special?2:1,tier==Tier.Special?3:1);
                break;
            case Biome.Underground:
                if(tier==Tier.Common)return new(ItemID.Glowstick,15,30);
                if(tier==Tier.Uncommon)return new(ItemID.SpelunkerPotion,3,6);
                if(tier==Tier.Rare)return Pick(new(ItemID.Diamond,3,5),new(ItemID.Emerald,4,8),new(ItemID.GoldBar,6,12));
                break;
            case Biome.Ocean:
                if(tier==Tier.Common)return new(ItemID.Coral,5,10);
                if(tier==Tier.Uncommon)return new(ItemID.FishingPotion,3,5);
                if(tier==Tier.Rare)return Pick(new(ItemID.BlackPearl),new(ItemID.MasterBait,5,10),new(AdvancedCrates?ItemID.OceanCrateHard:ItemID.OceanCrate));
                if(tier==Tier.Special)return new(AdvancedCrates?ItemID.OceanCrateHard:ItemID.OceanCrate,2,3);
                break;
            case Biome.Underworld:
                if(tier==Tier.Common)return new(ItemID.Fireblossom,5,10);
                if(tier==Tier.Uncommon)return new(ItemID.ObsidianSkinPotion,3,6);
                if(tier==Tier.Rare&&NPC.downedBoss2)return new(ItemID.HellstoneBar,5,9);
                break;
            case Biome.Hallow:
                if(hard&&(tier==Tier.Uncommon||tier==Tier.Rare))
                    return tier==Tier.Rare?new(ItemID.SoulofLight,5,9):new(ItemID.CrystalShard,5,10);
                break;
        }
        return default; // Fall back to the general pool at the SAME rarity.
    }
    private static bool AtHome(FamiliarPlayer data,Vector2 position)
    {
        var p=data.Player;
        Vector2 spawn=p.SpawnX>=0&&p.SpawnY>=0?new Vector2(p.SpawnX*16+8,p.SpawnY*16):new Vector2(Main.spawnTileX*16+8,Main.spawnTileY*16);
        if(Vector2.DistanceSquared(position,spawn)<=SpawnRadius*SpawnRadius||
            (data.Habits.RestPoint.HasValue&&Vector2.DistanceSquared(position,data.Habits.RestPoint.Value)<=RestRadius*RestRadius))return true;
        foreach(int id in FamiliarStorage.Nearby(position))
            if(Vector2.DistanceSquared(position,FamiliarStorage.Center(id))<=ChestHomeRadius*ChestHomeRadius)return true;
        return false;
    }
}

internal static class FamiliarWeaselSpeech
{
    public static string Line(FamiliarSpeech speech,byte variant)
    {
        // Only familiar-specific lines are overridden. Shared combat/work feedback retains
        // the existing localized vocabulary and the same quiet/dialogue settings.
        return speech switch
        {
            FamiliarSpeech.Pet or FamiliarSpeech.Sleep or FamiliarSpeech.NeedAttention or FamiliarSpeech.Stretch or
            FamiliarSpeech.FoundOre or FamiliarSpeech.FoundChest or FamiliarSpeech.Butterfly or FamiliarSpeech.Rest or
            FamiliarSpeech.Water or FamiliarSpeech.Snow or FamiliarSpeech.WeaselGift
                =>FamiliarText.Get("Weasel_"+speech+"_"+(variant%3)),
            _=>FamiliarDialogue.Line(speech,variant,false)
        };
    }
}
