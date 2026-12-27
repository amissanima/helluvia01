using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuaryRuntime : ModSystem
{
    private int _timer;
    public override void OnWorldLoad()=>_timer=0;
    public override void OnWorldUnload()=>_timer=0;

    public override void PostUpdateWorld()
    {
        if(!SanctuaryAccess.Active||Main.netMode!=NetmodeID.SinglePlayer)return;
        Player player=Main.LocalPlayer;
        if(player is not {active:true}||player.dead)return;
        if(++_timer<30)return;
        _timer=0;
        Ensure<SanctuaryGatekeeper>();Ensure<SanctuaryArchivist>();Ensure<SanctuaryQuartermaster>();
        Ensure<SanctuaryCustodian>();Ensure<SanctuaryPrelate>();Ensure<SanctuaryInstructor>();Ensure<SanctuaryHospitaler>();Ensure<SanctuaryWatchCaptain>();
        Ensure<SanctuaryScribe>();Ensure<SanctuarySentinel>();Ensure<SanctuarySteward>();
        Ensure<SanctuaryStarKeeper>();
        Ensure<SanctuaryPriest>();
        Ensure<SanctuaryBlacksmith>();
    }

    private static void Ensure<T>() where T:SanctuaryResident
    {
        int type=ModContent.NPCType<T>();
        if(NPC.AnyNPCs(type))return;
        Point home=ModContent.GetInstance<T>().Home;
        NPC.NewNPC(new EntitySource_Misc("AzureSanctuary"),home.X*16+8,home.Y*16,type);
    }
}

public sealed class SanctuarySpawnGuard : GlobalNPC
{
    public override void EditSpawnRate(Player player,ref int spawnRate,ref int maxSpawns)
    {
        if(!SanctuaryAccess.Active)return;
        spawnRate=int.MaxValue/4;maxSpawns=0;
    }
    public override void EditSpawnPool(System.Collections.Generic.IDictionary<int,float> pool,NPCSpawnInfo spawnInfo)
    {
        if(SanctuaryAccess.Active)pool.Clear();
    }
}
