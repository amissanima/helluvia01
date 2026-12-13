using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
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
    internal FamiliarCare Care = new();
    internal FamiliarWork Work = new();
    internal FamiliarHabits Habits = new();
    private bool workClickConsumed;
    internal bool AutoTorchAllowed()=>Work.AutoTorch && Care.Autonomy>0 && (Player.ZoneDirtLayerHeight || Player.ZoneRockLayerHeight) && !Player.ZoneUnderworldHeight;
    internal int HelpPageRequest;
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
    private string shortcutStatus="not polled";
    private int shortcutUiPolls,shortcutTriggerPolls,shortcutDispatches;
    private string shortcutLastAction="none";
    private bool shortcutInputBlocked;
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
        Care=new FamiliarCare();Work=new FamiliarWork();Habits=new FamiliarHabits();
        Bag = FamiliarInventory.Empty(FamiliarSettings.BagSize); Filters = FamiliarInventory.Empty(FamiliarSettings.FilterSize);
        AutoCollect = AutoDeposit = MemeEnabled = SearchOre = SearchChests = ShowMarkers = Celebrations = CombatDialogue = AmbientDialogue = true;
        Quiet = false; Bond = 0; TalkFrequency = 60; LanternBrightness = 100;
        JournalX = .63f; JournalY = .64f;
        SkinId = FamiliarSkins.DefaultId;
    }
    public override void SaveData(TagCompound tag)
    {
        Care.Save(tag);Work.Save(tag);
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
        Care.Load(tag);Work.Load(tag);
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
        JournalOpen = LightMode = StayMode = SortingRequested = false; SortAnchor = null; PetIndex = -1; HelpPageRequest=0;
        Work.ResetSession();Habits.Reset();workClickConsumed=false;
        LastBond = LastHurt = ManualPauseUntil = 0; Combat.Reset(); Sources.Clear(); Tests.Clear(); Discoveries.Clear(); Bosses.ResetAttempt();
        journalDown=lanternDown=stayDown=false;shortcutInputBlocked=false;
        shortcutStatus="not polled";shortcutUiPolls=shortcutTriggerPolls=shortcutDispatches=0;shortcutLastAction="none";
    }
    private bool ShortcutsAllowed => Player.whoAmI==Main.myPlayer && !Main.gameMenu && Main.hasFocus &&
        !Main.drawingPlayerChat && !Main.blockInput && !Main.mapFullscreen && !Main.editChest && !Main.editSign && !Main.ingameOptionsWindow && !Main.inFancyUI &&
        !PlayerInput.WritingText && !PlayerInput.CurrentlyRebinding && !Player.dead;
    // FNA may report layout-dependent key codes on Windows. The fallback reads
    // only the currently configured letter shortcuts, only in the focused game.
    // No hooks, background input monitoring or recording of keystrokes.
    [DllImport("user32.dll", EntryPoint="GetAsyncKeyState")]
    private static extern short WindowsKeyState(int virtualKey);
    private static bool windowsKeyFallbackUnavailable;
    private static bool IsLetterDown(Keys key, KeyboardState state)
    {
        if(state.IsKeyDown(key))return true;
        if(!OperatingSystem.IsWindows() || windowsKeyFallbackUnavailable || !Main.hasFocus || (int)key<(int)Keys.A || (int)key>(int)Keys.Z)return false;
        try{return WindowsKeyState((int)key)<0;}
        catch(DllNotFoundException){windowsKeyFallbackUnavailable=true;}
        catch(EntryPointNotFoundException){windowsKeyFallbackUnavailable=true;}
        return false;
    }
    private static List<string> Assigned(ModKeybind binding,InputMode mode)
    {
        if(binding==null || PlayerInput.CurrentProfile==null || !PlayerInput.CurrentProfile.InputModes.ContainsKey(mode))return new List<string>();
        try{return binding.GetAssignedKeys(mode);}
        catch(KeyNotFoundException){return new List<string>();}
    }
    private static List<string> EffectiveKeys(ModKeybind binding,Keys fallback,bool inventory)
    {
        var game=Assigned(binding,InputMode.Keyboard);
        var ui=Assigned(binding,InputMode.KeyboardUI);
        // Missing bindings can occur after installing a mod into an existing profile.
        if(game.Count==0 && ui.Count==0)return new List<string>{fallback.ToString()};
        var names=new List<string>(game);
        if(inventory)foreach(string key in ui)if(!names.Contains(key))names.Add(key);
        return names;
    }
    private static bool KeyboardDown(ModKeybind binding,Keys fallback,KeyboardState state)
    {
        foreach(string name in EffectiveKeys(binding,fallback,Main.playerInventory))
            if(Enum.TryParse<Keys>(name,true,out var key) && key!=Keys.None && IsLetterDown(key,state))return true;
        return false;
    }
    private static bool NativePress(ModKeybind binding)
    {
        if(binding==null)return false;
        try{return binding.JustPressed;}
        catch(KeyNotFoundException){return false;}
    }
    private static bool Edge(bool current,ref bool previous)
    {bool edge=current&&!previous;previous=current;return edge;}
    private string ShortcutBlock(bool fromTriggers)
    {
        if(!Main.hasFocus)return "focus";
        if(Main.gameMenu || Main.ingameOptionsWindow || Main.inFancyUI || Main.mapFullscreen)return "menu/map";
        if(Main.drawingPlayerChat || Main.editChest || Main.editSign || PlayerInput.WritingText)return "text entry";
        if(PlayerInput.CurrentlyRebinding)return "rebinding";
        if(Player.dead)return "dead";
        // ProcessTriggers is the gameplay input hook. Raw UI polling must also
        // respect global input capture by another UI or mod.
        if(!fromTriggers && Main.blockInput)return "blockInput";
        return null;
    }
    internal void PollKeyboard(bool fromTriggers=false)
    {
        if(Main.dedServ || Player.whoAmI!=Main.myPlayer)return;
        if(fromTriggers)shortcutTriggerPolls++;else shortcutUiPolls++;
        var keys=ModContent.GetInstance<FamiliarControls>();
        if(keys.Journal==null || keys.Lantern==null || keys.Stay==null){shortcutStatus="not registered";return;}
        string block=ShortcutBlock(fromTriggers);
        if(block!=null)
        {
            // Do not overwrite the last gameplay diagnostic while entering /pet keys.
            if(block!="text entry")shortcutStatus=block;
            if(!Main.hasFocus){shortcutInputBlocked=true;return;}
            // Latch ONLY the three configured actions while input is captured;
            // never dispatch an action during text entry or rebinding.
            var held=Keyboard.GetState();
            journalDown=KeyboardDown(keys.Journal,Keys.O,held);
            lanternDown=KeyboardDown(keys.Lantern,Keys.L,held);
            stayDown=KeyboardDown(keys.Stay,Keys.K,held);
            return;
        }
        KeyboardState state=Keyboard.GetState();
        bool journalHeld=KeyboardDown(keys.Journal,Keys.O,state);
        bool lightHeld=KeyboardDown(keys.Lantern,Keys.L,state);
        bool stayHeld=KeyboardDown(keys.Stay,Keys.K,state);
        bool journal=Edge(journalHeld,ref journalDown);
        bool light=Edge(lightHeld,ref lanternDown);
        bool stay=Edge(stayHeld,ref stayDown);
        if(shortcutInputBlocked){shortcutInputBlocked=false;return;}
        if(ActivePet==null){shortcutStatus="no active pet";return;}
        shortcutStatus="ready";
        if(fromTriggers)
        {
            journal|=!journalHeld && NativePress(keys.Journal);
            light|=!lightHeld && NativePress(keys.Lantern);
            stay|=!stayHeld && NativePress(keys.Stay);
        }
        Dispatch(journal,light,stay);
    }
    private void Dispatch(bool journal,bool light,bool stay)
    {
        if(journal){shortcutDispatches++;shortcutLastAction="journal";ToggleJournal();}
        else if(light){shortcutDispatches++;shortcutLastAction="light";ToggleLantern();}
        else if(stay){shortcutDispatches++;shortcutLastAction="stay";ToggleStay();}
    }
    internal string ShortcutDiagnostics()=>"[hotkeys 0.8.2] state="+shortcutStatus+"; UI="+shortcutUiPolls+"; triggers="+shortcutTriggerPolls+"; actions="+shortcutDispatches+"; last="+shortcutLastAction;
    internal static bool RestoreShortcutDefaults()
    {
        var profile=PlayerInput.CurrentProfile;
        if(profile==null)return false;
        var controls=ModContent.GetInstance<FamiliarControls>();
        foreach(var mode in new[]{InputMode.Keyboard,InputMode.KeyboardUI})
        {
            if(!profile.InputModes.TryGetValue(mode,out var config))continue;
            config.KeyStatus[controls.Mod.Name+"/FamiliarJournal"]=new List<string>{"O"};
            config.KeyStatus[controls.Mod.Name+"/FamiliarLantern"]=new List<string>{"L"};
            config.KeyStatus[controls.Mod.Name+"/FamiliarStay"]=new List<string>{"K"};
        }
        return true;
    }
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        bool left=triggersSet.MouseLeft,right=triggersSet.MouseRight;
        bool leftEdge=Edge(left,ref leftDown),rightEdge=Edge(right,ref rightDown);
        PollKeyboard(fromTriggers:true);
        if(!left&&!right)workClickConsumed=false;
        if(!ShortcutsAllowed || ActivePet is not {} pet)return;
        // Reserve the targeting click through release; do not swing the held item.
        if(Work.HandleAim(this,left,right,leftEdge,rightEdge))workClickConsumed=true;
        if(workClickConsumed || (Work.Aim!=FamiliarWorkKind.None && (left||right)))
        {Player.controlUseItem=false;Player.controlUseTile=false;triggersSet.MouseLeft=false;triggersSet.MouseRight=false;Main.mouseRightRelease=false;return;}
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
        Work.Cancel();JournalOpen=true;Main.playerInventory=true;Recipe.FindRecipes();
    }
    internal bool OpenHelp(int page)
    {
        if(Player.chest!=-1 || ActivePet==null)return false;
        Work.Cancel();JournalOpen=true;Main.playerInventory=true;HelpPageRequest=page;Recipe.FindRecipes();return true;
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
        string Display(ModKeybind bind,Keys fallback)
        {
            var names=EffectiveKeys(bind,fallback,true);
            bool missing=Assigned(bind,InputMode.Keyboard).Count==0 && Assigned(bind,InputMode.KeyboardUI).Count==0;
            return (names.Count==0?"—":string.Join("/",names))+(missing?" (default)":"");
        }
        return FamiliarText.Get("BoundKeys",Display(k.Journal,Keys.O),Display(k.Lantern,Keys.L),Display(k.Stay,Keys.K));
    }
    internal static bool KeyConflict()
    {
        var k=ModContent.GetInstance<FamiliarControls>();
        var profile=PlayerInput.CurrentProfile;
        foreach(var mode in new[]{InputMode.Keyboard,InputMode.KeyboardUI})
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(profile!=null && profile.InputModes.TryGetValue(mode,out var config) &&
                config.KeyStatus.TryGetValue("Inventory",out var inventoryKeys))
                foreach(var key in inventoryKeys)seen.Add(key);
            foreach(var pair in new[]{(k.Journal,Keys.O),(k.Lantern,Keys.L),(k.Stay,Keys.K)})
            {
                var assigned=new HashSet<string>(EffectiveKeys(pair.Item1,pair.Item2,mode==InputMode.KeyboardUI),StringComparer.OrdinalIgnoreCase);
                foreach(var key in assigned)if(!seen.Add(key))return true;
            }
        }
        return false;
    }
    internal string LightStyleLabel=>FamiliarText.Get("Light"+LightStyle);
    internal string ModeLabel=>FamiliarText.Get(LightMode?"ModeLight":StayMode?"ModeWait":ActivePet?.Task==FamiliarTask.Collect?"ModeCollect":ActivePet?.Task==FamiliarTask.Deliver?"ModeDeliver":ActivePet?.Task==FamiliarTask.Work?"ModeWork":ActivePet?.Task==FamiliarTask.Rest?"ModeRest":"ModeFollow")+(LightMode?" · "+LightStyleLabel:"");
    internal void ChangeLightStyle(FamiliarLightStyle style){LightStyle=style;if(LightMode)SetMode(style==FamiliarLightStyle.Point?FamiliarTask.Follow:FamiliarTask.Light);}
    internal void SelectSkin(string id){SkinId=FamiliarSkins.Resolve(id).Id;}
    internal void PetBond()
    {
        ulong now = Main.GameUpdateCount;
        if (LastBond != 0 && now - LastBond < FamiliarSettings.BondCooldown) return;
        int before=Bond;Bond = Math.Min(1000,Bond+1); LastBond = now;
        if(before<100 && Bond>=100 && ActivePet is {} pet){pet.Joy();pet.Say(FamiliarSpeech.Bonded);}
    }
    internal bool CanFeed => Main.netMode==NetmodeID.SinglePlayer && ActivePet!=null && FedTicks<=32400 && !Main.mouseItem.IsAir && !Main.mouseItem.favorited && Main.mouseItem.consumable && Main.mouseItem.type<ItemID.Sets.IsFood.Length && ItemID.Sets.IsFood[Main.mouseItem.type];
    internal void Feed()
    {
        if(!CanFeed)return;
        var food=Main.mouseItem;bool favorite=Care.Likes(food);
        if(!ItemLoader.ConsumeItem(food,Player))return;
        if(--food.stack<=0)food.TurnToAir();
        FedTicks=36000;Bond=Math.Min(1000,Bond+(favorite?8:5));ActivePet.Joy();ActivePet.Say(favorite?FamiliarSpeech.FavoriteFed:FamiliarSpeech.Fed);Recipe.FindRecipes();
    }
    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer) return;
        Combat.Tick();
        var completed=Bosses.Tick(Player,ActivePet!=null);
        if(completed!=null)ReportBoss(completed);
        if(FedTicks>0)FedTicks--;
        var activePet=ActivePet;
        if (activePet == null || Player.dead)
        {
            if(!Player.dead && Player.HasBuff(ModContent.BuffType<FamiliarBuff>()))return;
            JournalOpen = LightMode = StayMode = SortingRequested = false; SortAnchor = null;Work.Cancel();
            if(Tests.Cancel()) Main.NewText(FamiliarText.Get("TestCancelled"),Color.Wheat);
            return;
        }
        if(Tests.Tick(Player))
        {
            Main.NewText(Tests.Latest.Summary,Color.Wheat); ActivePet.Say(FamiliarSpeech.TestComplete);
        }
        if (!Main.playerInventory || Player.chest != -1) JournalOpen = false;
        if (!AutoCollect || !FamiliarActivity.MayAuto(this,activePet) ||
            (activePet.Task is FamiliarTask.Collect or FamiliarTask.Deposit or FamiliarTask.Deliver or FamiliarTask.Sort or FamiliarTask.Work) ||
            Main.GameUpdateCount % (ulong)(FamiliarSettings.TransferInterval+(100-Care.Autonomy)) != 0) return;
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
        Work.Cancel();Habits.Clear();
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
