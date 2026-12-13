using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

internal enum FamiliarTemperament : byte { Gentle, Curious, Playful }
internal enum FamiliarPreset : byte { Balanced, Quiet, Explorer, Helper }
internal enum FamiliarLootMode : byte { Off, Coins, Materials, Rare, Filtered, All }

internal sealed class FamiliarCare
{
    public string Name {get;private set;}="";
    public FamiliarTemperament Temperament;
    public int Autonomy=60;
    public bool Habits=true;
    public FamiliarAccessory Accessory;
    public Color LanternColor=FamiliarCosmetics.DefaultLantern;
    public Item Favorite=new();
    public FamiliarLootMode LootMode;
    public bool DeliverToPlayer;
    // The carried stack is real storage, not a second copy of a world item.
    public Item Cargo=new();
    public string DisplayName=>string.IsNullOrEmpty(Name)?FamiliarText.Get("DefaultPetName"):Name;
    public int IdleSleep=>Temperament switch {FamiliarTemperament.Gentle=>900,FamiliarTemperament.Curious=>1200,_=>1050};
    public int AttentionDelay=>Temperament==FamiliarTemperament.Playful?480:600;
    public bool SetName(string value)
    {
        value=(value??"").Trim();
        if(value.Equals("reset",StringComparison.OrdinalIgnoreCase)){Name="";return true;}
        if(value.Length==0 || value.Length>24 || value.Any(c=>char.IsControl(c)||c=='['||c==']'))return false;
        Name=value;return true;
    }
    public static bool IsTreat(Item item)=>item.type==ModContent.ItemType<FamiliarFishTreat>() || item.type==ModContent.ItemType<FamiliarMeatTreat>();
    public static bool IsFood(Item item)=>!item.IsAir && !item.favorited && item.consumable && (IsTreat(item) || item.type>=0 && item.type<ItemID.Sets.IsFood.Length && ItemID.Sets.IsFood[item.type]);
    public static int DefaultTreat(bool manul)=>manul?ModContent.ItemType<FamiliarMeatTreat>():ModContent.ItemType<FamiliarFishTreat>();
    public bool Likes(Item item,bool manul)=>IsFood(item) && (!Favorite.IsAir?Favorite.type==item.type:item.type==DefaultTreat(manul) || item.type==(manul?ItemID.Bacon:ItemID.CookedFish));
    public bool SetFavorite(Item item)
    {
        if(!IsFood(item))return false;
        Favorite=item.Clone();Favorite.stack=1;Favorite.favorited=false;return true;
    }
    public string Mood(FamiliarPlayer data)=>FamiliarText.Get(data.IsManul?(data.FedTicks>32400?"ManulMoodHappy":data.Bond>=FamiliarSettings.BondTrust?"ManulMoodTrusted":data.FedTicks==0?"ManulMoodSnack":"ManulMoodCalm"):(data.FedTicks>32400?"MoodHappy":data.Bond>=FamiliarSettings.BondTrust?"MoodTrusted":data.FedTicks==0?"MoodSnack":"MoodCalm"));
    public void Save(TagCompound tag)
    {
        tag["familiarCareV1"]=new TagCompound{{"name",Name},{"temperament",(int)Temperament},{"autonomy",Autonomy},{"favorite",ItemIO.Save(Favorite)},{"loot",(int)LootMode},{"deliver",DeliverToPlayer},{"cargo",ItemIO.Save(Cargo)},{"habits",Habits},{"accessory",(int)Accessory},{"lanternR",(int)LanternColor.R},{"lanternG",(int)LanternColor.G},{"lanternB",(int)LanternColor.B}};
    }
    public void Load(TagCompound tag)
    {
        if(!tag.ContainsKey("familiarCareV1"))return;
        var t=tag.GetCompound("familiarCareV1");
        SetName(t.GetString("name"));Temperament=(FamiliarTemperament)Math.Clamp(t.GetInt("temperament"),0,2);
        Autonomy=t.ContainsKey("autonomy")?Math.Clamp(t.GetInt("autonomy"),0,100):60;
        Habits=!t.ContainsKey("habits")||t.GetBool("habits");
        Accessory=(FamiliarAccessory)Math.Clamp(t.GetInt("accessory"),0,3);LanternColor=t.ContainsKey("lanternR") && t.ContainsKey("lanternG") && t.ContainsKey("lanternB")
            ? new Color(Math.Clamp(t.GetInt("lanternR"),0,255),Math.Clamp(t.GetInt("lanternG"),0,255),Math.Clamp(t.GetInt("lanternB"),0,255))
            : FamiliarCosmetics.LegacyLantern(t.GetInt("lanternTint"));
        LootMode=(FamiliarLootMode)Math.Clamp(t.GetInt("loot"),0,5);DeliverToPlayer=t.GetBool("deliver");
        if(t.ContainsKey("favorite"))Favorite=ItemIO.Load(t.GetCompound("favorite"))??new Item();
        if(t.ContainsKey("cargo"))Cargo=ItemIO.Load(t.GetCompound("cargo"))??new Item();
    }
    // Never change a loot filter or enable ground pickup by applying a preset.
    public void Apply(FamiliarPlayer data,FamiliarPreset preset)
    {
        data.Quiet=preset==FamiliarPreset.Quiet;data.TalkFrequency=preset switch {FamiliarPreset.Quiet=>0,FamiliarPreset.Explorer=>55,FamiliarPreset.Helper=>40,_=>60};
        Autonomy=preset switch {FamiliarPreset.Quiet=>0,FamiliarPreset.Explorer=>85,FamiliarPreset.Helper=>100,_=>60};
        data.SearchOre=data.SearchChests=preset is FamiliarPreset.Balanced or FamiliarPreset.Explorer;
        data.Guidance=data.DangerWarnings=preset!=FamiliarPreset.Quiet;
        data.AutoCollect=data.AutoDeposit=preset is FamiliarPreset.Balanced or FamiliarPreset.Helper;
        data.CombatDialogue=preset!=FamiliarPreset.Quiet;data.AmbientDialogue=preset!=FamiliarPreset.Quiet;
        data.ActivePet?.CancelJob();
        if(preset==FamiliarPreset.Quiet){data.Work.AutoTorch=false;data.Work.AutoGarden=false;}
    }
}
