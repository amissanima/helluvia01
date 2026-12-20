using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.Light;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;
using helluvia01.Content.Particles;

namespace MinaTerrainProbe;

public sealed class TerrainProbeMod : Mod { }

public sealed class FixturePlayer : ModPlayer
{
    public override bool ImmuneTo(PlayerDeathReason source, int cooldownCounter, bool dodgeable)
        => TerrainProbe.Running && Player.whoAmI == Main.myPlayer;

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore,
        ref PlayerDeathReason damageSource)
    {
        if (!TerrainProbe.Running || Player.whoAmI != Main.myPlayer) return true;
        Player.statLife=Player.statLifeMax2=500;
        return false;
    }
}

public sealed class TerrainProbe : ModSystem
{
    const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly Type Ward = typeof(MinaAmuletWardOrbProjectile), Boss = typeof(MinaTheWitchBoss);
    static readonly int Break = (int)Ward.GetField("BreakAt", S).GetRawConstantValue();
    static readonly int Blast = (int)Ward.GetField("BlastAt", S).GetRawConstantValue()-Break;
    static readonly int Dock = (int)Ward.GetField("DockAt", S).GetRawConstantValue()-Break;
    static readonly string Root = Environment.GetEnvironmentVariable("MINA_TERRAIN_TEST");
    static readonly bool Surface = Environment.GetEnvironmentVariable("MINA_TERRAIN_SURFACE") == "1";
    static readonly bool BackbufferOnly = Environment.GetEnvironmentVariable("MINA_TERRAIN_BACKBUFFER_ONLY") == "1";
    static readonly bool Daylight = Environment.GetEnvironmentVariable("MINA_TERRAIN_DAYLIGHT") == "1";
    static readonly bool FollowPlayer = Environment.GetEnvironmentVariable("MINA_TERRAIN_FOLLOW_PLAYER") == "1";
    static readonly HashSet<string> Captured = new();
    static readonly List<string> Passes = new();
    static string Owner => Path.Combine(Root, "owner");
    static string PlayerPath => Path.Combine(Owner, "Players", "ModTester.plr");
    static string WorldPath => Path.Combine(Owner, "Worlds", "ModTestWorld.wld");
    static Vector2 origin;
    static int tx, ty, ticks;
    static bool allowed, initialized, done;
    internal static bool Running => allowed && initialized && !done;
    static Projectile orb;
    static NPC npc;
    static string stage;
    static Hook preComposite, black, backdrop, blackStrip;
    static bool observe;
    static int blackTargetCalls, directBlackCalls;
    static Matrix blackBatchMatrix;
    static readonly FieldInfo BatchTransform = typeof(SpriteBatch).GetField("transformMatrix",I);
    static bool recordingBlack;
    static readonly List<float[]> BlackStrips = new();
    static int Age => orb == null ? -1 : (int)orb.ai[2] - Break;
    static bool Same(string a,string b) => string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
    static void Record(string kind, object data) => File.AppendAllText(Path.Combine(Owner,"events.jsonl"), JsonSerializer.Serialize(new {kind,data,pid=Environment.ProcessId})+"\n");
    static Vector2 MainOffset(string field) => (Vector2)typeof(Main).GetField(field, I|S).GetValue(Main.instance);
    static float[] XY(Vector2 v) => new[]{v.X,v.Y};

    public override void PostSetupContent()
    {
        if (Root == null || Main.dedServ || Environment.GetCommandLineArgs().Contains("-subworld")) return;
        if (!Same(Main.SavePath, Owner) || !File.Exists(Path.Combine(Root,"private-run"))) throw new InvalidOperationException("Not a private profile");
        var mod = ModLoader.GetMod("helluvia01");
        var file = (Terraria.ModLoader.Core.TmodFile)typeof(Mod).GetProperty("File",I).GetValue(mod);
        if (!Same(file.path, Path.Combine(Owner,"Mods","helluvia01.tmod"))) throw new InvalidOperationException("Wrong package");
        Record("loaded",new {file.path, mvid=mod.Code.ManifestModule.ModuleVersionId});
        if (!BackbufferOnly)
        {
            preComposite = new Hook(typeof(MinaScenePass).GetMethod("PreserveRefugeWorld",I),typeof(TerrainProbe).GetMethod(nameof(ObserveScene),S));
            black = new Hook(typeof(Main).GetMethod("DrawBlack",I),typeof(TerrainProbe).GetMethod(nameof(ObserveBlack),S));
            backdrop = new Hook(typeof(MinaScenePass).GetMethod("DrawRubySky",I),typeof(TerrainProbe).GetMethod(nameof(ObserveSky),S));
            blackStrip = new Hook(typeof(SpriteBatch).GetMethod(nameof(SpriteBatch.Draw), new[]{typeof(Texture2D),typeof(Vector2),typeof(Rectangle?),typeof(Color)}),
                typeof(TerrainProbe).GetMethod(nameof(ObserveBlackStrip),S));
        }
        Main.OnPostDraw += Draw;
        allowed = true;
    }

