using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Pets.Familiar;

public sealed class FamiliarControls : ModSystem
{
    internal ModKeybind Journal, Lantern, Stay;
    public override void Load()
    {
        Journal = KeybindLoader.RegisterKeybind(Mod,"FamiliarJournal","O");
        Lantern = KeybindLoader.RegisterKeybind(Mod,"FamiliarLantern","L");
        Stay = KeybindLoader.RegisterKeybind(Mod,"FamiliarStay","K");
    }
}

public sealed class FamiliarPlayer : ModPlayer
{
    internal Item[] Bag = FamiliarInventory.Empty(FamiliarSettings.BagSize);
    internal Item[] Filters = FamiliarInventory.Empty(FamiliarSettings.FilterSize);
    internal bool AutoCollect = true, AutoDeposit = true, Quiet, MemeEnabled = true;
    internal bool SearchOre = true, SearchChests = true, ShowMarkers = true, Celebrations = true;
    internal bool CombatDialogue = true, AmbientDialogue = true;
    internal bool Guidance=true, DangerWarnings=true;
    internal FamiliarLightStyle LightStyle;
    internal Vector2 LightPoint;
    internal readonly FamiliarOreRules OreRules=new();
    internal int TalkFrequency = 60, LanternBrightness = 100;
    // Normalized position within the available UI area; survives UI-scale changes.
    internal float JournalX = .63f, JournalY = .64f;
    internal string SkinId = FamiliarSkins.DefaultId;
    internal int Bond, FedTicks;
    internal bool LightMode, StayMode, JournalOpen;
    internal ulong LastBond, LastHurt;
    internal int PetIndex = -1;
    private bool leftDown,rightDown;
    private bool journalDown,lanternDown,stayDown;
    private bool padJournalDown,padLanternDown,padStayDown;
    internal ulong ManualPauseUntil;
    internal readonly FamiliarDiscoveries Discoveries = new();
    internal Point? SortAnchor;
    internal bool SortingRequested;
    internal Vector2 StayPoint;
    internal readonly FamiliarCombat Combat = new();
    internal readonly FamiliarTimedTests Tests = new();
    internal readonly FamiliarSourceBook Sources = new();
    internal readonly FamiliarBossHistory Bosses = new();
    internal FamiliarPet ActivePet
    {
        get {
            if (Player.dead || !Player.HasBuff(ModContent.BuffType<FamiliarBuff>())) return null;
            if (PetIndex >= 0 && PetIndex < Main.maxProjectiles && Main.projectile[PetIndex] is {active:true} p &&
                p.owner == Player.whoAmI && p.ModProjectile is FamiliarPet pet) return pet;
            // Resolve the new index after a respawn/reload, rather than losing a command.
            foreach(var candidate in Main.ActiveProjectiles)
                if(candidate.owner==Player.whoAmI && candidate.ModProjectile is FamiliarPet found)
                {PetIndex=candidate.whoAmI;return found;}
            PetIndex=-1;return null;
        }
    }
    public override void Initialize()
    {
        Bag = FamiliarInventory.Empty(FamiliarSettings.BagSize); Filters = FamiliarInventory.Empty(FamiliarSettings.FilterSize);
        AutoCollect = AutoDeposit = MemeEnabled = SearchOre = SearchChests = ShowMarkers = Celebrations = CombatDialogue = AmbientDialogue = true;
        Quiet = false; Bond = 0; TalkFrequency = 60; LanternBrightness = 100;
        JournalX = .63f; JournalY = .64f;
        SkinId = FamiliarSkins.DefaultId;
    }
    public override void SaveData(TagCompound tag)
    {
        tag["bossHistoryV1"] = Bosses.Save();
        OreRules.Save(tag);tag["guidance"]=Guidance;tag["dangerWarnings"]=DangerWarnings;tag["lightStyle"]=(int)LightStyle;
        tag["bag"] = FamiliarInventory.Save(Bag); tag["filters"] = FamiliarInventory.Save(Filters);
        tag["skin"] = SkinId; tag["bond"] = Bond; tag["fed"] = FedTicks; tag["autoCollect"] = AutoCollect;
        tag["autoDeposit"] = AutoDeposit; tag["quiet"] = Quiet; tag["meme"] = MemeEnabled;
        tag["search"] = SearchOre || SearchChests; tag["searchOre"] = SearchOre; tag["searchChests"] = SearchChests;
        tag["showMarkers"] = ShowMarkers; tag["celebrations"] = Celebrations;
        tag["combatDialogue"] = CombatDialogue; tag["ambientDialogue"] = AmbientDialogue;
        tag["talkFrequency"] = TalkFrequency; tag["lanternBrightness"] = LanternBrightness;
        tag["journalX"] = JournalX; tag["journalY"] = JournalY;
    }
    public override void LoadData(TagCompound tag)
    {
        if(tag.ContainsKey("bossHistoryV1"))Bosses.Load(tag.GetList<TagCompound>("bossHistoryV1"));
        OreRules.Load(tag);Guidance=!tag.ContainsKey("guidance")||tag.GetBool("guidance");
        DangerWarnings=!tag.ContainsKey("dangerWarnings")||tag.GetBool("dangerWarnings");
        LightStyle=(FamiliarLightStyle)Math.Clamp(tag.GetInt("lightStyle"),0,3);
        Bag = FamiliarInventory.Load(tag,"bag",FamiliarSettings.BagSize);
        Filters = FamiliarInventory.Load(tag,"filters",FamiliarSettings.FilterSize);
        SkinId = FamiliarSkins.Resolve(tag.GetString("skin")).Id; Bond = Math.Clamp(tag.GetInt("bond"),0,1000); FedTicks = Math.Clamp(tag.GetInt("fed"),0,36000);
        if(tag.ContainsKey("autoCollect")) AutoCollect = tag.GetBool("autoCollect");
        if(tag.ContainsKey("autoDeposit")) AutoDeposit = tag.GetBool("autoDeposit");
        Quiet = tag.GetBool("quiet"); if(tag.ContainsKey("meme")) MemeEnabled = tag.GetBool("meme");
        bool oldSearch = !tag.ContainsKey("search") || tag.GetBool("search");
        SearchOre = tag.ContainsKey("searchOre") ? tag.GetBool("searchOre") : oldSearch;
        SearchChests = tag.ContainsKey("searchChests") ? tag.GetBool("searchChests") : oldSearch;
        ShowMarkers = !tag.ContainsKey("showMarkers") || tag.GetBool("showMarkers");
        Celebrations = !tag.ContainsKey("celebrations") || tag.GetBool("celebrations");
        CombatDialogue = !tag.ContainsKey("combatDialogue") || tag.GetBool("combatDialogue");
        AmbientDialogue = !tag.ContainsKey("ambientDialogue") || tag.GetBool("ambientDialogue");
        if(tag.ContainsKey("talkFrequency")) TalkFrequency = Math.Clamp(tag.GetInt("talkFrequency"),0,100);
        if(tag.ContainsKey("lanternBrightness")) LanternBrightness = Math.Clamp(tag.GetInt("lanternBrightness"),0,100);
        JournalX = LoadPosition(tag,"journalX",.63f); JournalY = LoadPosition(tag,"journalY",.64f);
    }
    private static float LoadPosition(TagCompound tag,string key,float fallback)
    {
        if(!tag.ContainsKey(key))return fallback;
        float value=tag.GetFloat(key);return float.IsFinite(value)?Math.Clamp(value,0f,1f):fallback;
    }
    public override void OnEnterWorld()
    {
        JournalOpen = LightMode = StayMode = SortingRequested = false; SortAnchor = null; PetIndex = -1;
        LastBond = LastHurt = ManualPauseUntil = 0; Combat.Reset(); Sources.Clear(); Tests.Clear(); Discoveries.Clear(); Bosses.ResetAttempt();
        journalDown=lanternDown=stayDown=padJournalDown=padLanternDown=padStayDown=false;
    }
    private bool ShortcutsAllowed => Player.whoAmI==Main.myPlayer && !Main.gameMenu && Main.hasFocus &&
        !Main.drawingPlayerChat && !Main.blockInput && !Main.mapFullscreen && !Main.editChest && !Main.editSign && !Main.ingameOptionsWindow && !Main.inFancyUI &&
        !PlayerInput.WritingText && !PlayerInput.CurrentlyRebinding && !Player.dead;
    private static bool KeyboardDown(ModKeybind binding)
    {
        // Respect the actual assigned key, including a user's custom remapping.
        foreach(string name in binding.GetAssignedKeys())
            if(Enum.TryParse<Keys>(name,true,out var key) && key!=Keys.None && Main.keyState.IsKeyDown(key))return true;
        return false;
    }
    private static bool Edge(bool current,ref bool previous)
    {bool edge=current&&!previous;previous=current;return edge;}
    internal void PollKeyboard()
    {
        var keys=ModContent.GetInstance<FamiliarControls>();
        if(keys.Journal==null || keys.Lantern==null || keys.Stay==null)return;
        bool journal=Edge(KeyboardDown(keys.Journal),ref journalDown);
        bool light=Edge(KeyboardDown(keys.Lantern),ref lanternDown);
        bool stay=Edge(KeyboardDown(keys.Stay),ref stayDown);
        // Latches are updated even when input is blocked: typing or holding a key
        // while leaving a menu must not fire a delayed action.
        if(!ShortcutsAllowed || ActivePet==null)return;
        Dispatch(journal,light,stay);
    }
    private void Dispatch(bool journal,bool light,bool stay)
    {
        // If a player assigns the same key to several cat actions, do only one.
        if(journal)ToggleJournal();else if(light)ToggleLantern();else if(stay)ToggleStay();
    }
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        bool left=triggersSet.MouseLeft,right=triggersSet.MouseRight;
        bool leftEdge=Edge(left,ref leftDown),rightEdge=Edge(right,ref rightDown);
        PollKeyboard();
        var keys=ModContent.GetInstance<FamiliarControls>();
        bool pad=PlayerInput.UsingGamepad;
        bool j=Edge(pad&&keys.Journal.Current,ref padJournalDown);
        bool l=Edge(pad&&keys.Lantern.Current,ref padLanternDown);
        bool k=Edge(pad&&keys.Stay.Current,ref padStayDown);
        if(!ShortcutsAllowed || ActivePet is not {} pet)return;
        if(pad)Dispatch(j,l,k);
        if (!Main.playerInventory && !Player.mouseInterface && Main.mouseItem.IsAir && pet.Hovered && Player.Distance(pet.Projectile.Center)<FamiliarSettings.InteractionRange)
        {
            if(left) {Player.controlUseItem=false;triggersSet.MouseLeft=false;}
            if(right) {Player.controlUseTile=false;triggersSet.MouseRight=false;}
            if(leftEdge)pet.PetClick();
            if(rightEdge){Main.mouseRightRelease=false;ToggleJournal();}
        }
    }
    internal void ToggleJournal()
    {
        if(JournalOpen){JournalOpen=false;return;}
        if(Player.chest != -1 || ActivePet==null)return;
        JournalOpen=true;Main.playerInventory=true;Recipe.FindRecipes();
    }
    internal void ToggleLantern()=>SetMode(LightMode?FamiliarTask.Follow:FamiliarTask.Light);
    internal void ToggleStay()=>SetMode(StayMode?FamiliarTask.Follow:FamiliarTask.Wait);
    internal void SetMode(FamiliarTask mode)
    {
        if(ActivePet is not {} pet)return;
        LightMode=mode==FamiliarTask.Light;StayMode=mode==FamiliarTask.Wait;
        if(LightMode){Vector2 delta=Main.playerInventory?new Vector2(Player.direction*48,-32):Main.MouseWorld-Player.Center;
            if(delta.LengthSquared()>480*480)delta=Vector2.Normalize(delta)*480;
            LightPoint=Player.Center+delta;pet.Brain.ResetLight();}
        if(StayMode)StayPoint=pet.Projectile.Center;
        SortingRequested=false;SortAnchor=null;
        // A recall is an explicit command, not a request to immediately resume searching.
        ManualPauseUntil=Main.GameUpdateCount+180;
        pet.CancelJob();
        Main.NewText(ModeLabel,Color.Wheat);
    }
    internal static string KeySummary()
    {
        var k=ModContent.GetInstance<FamiliarControls>();
        string Display(ModKeybind bind)=>string.Join("/",bind.GetAssignedKeys());
        return FamiliarText.Get("BoundKeys",Display(k.Journal),Display(k.Lantern),Display(k.Stay));
    }
    internal static bool KeyConflict()
    {
        var k=ModContent.GetInstance<FamiliarControls>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var profile=PlayerInput.CurrentProfile;
        if(profile!=null && profile.InputModes.TryGetValue(InputMode.Keyboard,out var config) &&
            config.KeyStatus.TryGetValue("Inventory",out var inventoryKeys))
            foreach(var key in inventoryKeys)seen.Add(key);
        foreach(var binding in new[]{k.Journal,k.Lantern,k.Stay})
            foreach(var key in binding.GetAssignedKeys())if(!seen.Add(key))return true;
        return false;
    }
    internal string LightStyleLabel=>FamiliarText.Get("Light"+LightStyle);
    internal string ModeLabel=>FamiliarText.Get(LightMode?"ModeLight":StayMode?"ModeWait":"ModeFollow")+(LightMode?" · "+LightStyleLabel:"");
    internal void ChangeLightStyle(FamiliarLightStyle style){LightStyle=style;if(LightMode)SetMode(style==FamiliarLightStyle.Point?FamiliarTask.Follow:FamiliarTask.Light);}
    internal void SelectSkin(string id){SkinId=FamiliarSkins.Resolve(id).Id;}
    internal void PetBond()
    {
        ulong now = Main.GameUpdateCount;
        if (LastBond != 0 && now - LastBond < FamiliarSettings.BondCooldown) return;
        Bond = Math.Min(1000,Bond+1); LastBond = now;
    }
    internal bool CanFeed => Main.netMode==NetmodeID.SinglePlayer && ActivePet!=null && FedTicks<=32400 && !Main.mouseItem.IsAir && !Main.mouseItem.favorited && Main.mouseItem.consumable && Main.mouseItem.type<ItemID.Sets.IsFood.Length && ItemID.Sets.IsFood[Main.mouseItem.type];
    internal void Feed()
    {
        if(!CanFeed)return;
        var food=Main.mouseItem;
        if(!ItemLoader.ConsumeItem(food,Player))return;
        if(--food.stack<=0)food.TurnToAir();
        FedTicks=36000;Bond=Math.Min(1000,Bond+5);ActivePet.Joy();ActivePet.Say(FamiliarSpeech.Fed);Recipe.FindRecipes();
    }
    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer) return;
        Combat.Tick();
        var completed=Bosses.Tick(Player,ActivePet!=null);
        if(completed!=null)ReportBoss(completed);
        if(FedTicks>0)FedTicks--;
        if (ActivePet == null || Player.dead)
        {
            if(!Player.dead && Player.HasBuff(ModContent.BuffType<FamiliarBuff>()))return;
            JournalOpen = LightMode = StayMode = SortingRequested = false; SortAnchor = null;
            if(Tests.Cancel()) Main.NewText(FamiliarText.Get("TestCancelled"),Color.Wheat);
            return;
        }
        if(Tests.Tick(Player))
        {
            Main.NewText(Tests.Latest.Summary,Color.Wheat); ActivePet.Say(FamiliarSpeech.TestComplete);
        }
        if (!Main.playerInventory || Player.chest != -1) JournalOpen = false;
        if (Main.netMode != NetmodeID.SinglePlayer || !AutoCollect || Main.playerInventory || Player.chest != -1 ||
            !Main.mouseItem.IsAir || ActivePet.Brain.BossActive || Main.GameUpdateCount % FamiliarSettings.TransferInterval != 0) return;
        bool changed = false;
        // Never touch hotbar, coins, ammunition, favorite items or equipment.
        for (int i=10;i<Math.Min(50,Player.inventory.Length);i++)
            if (FamiliarInventory.Matches(Player.inventory[i],Filters))
                changed |= FamiliarInventory.Transfer(ref Player.inventory[i],Bag)>0;
        if(changed) Recipe.FindRecipes();
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Player.whoAmI != Main.myPlayer || ActivePet == null || (target.friendly && target.type != NPCID.TargetDummy) || damageDone <= 0) return;
        Combat.Hit(damageDone,hit.Crit);
        Tests.Hit(Player,target,damageDone,hit.Crit);
        Bosses.Hit(damageDone);
    }
    public override void OnHurt(Player.HurtInfo info)
    {
        LastHurt = Main.GameUpdateCount;
        if(Player.whoAmI == Main.myPlayer && ActivePet != null) {Combat.Hurt(info.Damage);Tests.Hurt(info.Damage);Bosses.Hurt(info.Damage);}
    }
    private bool TrackSource(NPC target,int damage)=>Player.whoAmI==Main.myPlayer && ActivePet!=null && (!target.friendly || target.type==NPCID.TargetDummy) && damage>0;
    public override void OnHitNPCWithItem(Item item,NPC target,NPC.HitInfo hit,int damageDone)
    {if(TrackSource(target,damageDone))RecordSource(FamiliarDamageSource.Direct(item),damageDone);}
    public override void OnHitNPCWithProj(Projectile proj,NPC target,NPC.HitInfo hit,int damageDone)
    {if(TrackSource(target,damageDone))RecordSource(FamiliarDamageSource.Projectile(proj),damageDone);}
    private void RecordSource(FamiliarDamageSource source,int damage)
    {Sources.Add(source,damage);Tests.Source(source,damage);}
    public override void UpdateDead()
    {
        if(Player.whoAmI!=Main.myPlayer)return;
        var result=Bosses.Tick(Player,false);if(result!=null)ReportBoss(result);
        Tests.Cancel();
    }
    internal void ResetCombat(){Combat.Reset();Sources.Clear();}
    private void ReportBoss(FamiliarBossResult result)
    {
        Main.NewText(result.Summary,Color.Wheat);
        Main.NewText(FamiliarText.Get("BossOpenJournal"),Color.Wheat);
        if(ActivePet is {} pet)
        {
            if(result.Outcome==1 && Celebrations){pet.Joy();pet.Say(FamiliarSpeech.Victory);}
            else if(result.Outcome==0)pet.Say(FamiliarSpeech.Cancelled);
        }
    }

}
