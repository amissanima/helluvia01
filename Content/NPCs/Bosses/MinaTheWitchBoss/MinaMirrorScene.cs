#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.DataStructures;
using Terraria.ID;
using helluvia01.Content.Configs;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaScenePass
{
    internal static RenderTarget2D? GlassWorld;
    private static Projectile? sourceWard;
    internal static readonly float[] contour=new float[240];
    private static bool sampled;

    private static void ReleaseGlass()
    {
        var b=GlassWorld;
        GlassWorld=null;
        sourceWard=null;
        sampled=false; Array.Clear(contour);
        if(b!=null) Main.QueueMainThreadAction(()=>b.Dispose());
    }

    private static void CaptureGlass(SpriteBatch sb, RenderTarget2D source)
    {
        if(!TryGetActiveBoss(out var boss) || boss.WhiteWard is not {WhiteSpectacleVisible:true} ward)
        {
            if(sourceWard!=null) ReleaseGlass();
            return;
        }
        if(sourceWard!=ward.Projectile) ReleaseGlass();
        sourceWard=ward.Projectile;
        var gd=source.GraphicsDevice;
        if(ward.WhiteFieldActive)
        {
            if(ward.StillTick<0) sampled=false;
            if(!sampled && ward.StillTick>=38 && ward.StillTick<110)
                sampled=MinaMirrorPlayerLayer.Measure(sb,gd,contour);
            if(GlassWorld==null || GlassWorld.Width!=source.Width || GlassWorld.Height!=source.Height)
            {
                GlassWorld?.Dispose();
                GlassWorld=new RenderTarget2D(gd,source.Width,source.Height);
            }
            gd.SetRenderTarget(GlassWorld);
            sb.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone);
            sb.Draw(source,Vector2.Zero,Color.White);
            sb.End();
        }
    }
    private static void IvoryOverlay(SpriteBatch sb,Matrix matrix)
    {
        if(!TryGetActiveBoss(out var boss) || boss.WhiteWard is not {WhiteFieldActive:true} ward) return;
        int tick=ward.StillTick;
        float flash=ward.FractureAge<3?1f:Math.Clamp(1f-(ward.FractureAge-3)/13f,0,1);
        if(ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes) flash*=0.15f;
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,null,matrix);
        if(flash>0) sb.Draw(TextureAssets.MagicPixel.Value,new Rectangle(0,0,Main.screenWidth,Main.screenHeight),Color.White*flash);
        if(tick>=126)
        {
            Vector2 span=new(Main.screenWidth,Main.screenHeight);
            EffectDrawing.MirrorCracks(sb,span*0.5f,span,Math.Clamp((tick-125)/9f,0,1),3,
                Math.Clamp((176-tick)/34f,0,1));
        }
        if(tick>=0 && tick<126 && ward.InStillness(Main.LocalPlayer))
        {
            var font=FontAssets.DeathText.Value;
            string title="DO NOT MOVE.";
            Vector2 mid=new(Main.screenWidth*0.5f,Main.screenHeight*0.25f);
            float scale=Math.Min(1f,Main.screenWidth*0.64f/font.MeasureString(title).X);
            Utils.DrawBorderStringBig(sb,title,mid,Color.White,scale,0.5f,0.5f);
        }
        sb.End();
    }
}

public sealed class MinaStillPlayer : ModPlayer
{
    internal Vector2 Center;
    internal bool Failed;
    private Projectile? active;
    private int last=-1;
    private bool resolved;
    public override void PreUpdateMovement()
    {
        if(Main.dedServ || Player.whoAmI!=Main.myPlayer || !MinaScenePass.IsBossFightActive) { active=null; return; }
        foreach(var p in Main.ActiveProjectiles)
        {
            if(p.ModProjectile is not MinaAmuletWardOrbProjectile w || !w.InStillness(Player)) continue;
            int tick=w.StillTick;
            if(active!=p || tick<last) {active=p;Failed=false;resolved=false;Center=Player.Center;}
            last=tick;
            if(tick<126)
            {
                if(tick>=48 && (Player.controlLeft || Player.controlRight || Player.controlUp ||
                    Player.controlDown || Player.controlJump || Player.controlHook || Player.controlMount))
                    Failed=true;
                Player.velocity*=tick<35?0.81f:0f;
                Player.fallStart=(int)(Player.position.Y/16f);
                Center=Player.Center;
            }
            else if(!resolved)
            {
                resolved=true;
                if(Failed && !Player.creativeGodMode)
                    Player.Hurt(PlayerDeathReason.ByNPC((int)p.ai[0]),p.damage*3,1,dodgeable:false);
            }
            return;
        }
        active=null;
    }
}