    public override void Unload()
    {
        if (allowed) Main.OnPostDraw -= Draw;
        preComposite?.Dispose(); black?.Dispose(); backdrop?.Dispose(); blackStrip?.Dispose();
        allowed = false;
    }

    static Rectangle ObserveScene(Func<MinaScenePass,SpriteBatch,RenderTarget2D,Rectangle> orig, MinaScenePass self, SpriteBatch batch, RenderTarget2D source)
    {
        if (observe && !Captured.Contains(stage)) Dump(source, stage + "-scene");
        return orig(self,batch,source);
    }

    static void ObserveBlack(Action<Main,bool> orig, Main self, bool force)
    {
        if (observe)
        {
            var target = self.GraphicsDevice.GetRenderTargets().FirstOrDefault().RenderTarget;
            if (ReferenceEquals(target,self.blackTarget)) blackTargetCalls++; else directBlackCalls++;
            blackBatchMatrix = (Matrix)BatchTransform.GetValue(Main.spriteBatch);
            Passes.Add(ReferenceEquals(target,self.blackTarget) ? "black:cache" : "black:live");
        }
        recordingBlack=observe;
        try { orig(self,force); }
        finally { recordingBlack=false; }
    }

    static void ObserveBlackStrip(Action<SpriteBatch, Texture2D, Vector2, Rectangle?, Color> orig,
        SpriteBatch self, Texture2D texture, Vector2 position, Rectangle? rectangle, Color color)
    {
        if (recordingBlack && rectangle is {} bounds && ReferenceEquals(texture,TextureAssets.BlackTile.Value))
        {
            var world=position+Main.screenPosition-(Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));
            if (world.X < (tx+74)*16 && world.X+bounds.Width > tx*16 && world.Y >= ty*16 && world.Y < (ty+16)*16)
                BlackStrips.Add(new[]{world.X,world.Y,(float)bounds.Width,(float)bounds.Height});
        }
        orig(self,texture,position,rectangle,color);
    }

    static void ObserveSky(Action<MinaScenePass,SpriteBatch,MinaAmuletWardOrbProjectile> orig, MinaScenePass self,
        SpriteBatch batch, MinaAmuletWardOrbProjectile ward)
    {
        if (observe)
        {
            var target = Main.instance.GraphicsDevice.GetRenderTargets().FirstOrDefault().RenderTarget;
            Passes.Add(ReferenceEquals(target,Main.instance.backgroundTarget) ? "sky:cache" : "sky:live");
        }
        orig(self,batch,ward);
    }

    // Main origin is deliberately far above the generated ground: identical air at both camera stops.
    // A thick, asymmetric isolated stone step supplies real unlit solid pixels (no walls or water).
    // An independent marker of stone stays visible at the second stop.
    static readonly int[] Step = {5,5,5,3,3,1,1,1,4,4,7,7,7,9,9,6,6,3,3,5,5,5};
    static void Fixture(bool install)
    {
        for (int x=0; x<Step.Length; x++)
        for (int y=Step[x]; y<15; y++)
        {
            Tile tile=Main.tile[tx+x,ty+y];
            tile.ClearEverything();
            if (!install) continue;
            tile.TileType=TileID.Stone; tile.HasTile=true;
        }
        for (int x=tx-1; x<=tx+Step.Length; x++)
        for (int y=ty; y<=ty+15; y++) WorldGen.SquareTileFrame(x,y);
    }

    void Initialize()
    {
        tx=Main.spawnTileX-18; ty=Main.spawnTileY-(Surface ? 16 : 54);
        origin = new Vector2((tx+20)*16, (ty+5)*16);
        for (int x=tx-58; x<=tx+123; x++)
        for (int y=ty-(Surface ? 57 : 28); y<=ty+31; y++) Main.tile[x,y].ClearEverything();
        Fixture(true);
        for (int x=tx+63; x<tx+74; x++)
        for (int y=ty+10+(x%3); y<ty+16; y++)
        {
            Tile t=Main.tile[x,y]; t.HasTile=true; t.TileType=TileID.Stone;
        }
        for (int x=tx+62; x<=tx+74; x++)
        for (int y=ty+9; y<=ty+16; y++) WorldGen.SquareTileFrame(x,y);
        Lighting.Mode = Enum.Parse<LightMode>(Environment.GetEnvironmentVariable("MINA_TERRAIN_LIGHTING") ?? "Color");
    }

    public override void PostUpdateEverything()
    {
        if (!allowed || Main.gameMenu || Main.worldName!="ModTestWorld" || !Main.LocalPlayer.active || done) return;
        if (!initialized)
        {
            if (!Same(Main.ActiveWorldFileData.Path,WorldPath) || !Same(Main.ActivePlayerFileData.Path,PlayerPath)) throw new InvalidOperationException("Wrong fixture");
            initialized=true;
            Initialize();
            Record("joined",new {tx,ty, lighting=Lighting.Mode.ToString(), origin=XY(origin)});
        }
        var player=Main.LocalPlayer;
        player.creativeGodMode=true;
        player.ConsumedLifeCrystals=15;
        player.ConsumedLifeFruit=20;
        player.statLife=player.statLifeMax2=500;
        player.Center=origin+(FollowPlayer ? PanOffset(Age)+new Vector2(50,-90) : new Vector2(130,68));
        player.velocity=Vector2.Zero;
        player.fallStart=(int)(player.position.Y/16);
        Main.dayTime=Daylight;
        Main.time=Daylight ? 27000 : 14000;
        ticks++;
        if (ticks == 48) stage="neutral";
        if (ticks >= 49 && Captured.Contains("neutral") && orb==null)
        {
            var source = new EntitySource_DebugCommand("mina-terrain");
            npc=Main.npc[NPC.NewNPC(source,(int)origin.X+65,(int)origin.Y-95,ModContent.NPCType<MinaTheWitchBoss>())];
            var boss=(MinaTheWitchBoss)npc.ModNPC;
            boss.DebugForcePhase(MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz,player,0);
            Boss.GetMethod("DebugWard",I).Invoke(boss,new object[]{0,"stars",player});
            Boss.GetField("_wardProtection",I).SetValue(boss,3000);
            orb=Main.projectile.First(p=>p.active && p.ModProjectile?.GetType()==Ward && (int)p.ai[1]==0);
            orb.Center=origin;
        }
        if (orb==null) return;
        if (npc.active) { npc.Center=origin+new Vector2(65,-95); npc.velocity=Vector2.Zero; }
        int a=Age;
        void CaptureAt(bool ready, string name)
        {
            if (ready && !Captured.Contains(name)) stage=name;
        }
        CaptureAt(a>=1,"fracture"); CaptureAt(a>=81,"solid"); CaptureAt(a>=129,"pan-moving");
        CaptureAt(a>=152,"pan"); CaptureAt(a>=200,"returned"); CaptureAt(a>=217,"removed"); CaptureAt(a>=245,"empty");
        CaptureAt(a>=280,"late-empty");
        CaptureAt(a>=Blast-18,"recall"); CaptureAt(a>=Blast+3,"release");
        CaptureAt(Captured.Contains("release") && (a>=Dock+38 || a<0),"exit");
        if (a == 216) Fixture(false);
        if (a is >= 285 and < 685 && Captured.Contains("late-empty")) orb.ai[2]=Break+685;
    }

    static Vector2 PanOffset(int a)
    {
        float pan = a<94 ? 0 : a<146 ? MathHelper.Lerp(0,870,(a-94)/52f) : a<169 ? 870 : a<196 ? MathHelper.Lerp(870,0,(a-169)/27f) : 0;
        float t=pan/870;
        return new Vector2(pan*(Surface ? 1.35f : 1),25-(Surface ? 240*t : 0));
    }

    public override void ModifyScreenPosition()
    {
        if (!initialized || Main.gameMenu || done) return;
        if (!FollowPlayer)
            Main.screenPosition=origin+PanOffset(Age)-new Vector2(Main.screenWidth,Main.screenHeight)*.5f;
        observe=stage!=null && !Captured.Contains(stage);
        if (observe) { Passes.Clear(); BlackStrips.Clear(); blackTargetCalls=directBlackCalls=0; blackBatchMatrix=Matrix.Identity; }
    }

    static void Draw(GameTime _)
    {
        typeof(Game).GetProperty(nameof(Game.IsActive)).SetValue(Main.instance,true);
        if (!observe || done || Main.gameMenu || !Captured.Add(stage)) return;
        var self=Main.instance;
        var gd=self.GraphicsDevice;
        int w=gd.PresentationParameters.BackBufferWidth,h=gd.PresentationParameters.BackBufferHeight;
        var pixels=new Color[w*h]; gd.GetBackBufferData(pixels);
        for (int i=0;i<pixels.Length;i++) pixels[i].A=255;
        using (var texture=new Texture2D(gd,w,h)) { texture.SetData(pixels); using var stream=File.Create(Path.Combine(Owner,stage+".png")); texture.SaveAsPng(stream,w,h); }
        if (!BackbufferOnly)
        {
            Dump(self.blackTarget,stage+"-black"); Dump(self.backgroundTarget,stage+"-bg");
            Dump(self.wallTarget,stage+"-wall"); Dump(self.tileTarget,stage+"-tile");
        }
        var view=Main.GameViewMatrix.TransformationMatrix;
        Vector2 Screen(Vector2 world)=>Vector2.Transform(world-Main.screenPosition,view);
        var ward=orb?.ModProjectile;
        var boss=npc?.ModNPC;
        int samples=Step.SelectMany((n,x)=>Enumerable.Range(n,15-n).Select(y=>Main.tile[tx+x,ty+y].HasTile)).Count(x=>x);
        int exact=(int)(float)Ward.GetField("RefugeRadius",S).GetRawConstantValue();
        var core=ward==null ? Vector2.Zero : (Vector2)Ward.GetProperty("Core",I).GetValue(ward);
        bool safe(int x)=>ward!=null && (bool)Ward.GetMethod("InsideRefuge",I).Invoke(ward,new object[]{core+new Vector2(x,0)});
        var shaders=(Dictionary<string,Effect>)typeof(EffectDrawing).GetField("_shaders",S).GetValue(null);
        var sky=shaders.FirstOrDefault(k=>k.Key.EndsWith("MinaDeepSky")).Value;
        Record("frame",new {stage,age=Age,w,h, offScreenRange=Main.offScreenRange, drawToScreen=Main.drawToScreen, renderCount=Main.renderCount, passes=Passes,
            blackTargetCalls,directBlackCalls,samples, fixture=XY(Screen(new Vector2(tx*16,ty*16))), stone=XY(Screen(new Vector2((tx+68)*16,(ty+14)*16))),
            blackBatch=new[]{blackBatchMatrix.M11,blackBatchMatrix.M22,blackBatchMatrix.M41,blackBatchMatrix.M42},
            worldBatch=new[]{view.M11,view.M22,view.M41,view.M42},
            blackStrips=BlackStrips,
            position=XY(Main.screenPosition), zoom=XY(Main.GameViewMatrix.Zoom), guide=XY(Screen(core)), exact, edgeSafe=safe(exact), outsideSafe=safe(exact+1),
            stars=boss!=null && npc.active && (bool)Boss.GetProperty("StarsOpen",I).GetValue(boss),
            refuge=ward!=null && (bool)Ward.GetProperty("RefugeVisible",I).GetValue(ward), sceneTilePos=XY(MainOffset("sceneTilePos")),
            sceneBackgroundPos=XY(MainOffset("sceneBackgroundPos")), sceneWallPos=XY(MainOffset("sceneWallPos")),
            shader=sky?.CurrentTechnique.Name, dark=Lighting.Brightness(tx+8,ty+11), air=Lighting.Brightness(tx+8,ty+2), dead=Main.LocalPlayer.dead});
        if (stage=="exit") { done=true; Record("done",new { captures=Captured.Count }); }
    }

    static void Dump(RenderTarget2D target, string name)
    {
        if (target is null or { IsDisposed: true }) return;
        var pixels=new Color[target.Width*target.Height]; target.GetData(pixels);
        using var file=new BinaryWriter(File.Create(Path.Combine(Owner,name+".rgba")));
        file.Write(target.Width); file.Write(target.Height);
        var bytes=new byte[4*pixels.Length];
        for (int i=0;i<pixels.Length;i++) { bytes[4*i]=pixels[i].R; bytes[4*i+1]=pixels[i].G; bytes[4*i+2]=pixels[i].B; bytes[4*i+3]=pixels[i].A; }
        file.Write(bytes);
    }
}
