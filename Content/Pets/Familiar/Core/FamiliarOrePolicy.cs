using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

// Search relevance, NOT a mining permission check. Never touches the world or inventory.
// All tuning is here; no hard dependency on Calamity or other content mods.
internal readonly record struct FamiliarOrePolicy(int Pick, bool Hardmode, bool MoonLord, int CalamityProgress)
{
    internal const int ModOrePowerWindow = 60;
    // Exact internal names, e.g. "SomeMod/SomeOre". Deny wins over allow.
    // These are optional developer overrides for mods with unusual mining rules.
    private static readonly HashSet<string> AlwaysNotify = new(StringComparer.Ordinal);
    private static readonly HashSet<string> NeverNotify = new(StringComparer.Ordinal);

    internal static FamiliarOrePolicy For(Player owner)
    {
        int power = 0;
        // Look at available tools, not merely the currently selected item.
        for (int i = 0; i < Math.Min(50, owner.inventory.Length); i++)
        {
            Item item = owner.inventory[i];
            if (!item.IsAir && item.pick > power) power = item.pick;
        }
        return new(power, Main.hardMode, NPC.downedMoonlord, FamiliarCalamityProgress.Read());
    }

    internal bool Allows(ushort type)
    {
        if (type >= TileID.Sets.Ore.Length || !TileID.Sets.Ore[type]) return false;
        switch (type)
        {
            // Abundant starter metals are intentionally silent.
            case TileID.Copper:
            case TileID.Tin:
                return false;
            case TileID.Iron:
            case TileID.Lead:
                return !Hardmode && Pick > 0 && Pick < 55;
            case TileID.Silver:
            case TileID.Tungsten:
            case TileID.Gold:
            case TileID.Platinum:
                return !Hardmode && Pick > 0 && Pick < 65;
            case TileID.Demonite:
            case TileID.Crimtane:
                return !Hardmode && Pick >= 55 && Pick < 100;
            case TileID.Meteorite:
                return !Hardmode && Pick >= 50 && Pick < 100;
            case TileID.Hellstone:
                return !Hardmode && Pick >= 65 && Pick < 100;
            case TileID.Cobalt:
            case TileID.Palladium:
                return Hardmode && Pick >= 100 && Pick < 150;
            case TileID.Mythril:
            case TileID.Orichalcum:
                return Hardmode && Pick >= 110 && Pick < 180;
            case TileID.Adamantite:
            case TileID.Titanium:
                return Hardmode && Pick >= 150 && Pick < 200;
            case TileID.Chlorophyte:
                return Hardmode && !MoonLord && Pick >= 200;
            default:
                // Mod ores must advertise themselves via TileID.Sets.Ore.
                // MinPick is an approximation: individual mods can override mining rules.
                var tile = TileLoader.GetTile(type);
                if (tile == null) return false;
                string name = tile.FullName;
                if (NeverNotify.Contains(name)) return false;
                if (AlwaysNotify.Contains(name)) return true;
                if(tile.Mod.Name=="CalamityMod")
                {
                    int progress = CalamityProgress; bool Flag(int bit)=>(progress&bit)!=0;
                    bool available=Pick>=tile.MinPick&&Pick>0;
                    switch(tile.Name)
                    {
                        case "AerialiteOreDisenchanted":return false;
                        case "AerialiteOre":return available&&!Hardmode&&Pick<100;
                        case "CryonicOre":return available&&Hardmode&&!MoonLord&&Pick<210;
                        case "PerennialOre":return available&&Hardmode&&!MoonLord&&Pick<225;
                        case "ScoriaOre":return available&&Hardmode&&!Flag(2)&&Pick<250;
                        case "AstralOre":return available&&Flag(1)&&!Flag(4);
                        case "ExodiumOre":return available&&MoonLord&&!Flag(4);
                        case "UelibloomOre":return available&&MoonLord&&!Flag(4);
                        case "AuricOre":return available&&Flag(8);
                    }
                }
                return Pick > 0 && tile.MinPick <= Pick &&
                    (tile.MinPick > 0
                        ? tile.MinPick >= Math.Max(0, Pick - ModOrePowerWindow)
                        : !Hardmode && Pick < 65);
        }
    }

}

// Optional soft integration via documented Calamity GetBossDowned calls. No hard
// reference, reflection, or guessed boss AI fields. Cached across sensor ticks.
public sealed class FamiliarCalamityProgress : ModSystem
{
    private static ulong next;
    private static int flags;
    public override void OnWorldLoad(){next=0;flags=0;}
    public override void OnWorldUnload(){next=0;flags=0;}
    internal static int Read()
    {
        ulong now=Main.GameUpdateCount;
        if(now<next)return flags;
        next=now+120;flags=0;
        if(!ModLoader.TryGetMod("CalamityMod",out var calamity))return flags;
        try
        {
            if(calamity.Call("GetBossDowned","astrum deus") is true)flags|=1;
            if(calamity.Call("GetBossDowned","providence") is true)flags|=2;
            if(calamity.Call("GetBossDowned","devourer of gods") is true)flags|=4;
            if(calamity.Call("GetBossDowned","yharon") is true)flags|=8;
        }
        catch(Exception){flags=0;} // failed optional API: suppress boss-gated ores conservatively
        return flags;
    }
}

