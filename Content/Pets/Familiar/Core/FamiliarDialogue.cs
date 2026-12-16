using System;
using Terraria;

namespace helluvia01.Content.Pets.Familiar;

// One director per pet, with an independent, shuffled pool for each event.
// A line cannot repeat until all six lines of that event have been used.
internal sealed class FamiliarDialogue
{
    internal const int VariantCount=6;
    private readonly int[] used=new int[Enum.GetValues<FamiliarSpeech>().Length];
    private readonly int[] previous=new int[Enum.GetValues<FamiliarSpeech>().Length];
    private readonly ulong[] nextEvent=new ulong[Enum.GetValues<FamiliarSpeech>().Length];
    private readonly Random random=new();
    private ulong nextGlobal,lastSpoken;
    private int lastPriority;
    public FamiliarDialogue(){Array.Fill(previous,-1);}

    internal static string Line(FamiliarSpeech speech,byte variant,bool manul)
    {
        if(manul && speech!=FamiliarSpeech.None && speech!=FamiliarSpeech.Meme)
        {
            variant=(byte)(variant%4);
            return FamiliarText.Get("Manul_"+speech+"_"+variant);
        }
        if(speech==FamiliarSpeech.Meme || speech==FamiliarSpeech.None || variant==0)
            return FamiliarText.Get("Speech."+speech);
        return FamiliarText.Get("Speech."+speech+(variant+1));
    }
    internal bool TryChoose(FamiliarSpeech speech,FamiliarPlayer data,bool boss,bool force,bool manul,out byte variant,bool weasel=false)
    {
        variant=0;
        if(speech==FamiliarSpeech.None)return false;
        if(speech==FamiliarSpeech.Meme)return !manul && !weasel && force && data.MemeEnabled;
        if(data.Quiet || data.TalkFrequency==0)return false;
        bool ambient=speech is FamiliarSpeech.Sleep or FamiliarSpeech.NeedAttention or FamiliarSpeech.Fishing or FamiliarSpeech.Rain or FamiliarSpeech.Snow or FamiliarSpeech.Night or FamiliarSpeech.Water or FamiliarSpeech.Stretch or FamiliarSpeech.Butterfly or FamiliarSpeech.Rest or FamiliarSpeech.ManulBored or FamiliarSpeech.ManulWake or FamiliarSpeech.ManulHome;
        if(ambient && !data.AmbientDialogue)return false;
        if(boss && !data.CombatDialogue && speech!=FamiliarSpeech.Victory)return false;
        ulong now=Main.GameUpdateCount;int id=(int)speech;
        int priority=speech switch
        {
            FamiliarSpeech.Hurt or FamiliarSpeech.Victory or FamiliarSpeech.Danger or FamiliarSpeech.Lava=>3,
            FamiliarSpeech.WeaselGift or FamiliarSpeech.ManulSorting or FamiliarSpeech.ManulHome or FamiliarSpeech.Grumble or FamiliarSpeech.Sorted or FamiliarSpeech.Deposited or FamiliarSpeech.Cancelled or FamiliarSpeech.Fed or FamiliarSpeech.TestComplete or FamiliarSpeech.Delivered or FamiliarSpeech.FavoriteFed or FamiliarSpeech.Bonded or FamiliarSpeech.RareLoot or FamiliarSpeech.WorkDelivered=>2,
            FamiliarSpeech.Pet or FamiliarSpeech.FoundOre or FamiliarSpeech.FoundChest or FamiliarSpeech.Full or FamiliarSpeech.Recovered or FamiliarSpeech.Warmer or FamiliarSpeech.Colder or FamiliarSpeech.NearFind or FamiliarSpeech.WorkTorch or FamiliarSpeech.WorkPlant=>1,
            _=>0
        };
        if(now<nextEvent[id])return false;
        // Urgent feedback may interrupt a low-priority line, but not every tick.
        bool immediate=manul && force && (speech is FamiliarSpeech.Grumble or FamiliarSpeech.Hurt or FamiliarSpeech.ManulGreeting or FamiliarSpeech.ManulSorting or FamiliarSpeech.Sleep or FamiliarSpeech.ManulWake or FamiliarSpeech.ManulHome);
        if(!immediate && now<nextGlobal && !(priority>lastPriority && now-lastSpoken>=45))return false;
        int all=manul?15:weasel?7:(1<<VariantCount)-1;
        if((used[id]&all)==all)used[id]&=~all;
        int available=all & ~used[id];
        if(previous[id]>=0 && available!=(1<<previous[id]))available&=~(1<<previous[id]);
        int count=0;for(int i=0;i<VariantCount;i++)if((available&(1<<i))!=0)count++;
        int pick=random.Next(count);
        for(int i=0;i<VariantCount;i++)if((available&(1<<i))!=0 && pick--==0){variant=(byte)i;break;}
        // First contextual line is the recognizable sticker quote; subsequent lines shuffle.
        if(manul && previous[id]<0 && FamiliarManulSpeech.Signature(speech))variant=0;
        used[id]|=1<<variant;previous[id]=variant;
        float interval=60f/Math.Max(15,data.TalkFrequency);
        if(manul && ambient)interval*=1.65f;
        if(ambient)interval*=data.Care.Temperament==FamiliarTemperament.Gentle?1.3f:data.Care.Temperament==FamiliarTemperament.Playful?.75f:1f;
        int eventTicks=speech switch
        {
            FamiliarSpeech.Pet=>240,
            FamiliarSpeech.FoundOre or FamiliarSpeech.FoundChest=>900,
            FamiliarSpeech.Full=>1200,
            FamiliarSpeech.Fishing=>1800,
            FamiliarSpeech.NeedAttention or FamiliarSpeech.Sleep or FamiliarSpeech.Rain or FamiliarSpeech.Snow or FamiliarSpeech.Night or FamiliarSpeech.Water or FamiliarSpeech.Stretch or FamiliarSpeech.Butterfly or FamiliarSpeech.Rest=>2400,
            FamiliarSpeech.Hurt or FamiliarSpeech.Recovered or FamiliarSpeech.Danger=>900,
            FamiliarSpeech.ManulBored=>1800,
            FamiliarSpeech.ManulHome=>2400,
            FamiliarSpeech.ManulWake=>600,
            FamiliarSpeech.ManulSorting=>300,
            FamiliarSpeech.Warmer or FamiliarSpeech.Colder or FamiliarSpeech.NearFind=>360,
            FamiliarSpeech.Deposited or FamiliarSpeech.Delivered or FamiliarSpeech.GotLoot or FamiliarSpeech.WorkTorch or FamiliarSpeech.WorkPlant=>600,
            _=>240
        };
        nextEvent[id]=now+(ulong)Math.Max(90,eventTicks*interval);
        nextGlobal=now+(ulong)Math.Max(165,240*interval);
        lastSpoken=now;lastPriority=priority;return true;
    }
}
