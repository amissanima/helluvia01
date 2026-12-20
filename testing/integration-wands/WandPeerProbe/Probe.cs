using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.GameInput;
using Terraria.IO;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands;
using helluvia01.Content.Mechanics.TinkerWands.Items;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;

namespace WandPeerProbe;

public sealed class PeerMod : Mod { }

public sealed class Probe : ModSystem
{
    internal static string Root, Role;
    internal static bool Ready, Press;
    internal static string Scenario;
    static bool fired, capture, captured, gearArmed;
    internal static bool GearActive => Scenario == "gear" && gearArmed && Role == "owner";
    internal static void RequestFrame() => capture=true;
    internal static NoitaWandBase Equip(string wandName, params string[] deck) {
        var p=Main.LocalPlayer;
        p.selectedItem=0; p.inventory[0]=new Item(ModContent.Find<ModItem>("helluvia01/"+wandName).Type);
        var wand=(NoitaWandBase)p.HeldItem.ModItem;
        for (int i=0;i<deck.Length;i++) wand.SpellSlots[i]=new Item(ModContent.Find<ModItem>("helluvia01/NoitaSpell_"+deck[i]).Type);
        wand.RebuildEngine(); return wand;
    }
    public override void Load() => Main.OnPostDraw += Frame;
    public override void Unload() {
        Main.OnPostDraw -= Frame;
        MinaRefuge.ClearWarpProbe();
    }
    public override void ModifyScreenPosition() {
        if (Ready && Scenario=="mina-refuge") MinaRefuge.CenterDashCamera();
        if (Ready && Scenario=="mina-palm") MinaPalm.Camera();
    }
    static void Frame(GameTime _) {
        if (Root!=null && Scenario is ("mina-refuge" or "mina-palm") && !Main.dedServ) {
            ArmorMotion.KeepPrivateClientUpdating();
            if (Ready && Scenario=="mina-refuge") MinaRefuge.Draw();
            if (Ready && Scenario=="mina-palm") MinaPalm.Draw();
        }
        if (Scenario=="stress" && Ready) Stress.Draw();
        if (Scenario=="preview" && Ready && Role=="owner") Preview.Draw();
        if (Root!=null && ArmorMotion.Selected && Role=="owner") {
            ArmorMotion.KeepPrivateClientUpdating();
            if (Ready) ArmorMotion.Draw();
        }
        if (!capture || captured || Main.dedServ) return;
        captured=true;
        var (w,h)=SaveFrame("cast-frame.png");
        Record("frame",new { w,h });
    }
    internal static (int w,int h) SaveFrame(string filename) {
        var device=Main.instance.GraphicsDevice;
        int w=device.PresentationParameters.BackBufferWidth,h=device.PresentationParameters.BackBufferHeight;
        var pixels=new Color[w*h]; device.GetBackBufferData(pixels);
        for(int i=0;i<pixels.Length;i++) pixels[i].A=255;
        using var tex=new Microsoft.Xna.Framework.Graphics.Texture2D(device,w,h); tex.SetData(pixels);
        using var stream=File.Create(Path.Combine(Root,Role,filename)); tex.SaveAsPng(stream,w,h);
        return (w,h);
    }
    static readonly HashSet<string> seen = new();
    internal static void Record(string kind, object data) {
        File.AppendAllText(Path.Combine(Root, Role, "events.jsonl"), JsonSerializer.Serialize(new { kind, data, pid=Environment.ProcessId, tick=Main.GameUpdateCount }) + "\n");
    }
    static string FixtureName => Role == "observer" ? "ModWitness" : "ModTester";
    static bool Same(string a,string b) => string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
    public override void PostSetupContent() {
        Root = Environment.GetEnvironmentVariable("WAND_TEST_ROOT");
        Role = Environment.GetEnvironmentVariable("WAND_TEST_ROLE");
        Scenario = Environment.GetEnvironmentVariable("WAND_TEST_SCENARIO") ?? "trigger";
        if (Root == null) return;
        // SubworldLibrary starts named-pipe child processes with the parent environment.
        if (Environment.GetCommandLineArgs().Contains("-subworld")) { Root=null; return; }
        if (!(Role is "owner" or "observer" or "server") || !Same(Main.SavePath,Path.Combine(Root,Role)) || !File.Exists(Path.Combine(Root,"private-run"))) throw new InvalidOperationException("Refusing non-test profile");
        var target=ModLoader.GetMod("helluvia01");
        var modFile=typeof(Mod).GetProperty("File",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(target);
        string loadedPath=((Terraria.ModLoader.Core.TmodFile)modFile).path;
        if (loadedPath==null || !Same(loadedPath,Path.Combine(Main.SavePath,"Mods","helluvia01.tmod"))) throw new IOException("Unexpected loaded package: "+loadedPath);
        Record("loaded",new { profile=Main.SavePath, loadedPath, mvid=target.Code.ManifestModule.ModuleVersionId });
        if (Main.dedServ) return;
        if (Scenario=="mina-refuge" && Role=="owner") MinaRefuge.InstallWarpProbe();
        var path=Path.Combine(Root,Role,"Players",FixtureName+".plr");
        if (!Same(path,Path.Combine(Main.PlayerPath,FixtureName+".plr")) || File.Exists(path)) throw new IOException("Unexpected player destination");
        var data = new PlayerFileData(path,false) { Metadata=FileMetadata.FromCurrentSettings(FileType.Player), Player=new Player { name=FixtureName } };
        Player.SavePlayer(data,skipMapSave:true);
        var verified=Player.GetFileData(path,false);
        if (verified.Player.name!=FixtureName || verified.Player.loadStatus!=0 || verified.IsCloudSave || !Same(verified.Path,path)) throw new InvalidDataException("Player fixture did not round-trip");
        Record("fixture",new { path, name=verified.Player.name });
    }
    static bool lastButton;
    public override void PostUpdateInput() {
        if (Scenario!="stress" || Role!="owner" || !Ready || Main.gameMenu) return;
        var pack=PlayerInput.Triggers;
        pack.Old.Reset(); pack.Current.Reset();
        pack.Old.KeyStatus["MouseLeft"]=lastButton; pack.Current.KeyStatus["MouseLeft"]=Press;
        pack.Update(); lastButton=Press;
        Main.mouseLeft=Press; Main.mouseRight=Main.mouseMiddle=Main.mouseXButton1=Main.mouseXButton2=false;
        PlayerInput.ScrollWheelDelta=PlayerInput.ScrollWheelDeltaForUI=0;
        var center=new Vector2(Main.screenWidth*.5f,Main.screenHeight*.5f);
        var cursor=Main.LocalPlayer.Center+new Vector2(32,-180)-Main.screenPosition;
        var screen=center+(cursor-center)*Main.GameViewMatrix.Zoom;
        Main.mouseX=PlayerInput.MouseX=(int)screen.X; Main.mouseY=PlayerInput.MouseY=(int)screen.Y;
        PlayerInput.CacheMousePositionForZoom();
    }
    public override void PostUpdateEverything() {
        if (Root==null || Main.gameMenu || Main.worldName!="ModTestWorld") return;
        if (!Main.dedServ && (!Main.LocalPlayer.active || Main.LocalPlayer.name!=FixtureName || Main.ActivePlayerFileData.IsCloudSave || !Same(Main.ActivePlayerFileData.Path,Path.Combine(Root,Role,"Players",FixtureName+".plr")))) return;
        if (!Ready) {
            if (Main.netMode != NetmodeID.MultiplayerClient && (Main.ActiveWorldFileData.IsCloudSave || !Same(Main.ActiveWorldFileData.Path,Path.Combine(Root,Role,"Worlds","ModTestWorld.wld")))) throw new InvalidDataException("Unexpected server world");
            Ready=true; Record("joined",new { world=Main.worldName, player=Main.dedServ?null:Main.LocalPlayer.name, netMode=Main.netMode, slot=Main.myPlayer });
        }
        if (Scenario=="stress") { if (Role=="owner" && !Main.dedServ) Stress.Update(); return; }
        if (Scenario=="mina-refuge") { MinaRefuge.Update(); return; }
        if (Scenario=="mina-palm") { MinaPalm.Update(); return; }
        if (Scenario=="preview") { if (Role=="owner" && !Main.dedServ) Preview.Update(); return; }
        if (ArmorMotion.Selected) { if (Role=="owner" && !Main.dedServ) ArmorMotion.Update(); return; }
        if (Role=="owner" && !fired && File.Exists(Path.Combine(Root,"fire"))) {
            var wand=Equip("ApprenticeTinkerWand",Scenario=="drill" ? new[]{"LuminousDrill"} : new[]{"SparkBoltTrigger","SparkBolt"});
            fired=true;
            if (Scenario == "gear") {
                var p = Main.LocalPlayer;
                string[] items = { "RelayweaverMask", "RelayweaverMantle", "RelayweaverTreads", "AetherRectifier", "FusekeepersLoupe" };
                for (int i = 0; i < items.Length; i++)
                    p.armor[i] = new Item(ModContent.Find<ModItem>("helluvia01/" + items[i]).Type);
                gearArmed = true;
            } else Press=true;
            Record("armed",new { wand=wand.FullName });
        }
        if (GearActive && Press) {
            // Run Terraria's full item-use path even when the observer window owns OS focus.
            Press = false;
            var p = Main.LocalPlayer;
            p.controlUseItem = p.releaseUseItem = true;
            var aim = p.Center + new Vector2(32, -180) - Main.screenPosition;
            Main.mouseX = (int)aim.X; Main.mouseY = (int)aim.Y;
            Record("input", new { useItem = p.controlUseItem });
            p.ItemCheck();
            p.controlUseItem = false;
        }
        foreach (Projectile p in Main.ActiveProjectiles) {
            if (p.ModProjectile is not NoitaSpellProjectileBase projectile) continue;
            var shot=projectile.Shot;
            string spell=shot?.SpellId.ToString();
            if (!seen.Add($"{p.owner}/{p.identity}/{spell}")) continue;
            capture=true;
            if (Scenario=="drill" && projectile.Name=="LuminousDrillProjectile") DrillGeometry.Observe(p,projectile);
            Record("projectile",new { owner=p.owner, identity=p.identity, type=projectile.Name, spell, damage=p.damage, payload=shot?.TriggerPayload?.Select(s=>s.SpellId.ToString()).ToArray(), crit=shot?.CritChanceBonus, payloadDamage=shot?.TriggerPayload.Select(s=>s.Damage).ToArray(), payloadCrit=shot?.TriggerPayload.Select(s=>s.CritChanceBonus).ToArray(), isWand=p.DamageType == ModContent.GetInstance<WandDamage>(), mana=GearActive ? (int?)Main.LocalPlayer.statMana : null });
        }
    }
}
public sealed class CastControls : ModPlayer {
    bool sampled;
    public override void PostUpdateEquips() {
        if (Player != Main.LocalPlayer || !Probe.GearActive) return;
        var dc = ModContent.GetInstance<WandDamage>();
        Player.GetDamage(DamageClass.Generic) += .20f;
        Player.GetDamage(DamageClass.Magic) += .50f;
        Player.GetCritChance(DamageClass.Generic) += 10;
        Player.GetCritChance(DamageClass.Magic) += 10;
        Player.manaCost = .1f;
        Player.manaRegenDelay = 3600;
        if (sampled) return;
        var wand = (NoitaWandBase)Player.HeldItem.ModItem;
        var baseline = wand.Engine.PreviewCast();
        if (baseline.Shots.Count == 0) throw new InvalidDataException("No baseline trigger shot");
        var root = baseline.Shots[0];
        var child = root.TriggerPayload.Single();
        Player.statMana = 20;
        Probe.Record("gearStats", new { damage = Player.GetTotalDamage(dc).ApplyTo(100), crit = (int)Player.GetTotalCritChance(dc), genericCrit = Player.GetCritChance(DamageClass.Generic), magicCrit = Player.GetCritChance(DamageClass.Magic), root = root.Damage, child = child.Damage, rootCrit = root.CritChanceBonus, childCrit = child.CritChanceBonus, setBonus = Player.setBonus, itemClass = Player.HeldItem.DamageType == dc, countsAsMagic = Player.HeldItem.CountsAsClass(DamageClass.Magic), mana = Player.statMana });
        sampled = true;
        Probe.Press = true;
    }
    public override void SetControls() {
        if (Player != Main.LocalPlayer) return;
        if (Probe.Scenario=="stress" && Probe.Ready) {
            // Other windows may be using the physical mouse. Do not let ambient local
            // input contaminate the paired windows or move this disposable player.
            Player.controlUseItem=Player.controlUseTile=Player.controlJump=Player.controlHook=false;
            Player.controlLeft=Player.controlRight=Player.controlUp=Player.controlDown=false;
            Player.altFunctionUse=0; Player.selectedItem=0;
        }
        if (!Probe.Press) return;
        Probe.Press=false; Player.controlUseItem=true; Player.releaseUseItem=true;
        var cursor=Player.Center + new Vector2(32,-180) - Main.screenPosition;
        Main.mouseX=(int)cursor.X; Main.mouseY=(int)cursor.Y;
        if (Probe.Scenario!="stress") Probe.Record("input",new { useItem=Player.controlUseItem });
    }
}