// Copy the animated player layers, including the held item. Never mutate the real player or its draw cache.
public sealed class MinaMirrorPlayerLayer : PlayerDrawLayer
{
    private sealed class Pose
    {
        internal readonly System.Collections.Generic.List<DrawData> Parts=new();
        internal ulong Tick;
        internal Player? Owner;
    }
    private static readonly Pose?[] frames=new Pose[180];
    private static Pose? local;
    public override Position GetDefaultPosition() => PlayerDrawLayers.AfterLastVanillaLayer;
    protected override void Draw(ref PlayerDrawSet info)
    {
        if(Main.gameMenu || info.shadow!=0 || !MinaScenePass.IsBossFightActive) return;
        Player player=info.drawPlayer;
        if(Vector2.DistanceSquared(info.Position,player.position)>64*64) return;
        foreach(var proj in Main.ActiveProjectiles)
        {
            if(proj.ModProjectile is not MinaAmuletWardOrbProjectile {WhiteSpectacleVisible:true} ward) continue;
            Pose pose;
            if(ward.WhiteFieldActive)
            {
                if(player.whoAmI!=Main.myPlayer || !ward.Silence) return;
                pose=local??=new Pose();
            }
            else
            {
                if(player.whoAmI!=ward.SubjectIndex) return;
                pose=frames[(int)(Main.GameUpdateCount%180)]??=new Pose();
            }
            pose.Tick=Main.GameUpdateCount;
            pose.Owner=player;
            pose.Parts.Clear();
            foreach(var data in info.DrawDataCache)
            {
                if(data.texture==null || data.texture.IsDisposed) continue;
                DrawData part=data;
                part.position-=player.Center-Main.screenPosition;
                pose.Parts.Add(part);
            }
            return;
        }
    }
    internal static void Reflection(SpriteBatch sb,Vector2 at,int subject,float scale,float opacity,int lag=0)
    {
        if(Main.GameUpdateCount<90 || (uint)subject>=Main.maxPlayers) return;
        ulong tick=Main.GameUpdateCount-90-(ulong)lag;
        for(int back=0;back<6 && tick>=(ulong)back;back++)
        {
            ulong stamp=tick-(ulong)back;
            var pose=frames[(int)(stamp%180)];
            if(pose==null || pose.Tick!=stamp || pose.Owner!=Main.player[subject]) continue;
            foreach(var data in pose.Parts)
            {
                if(data.texture.IsDisposed) continue;
                DrawData part=data;
                part.position=at+new Vector2(-data.position.X,data.position.Y)*scale;
                part.origin.X=(data.sourceRect?.Width??data.texture.Width)-data.origin.X;
                part.effect^=SpriteEffects.FlipHorizontally;
                part.rotation=-data.rotation;
                part.scale*=scale;
                part.color*=opacity;
                part.Draw(sb);
            }
            return;
        }
    }
    internal static bool Measure(SpriteBatch sb,GraphicsDevice gd,float[] radii)
    {
        if(local==null || local.Parts.Count==0 || local.Owner!=Main.LocalPlayer) return false;
        using var mask=new RenderTarget2D(gd,192,192,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
        gd.SetRenderTarget(mask);
        gd.Clear(Color.Transparent);
        sb.Begin();
        foreach(var data in local.Parts)
        {
            if(data.texture.IsDisposed) continue;
            DrawData d=data;
            d.position+=new Vector2(96);
            d.Draw(sb);
        }
        sb.End();
        gd.SetRenderTarget(null);
        Color[] pixels=new Color[192*192];
        mask.GetData(pixels);
        Array.Clear(radii);
        for(int i=0;i<radii.Length;i++)
        {
            Vector2 n=(i*MathHelper.TwoPi/radii.Length).ToRotationVector2();
            for(int r=94;r>0;r--)
            {
                Vector2 p=new Vector2(96)+n*r;
                if(pixels[(int)p.Y*192+(int)p.X].A<48) continue;
                radii[i]=r+5;
                break;
            }
        }
        return true;
    }
    public override void Unload() { Array.Clear(frames); local=null; }
}
