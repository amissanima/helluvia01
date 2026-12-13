using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

public sealed class FamiliarCommand : ModCommand
{
    public override CommandType Type=>CommandType.Chat;
    public override string Command=>"pet";
    public override string Usage=>FamiliarHelp.Usage;
    public override string Description=>"Familiar journal and current combat statistics";
    public override void Action(CommandCaller caller,string input,string[] args)
    {
        var data=caller.Player.GetModPlayer<FamiliarPlayer>();
        if(data.ActivePet==null){caller.Reply(FamiliarText.Get("NoPet"),Color.Salmon);return;}
        var combat=data.Combat;string key=args.Length>0?args[0].ToLowerInvariant():"journal";
        switch(key)
        {
            case "journal":data.ToggleJournal();break;
            case "commands":if(!data.OpenHelp(1))caller.Reply(FamiliarText.Get("HelpCloseChest"),Color.Salmon);break;
            case "help":if(!data.OpenHelp(2))caller.Reply(FamiliarText.Get("HelpCloseChest"),Color.Salmon);break;
            case "name":
                if(args.Length>1 && !data.Care.SetName(string.Join(" ",args,1,args.Length-1)))
                {caller.Reply(FamiliarText.Get("NameInvalid"),Color.Salmon);break;}
                caller.Reply(FamiliarText.Get("PetName",data.Care.DisplayName),Color.Wheat);break;
            case "work":
                string action=args.Length>1?args[1].ToLowerInvariant():"";
                switch(action)
                {
                    case "torch":data.Work.Arm(data,FamiliarWorkKind.Torch);break;
                    case "plant":data.Work.Arm(data,FamiliarWorkKind.Plant);break;
                    case "garden":data.Work.Arm(data,FamiliarWorkKind.Garden);break;
                    case "fetch":data.Work.RequestFetch(data);break;
                    case "deliver":data.Work.RequestDelivery(data);break;
                    case "cancel":data.ActivePet.CancelJob();caller.Reply(FamiliarText.Get("WorkCancelled"),Color.Wheat);break;
                    case "":if(!data.OpenHelp(3))caller.Reply(FamiliarText.Get("HelpCloseChest"),Color.Salmon);break;
                    default:caller.Reply("/pet work [torch/plant/garden/fetch/deliver/cancel]",Color.Wheat);break;
                }
                break;
            case "light":data.ToggleLantern();break;
            case "lightmode":
                if(args.Length>1 && System.Enum.TryParse<FamiliarLightStyle>(args[1],true,out var style)&&System.Enum.IsDefined(typeof(FamiliarLightStyle),style))data.ChangeLightStyle(style);
                caller.Reply(data.LightStyleLabel,Color.Wheat);break;
            case "skin":
                if(args.Length>1 && FamiliarSkins.Available.ContainsKey(args[1]))data.SelectSkin(args[1]);
                foreach(var skin in FamiliarSkins.Ordered)caller.Reply(skin.Id+(skin.Id==data.SkinId?" ✓":""),Color.Wheat);
                break;
            case "weapon":caller.Reply(data.Sources.WeaponSummary(caller.Player.HeldItem),Color.Wheat);break;
            case "sources":
                foreach(string line in data.Sources.Top(8))caller.Reply(line,Color.Wheat);
                caller.Reply(FamiliarText.Get("SourceCoverage",data.Sources.Total,combat.Damage),Color.Wheat);break;
            case "build":
                var build=FamiliarBuildSnapshot.Capture(caller.Player);
                caller.Reply(FamiliarText.Get("BuildEquipment")+": "+build.Equipment,Color.Wheat);
                caller.Reply(FamiliarText.Get("BuildBuffs")+": "+build.Buffs,Color.Wheat);break;
            case "testdetails":
                var result=args.Length>1 && args[1].ToLowerInvariant()=="previous"?data.Tests.Previous:data.Tests.Latest;
                if(result==null){caller.Reply(FamiliarText.Get("NoTest"),Color.Wheat);break;}
                caller.Reply(result.Summary,Color.Wheat);
                caller.Reply(FamiliarText.Get("BuildEquipment")+": "+result.Build.Equipment,Color.Wheat);
                caller.Reply(FamiliarText.Get("BuildBuffs")+": "+result.Build.Buffs,Color.Wheat);
                caller.Reply(FamiliarText.Get(result.BuildChanged?"BuildChanged":"BuildUnchanged"),Color.Wheat);
                caller.Reply(FamiliarText.Get("TestHits",result.Hits,result.Critical),Color.Wheat);
                foreach(var source in result.Sources)caller.Reply(source,Color.Wheat);break;
            case "boss":
                if(Main.netMode!=Terraria.ID.NetmodeID.SinglePlayer){caller.Reply(FamiliarText.Get("BossSP"),Color.Wheat);break;}
                if(data.Bosses.History.Count==0){caller.Reply(FamiliarText.Get("NoTest"),Color.Wheat);break;}
                var last=data.Bosses.History[0];caller.Reply(last.Summary,Color.Wheat);
                caller.Reply(FamiliarText.Get("BossDamage",last.Damage,(long)last.Dps),Color.Wheat);
                caller.Reply(FamiliarText.Get("BossTaken",last.Taken,last.HurtHits),Color.Wheat);
                caller.Reply(FamiliarText.Get("BossHits",last.Hits,last.Potions),Color.Wheat);
                caller.Reply(FamiliarText.Get("BossSafe",last.SafeTicks/60f),Color.Wheat);
                caller.Reply(FamiliarText.Get("Peak",(long)last.Peak),Color.Wheat);
                caller.Reply(data.Bosses.Compare(last),Color.Wheat);break;
            case "history":
                if(Main.netMode!=Terraria.ID.NetmodeID.SinglePlayer){caller.Reply(FamiliarText.Get("BossSP"),Color.Wheat);break;}
                if(data.Bosses.History.Count==0)caller.Reply(FamiliarText.Get("NoTest"),Color.Wheat);
                foreach(var entry in data.Bosses.History)caller.Reply(entry.Summary,Color.Wheat);break;
            case "stay":data.ToggleStay();break;
            case "follow":data.SetMode(FamiliarTask.Follow);break;
            case "keys":
                if(args.Length>1 && args[1].ToLowerInvariant()=="reset")
                    caller.Reply(FamiliarPlayer.RestoreShortcutDefaults()?"Familiar: O / L / K":"Familiar: no input profile",Color.Wheat);
                caller.Reply(FamiliarPlayer.KeySummary(),Color.Wheat);
                caller.Reply(data.ShortcutDiagnostics(),Color.Wheat);
                if(FamiliarPlayer.KeyConflict())caller.Reply(FamiliarText.Get("KeyConflict"),Color.Salmon);
                break;
            case "dps":caller.Reply(FamiliarText.Get("Dps",(int)combat.Dps),Color.Wheat);break;
            case "peak":caller.Reply(FamiliarText.Get("Peak",(int)combat.Peak),Color.Wheat);break;
            case "stats":caller.Reply(FamiliarText.Get("CombatStats",combat.Damage,combat.Taken,combat.Hits,combat.Critical),Color.Wheat);break;
            case "reset":data.ResetCombat();caller.Reply(FamiliarText.Get("ResetDone"),Color.Wheat);break;
            case "test":
                int duration=30;
                if(args.Length>1 && (!int.TryParse(args[1],out duration) || duration<5 || duration>300))
                {caller.Reply(FamiliarText.Get("TestRange"),Color.Salmon);break;}
                if(data.Tests.Begin(caller.Player,duration))caller.Reply(FamiliarText.Get("TestStarted",duration),Color.Wheat);
                else caller.Reply(FamiliarText.Get("TestBusy"),Color.Salmon);
                break;
            case "compare":
                if(data.Tests.Previous!=null)caller.Reply(data.Tests.Previous.Summary,Color.Wheat);
                if(data.Tests.Latest!=null)caller.Reply(data.Tests.Latest.Summary,Color.Wheat);
                caller.Reply(data.Tests.Comparison(),Color.Wheat);
                if(data.Tests.Latest!=null && data.Tests.Previous!=null)caller.Reply(data.Tests.Conditions(),Color.Wheat);
                if(data.Tests.Previous!=null && data.Tests.Latest!=null)caller.Reply(FamiliarText.Get("TestCaution"),Color.Wheat);
                break;
            case "cancel":if(data.Tests.Cancel())caller.Reply(FamiliarText.Get("TestCancelled"),Color.Wheat);break;
            default:caller.Reply(Usage,Color.Wheat);break;
        }
    }
}
