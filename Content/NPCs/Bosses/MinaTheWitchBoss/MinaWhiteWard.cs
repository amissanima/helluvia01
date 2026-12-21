#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Configs;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    private const int Delay = 90, Mirrors = 4, Flight = 108, Interval = 54;
    private const int FirstRelease = 210, Fracture = FirstRelease + 3*Interval + Flight + 15;
    private const int Bounce = 100, Still = Fracture + 6*Bounce, FireStill = Still + 126;
    private const int DockWhite = FireStill + 52;
    private readonly Vector2[] history = new Vector2[Fracture+1];
    private int recorded, subject = -1;
    internal bool WhiteSpectacleVisible => SlotIndex == 2 && Age > 0 && Age < DockWhite;
    internal bool WhiteFieldActive => WhiteSpectacleVisible && Age >= Fracture;
    internal bool WhiteHolding => WhiteSpectacleVisible;
    internal bool WhiteGuidesVisible => WhiteFieldActive && Age >= Still && Age < FireStill+14;
    internal bool Silence => WhiteFieldActive && Age >= Still && Age < FireStill;
    internal int FractureAge => Age-Fracture;
    internal int SubjectIndex => subject;
    internal int WhiteClock => Age;
    internal float WhiteSkyPresence => WhiteFieldActive ? 1f-Unit((Age-FireStill-5)/46f) : 0f;
    internal float WhiteGatherProgress => Unit((Age-Still)/126f);
    private int Beat => (Age-Fracture)%Bounce;
    private bool WhiteWaveFiring => WhiteFieldActive && Age < Still && Beat >= 46 && Beat < 86;
    private bool WhiteCanDamage => WhiteWaveFiring || (WhiteSpectacleVisible && Age >= FirstRelease && Age < Fracture);
    internal void DebugStartWhite(string key, Player player)
    {
        recorded=0;
        subject=player.whoAmI;
        Projectile.Center=player.Center-new Vector2(0,210);
        AnchorField(player.Center);
        Projectile.ai[2]=key=="verdict"?Still-1:key=="prism"?Fracture-1:0;
        Projectile.netUpdate=true;
    }

    private Vector2 MirrorAt(int i) => _from + new Vector2((i%2==0?-1:1)*(i<2?360:530), i<2?-180:125);
    private bool Echo(int i,out Vector2 point)
    {
        int release=FirstRelease+i*Interval, t=Age-release;
        point=MirrorAt(i);
        if(t<0 || t>=Flight) return false;
        int sample=Age-Delay-i*Math.Min(24,t*24/Flight);
        if(sample>recorded || sample<1) return false;
        point=Vector2.SmoothStep(point,history[sample],Unit(t/18f));
        return true;
    }

    private Vector2 Glass(int i)
    {
        float t=(Math.Min(Age,Still)-Fracture)*0.013f;
        float a=i*MathHelper.TwoPi/7f+0.25f+MathF.Sin(t+i)*0.13f;
        return _from+a.ToRotationVector2()*new Vector2(580f,315f)*(1f+0.09f*MathF.Cos(t+i*2));
    }
    private Vector2 Vertex(int i) => Glass(((Age-Fracture)/Bounce+i*3)%7);
    private bool WhiteColliding(Rectangle box)
    {
        if(!WhiteCanDamage) return false;
        if(Age<Fracture)
        {
            for(int i=0;i<Mirrors;i++)
                if(Echo(i,out var q) && box.Intersects(new Rectangle((int)q.X-9,(int)q.Y-17,18,34))) return true;
            return false;
        }
        for(int i=0;i<5;i++)
        {
            if(Beat<46+i*6 || Beat>=62+i*6) continue;
            float cp=0;
            if(Collision.CheckAABBvLineCollision(box.TopLeft(),box.Size(),Vertex(i),Vertex(i+1),16f,ref cp)) return true;
        }
        return false;
    }
    private void TickWhite(MinaTheWitchBoss boss, Vector2 orbit)
    {
        if(Age<=0 && !PrepareWardLaunch(boss,orbit)) return;
        Projectile.ai[2]++;
        if(Age==1)
        {
            recorded=0;
            subject=boss.NPC.target;
            if((uint)subject>=Main.maxPlayers) { Projectile.ai[2]=0; return; }
            Vector2 start=Projectile.Center;
            Projectile.Center=Main.player[subject].Center-new Vector2(0,215);
            AnchorField(Main.player[subject].Center);
            _to=start;
            Projectile.netUpdate=Main.netMode!=NetmodeID.MultiplayerClient;
        }
        if(!_fieldAnchored) return;
        if(Age>=DockWhite)
        {
            float t=(Age-DockWhite)/36f;
            Projectile.Center=WardDockPosition(boss,orbit,t);
            if(t>=1)
            {
                Projectile.ai[2]=-36*60;
                _fieldAnchored=false;
                if(Main.netMode!=NetmodeID.MultiplayerClient) { boss.ReleaseWardSlot(2); Projectile.netUpdate=true; }
            }
            return;
        }
        boss.OpenIvorySky(Projectile.whoAmI);
        Projectile.Center=Vector2.SmoothStep(_to,_fracture,Unit(Age/30f));
        if((uint)subject>=Main.maxPlayers || !Main.player[subject].active || Main.player[subject].dead)
            subject=boss.NPC.target;
        if((uint)subject>=Main.maxPlayers) return;
        Player player=Main.player[subject];
        if(Age==Fracture && Main.netMode!=NetmodeID.MultiplayerClient)
        {
            _from=player.Center;
            Projectile.netUpdate=true;
        }
        if(Age<Fracture)
        {
            if(Age<recorded) recorded=0;
            while(recorded<Age) history[++recorded]=player.Center;
        }
        if(Age==Still && Main.netMode!=NetmodeID.MultiplayerClient)
        {
            _fracture=player.Center-new Vector2(0,235);
            _to=_fracture;
            Projectile.netUpdate=true;
        }
        if(Main.dedServ) return;
        if(Age==Fracture)
        {
            EffectDrawing.SpawnParallaxNeedleWave(_fracture,72,12f,57f,new Color(150,211,255),Color.White,
                minLife:16,maxLife:34,lengthScale:1.65f);
            SoundEngine.PlaySound(SoundID.Shatter,_fracture);
            ScreenPostProcessSystem.TriggerFisheye(_fracture,-0.28f,1.15f,0.15f);
        }
        if(Age>=FirstRelease && Age<Fracture && (Age-FirstRelease)%Interval==0 && (Age-FirstRelease)/Interval<Mirrors)
            SoundEngine.PlaySound(SoundID.Shatter,MirrorAt((Age-FirstRelease)/Interval));
        if(Age>=Fracture && Age<Still && Beat>=46 && Beat<=70 && (Beat-46)%6==0)
            SoundEngine.PlaySound(SoundID.Item29 with {Pitch=0.15f+(Beat-46)*0.028f,Volume=0.58f},Vertex((Beat-46)/6));
        if(Age==FireStill)
        {
            SoundEngine.PlaySound(SoundID.Shatter with {Pitch=-0.35f});
            SoundEngine.PlaySound(SoundID.Item119);
            ScreenPostProcessSystem.TriggerEdgeDepth(_fracture,0.55f,1.2f,0.16f);
        }
    }

    internal void DrawWhiteSpectacle(SpriteBatch sb, Matrix transform)
    {
        if(!WhiteSpectacleVisible) return;
        var pal=EffectDrawing.MinaIvoryWardPalette.Default;
        float clock=Math.Min(Age,Still)/60f;
        if(Age<Fracture)
        {
            for(int i=0;i<Mirrors;i++)
            {
                int release=FirstRelease+i*Interval;
                if(Age<release)
                {
                    float open=MathHelper.SmoothStep(0,1,Unit((Age-15-i*12)/32f));
                    if(open<=0) continue;
                    Vector2 at=MirrorAt(i)-Main.screenPosition;
                    EffectDrawing.DrawMinaMirror(sb,at,open,Unit((Age-release+38)/38f),i);
                    MinaMirrorPlayerLayer.Reflection(sb,at,subject,1.35f*open,0.84f);
                }
                else if(Echo(i,out Vector2 q))
                {
                    if(Age-release<30)
                        EffectDrawing.DrawMinaIvoryShockfront(sb,MirrorAt(i)-Main.screenPosition,Age-release,false);
                    Vector2 at=q-Main.screenPosition;
                    MinaMirrorPlayerLayer.Reflection(sb,at,subject,1f,1f,i*Math.Min(24,(Age-release)*24/Flight));
                    EffectDrawing.DrawMinaIvoryOrbitCrown(sb,at,22,clock,0.6f,0.76f);
                }
            }
            return;
        }
        float collapse=Unit((Age-FireStill)/52f);
        for(int i=0;i<7;i++)
        {
            Vector2 at=Glass(i)-Main.screenPosition;
            at+=(Glass(i)-_from)*collapse*collapse*3f;
            EffectDrawing.DrawMinaShard(sb,MinaScenePass.GlassWorld,at,i,clock,1f-collapse,transform);
        }
        if(Age<Still)
        {
            for(int i=0;i<5;i++)
            {
                int local=Beat-46-i*6;
                if(local>=16) continue;
                Vector2 a=Vertex(i), b=Vertex(i+1);
                float angle=(b-a).ToRotation();
                EffectDrawing.DrawMinaIvoryVerdictLine(sb,a,angle,(b-a).Length(),8f,Unit((local+46)/46f),
                    local>=0,local>=0?1f:0f,i,transform);
                EffectDrawing.DrawMinaIvoryDangerRails(sb,a,b,8f,Unit((local+46)/46f),local>=0);
                if(local>=0) EffectDrawing.DrawSharpCrossFlare(a-Main.screenPosition,angle,0.15f,94,9,
                    pal.SlateShadow,pal.SeraphAzure,pal.PureWhite,1f);
            }
        }
        if(Age>=FireStill) EffectDrawing.DrawMinaIvoryShockfront(sb,_fracture-Main.screenPosition,Age-FireStill,true);
    }

    internal void DrawWhiteGuides(SpriteBatch sb)
    {
        if(!WhiteGuidesVisible) return;
        var player=Main.LocalPlayer;
        if(!InStillness(player)) return;
        var state=player.GetModPlayer<MinaStillPlayer>();
        EffectDrawing.DrawMinaStillness(sb,state.Center-Main.screenPosition,player.width,player.height,Age-Still,state.Failed,MinaScenePass.contour);
    }
    internal bool InStillness(Player player) => WhiteGuidesVisible && player.active && !player.dead &&
        Vector2.DistanceSquared(player.Center,_fracture)<2200f*2200f;
    internal int StillTick => Age-Still;
    private void DrawWhiteWard(SpriteBatch sb)
    {
        if(WhiteSpectacleVisible && Main.drawToScreen) DrawWhiteSpectacle(sb,Main.GameViewMatrix.TransformationMatrix);
        if(WhiteFieldActive && Age<FireStill+20) return;
        float opacity=WhiteFieldActive?Unit((Age-FireStill-20)/32f):1f;
        Vector2 sc=Projectile.Center-Main.screenPosition;
        var pal=EffectDrawing.MinaIvoryWardPalette.Default;
        if(!EffectDrawing.DrawMinaIvoryPrismCore(sb,sc,44,0.6f,opacity,Projectile.identity,Main.GameViewMatrix.TransformationMatrix))
            EffectDrawing.DrawSolarPlanetSphere(sb,Projectile.Center,44,0.6f,6,pal.SlateShadow,pal.SeraphAzure,pal.PureWhite,opacity);
        EffectDrawing.DrawMinaIvoryOrbitCrown(sb,sc,36,Main.GlobalTimeWrappedHourly,0.45f,opacity);
    }
}
