#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using SubworldLibrary;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed class SanctuaryMaterialArt : ModSystem
{
    internal const string AssetRoot="helluvia01/Content/Mechanics/Sanctuary/Assets/";
    private static readonly Asset<Texture2D>?[] Layers=new Asset<Texture2D>?[4];
    private static readonly float[] Parallax={.025f,.13f,.39f,.74f};
    private static readonly float[] Drift={0f,1.8f,5.8f,12.5f};
    private static readonly int[] Rows={0,640,760,1060};
    private static readonly int[] Offset={1024,205,979,442};
    private static readonly Color[] Tint={new(116,152,209),new Color(158,198,255)*.38f,new Color(182,217,255)*.64f,new Color(232,242,255)*.91f};
    // The recess belongs to the building. Only the atmosphere moves with the camera.
    // The four atlas strips span 26, 38, 22 and 16 tile rows respectively.
    private static Asset<Texture2D>? tracery,zephyr;
    // Silhouette at the same two-pixel pitch as the sprites. The masonry
    // starts inside each roof and ends under the walking surface.
    private static readonly (float x,float y)[] Roof={
        (334.3f,200),(335,198),(337,197),(339,197),(340,195.6f),(342,194.3f),
        (346,193.5f),(358,193.5f),(366,192.6f),(370,193.8f),(394,193.8f),
        (400,192.7f),(403,193.7f),(405,194.8f),(408,194.9f),(410,196),(412,198),
        (413,198),(415,196),(418,193.7f),(419,192.5f),(419,181.6f),
        (520,181.6f),(520,192.7f),(522,195.4f),(524,197),(525,199),(527,199),
        (529,196.8f),(532,195.4f),(536,195.4f),(540,193.6f),(542,192.6f),
        (590,192.6f),(594,196),(600,196.5f),(602,197.5f),(603,199)
    };
    private static readonly (float x,float y)[] Spire={
        (415.65f,176.8f),(417,175),(419.6f,174.8f),(420.5f,172.8f),(422.5f,171),
        (425,170.1f),(435,169),(442,168.3f),(446,166.4f),(455,164.7f),
        (462,164.7f),(467,162.4f),(470,161.8f),(473,162.5f),(477,164.8f),
        (487,165.2f),(494,166.5f),(498,168.6f),(512,169.9f),(515,170.6f),
        (517,171.7f),(519,174.5f),(521,175.3f),(522.6f,176.8f)
    };
    private static int Outline((float x,float y)[] line,float x)
    {
        if(x<line[0].x)return 9999;
        for(int i=1;i<line.Length;i++)
        {
            var a=line[i-1];var b=line[i];
            if(x>=b.x)continue;
            return 2*(int)MathF.Round(8*MathHelper.Lerp(a.y,b.y,(x-a.x)/(b.x-a.x)));
        }
        return 9999;
    }
    private static readonly int[] RoofY=Trace(Roof),SpireY=Trace(Spire);
    private static int[] Trace((float x,float y)[] line)
    {
        var result=new int[272*8];
        for(int n=0;n<result.Length;n++)result[n]=Outline(line,333+(n+.5f)/8f);
        return result;
    }
    private static int WallHeight(int i,int j,int offset)
    {
        int n=(i-333)*8+offset;
        int roof=j<181?SpireY[n]:RoofY[n];
        if(j>=219 && i>=601)return 0;
        if(j>=241 && (i<451 || i>=487))return 0;
        return Math.Clamp((j+1)*16-roof,0,16);
    }
    private static void Wall(SpriteBatch batch,Vector2 p,int i,int j)
    {
        int col=Wrap(i-465,80);
        if(col>=40)col=79-col;
        // The narrow opening between the eastern towers has no sill to hide
        // the top edge of the recess. Recede gradually behind the crystal.
        if(i>=524 && i<528 && j>=197 && j<200)
        {
            for(int y=0;y<16;y+=2)
            {
                float opacity=MathHelper.SmoothStep(0f,1f,((j-197)*16+y+1)/48f);
                batch.Draw(tracery!.Value,p+new Vector2(0,y),
                    new Rectangle(col*16,(j-155)*16+y,16,2),Color.White*opacity);
            }
            return;
        }
        for(int u=0;u<8;)
        {
            int h=WallHeight(i,j,u),v=u+1;
            while(v<8 && WallHeight(i,j,v)==h)v++;
            if(h>0)
                batch.Draw(tracery!.Value,p+new Vector2(2*u,16-h),
                    new Rectangle(col*16+2*u,(j-155)*16+16-h,(v-u)*2,h),Color.White);
            u=v;
        }
    }

    // Wisps pass over the outer cornices, behind the player and residents.
    private static readonly (int X,int Y,float Scale,bool Flip)[] Wisps={
        (327,189,.85f,false),(612,192,.78f,true),
        (328,238,1f,false),(611,240,.92f,true),
        (397,159,.66f,false),(542,159,.64f,true),
        (446,256,.72f,false),(493,257,.66f,true)
    };
    internal static void DrawFringe(SpriteBatch sb)
    {
        if(zephyr==null)return;
        var tex=zephyr.Value;
        Vector2 center=Main.screenPosition+new Vector2(Main.screenWidth,Main.screenHeight)*.5f;
        float t=Main.GlobalTimeWrappedHourly;
        foreach(var w in Wisps)
        {
            Vector2 anchor=new(w.X*16,w.Y*16);
            Vector2 shift=(center-anchor)*-.105f;
            shift.X=Math.Clamp(shift.X,-54,54)+20*MathF.Sin(.22f*t+w.Y);
            shift.Y=Math.Clamp(shift.Y,-18,18)+5*MathF.Sin(.31f*t+w.X);
            Vector2 q=anchor+shift-Main.screenPosition;
            if(q.X < -540 || q.X>Main.screenWidth+540 || q.Y < -300 || q.Y>Main.screenHeight+300)continue;
            sb.Draw(tex,q,null,
                new Color(195,222,255)*.63f,0f,tex.Size()*.5f,w.Scale,
                w.Flip?SpriteEffects.FlipHorizontally:SpriteEffects.None,0f);
        }
    }
    public override void Load()
    {
        if(Main.dedServ)return;
        arch=ModContent.Request<Texture2D>(AssetRoot+"FlyingArch",AssetRequestMode.ImmediateLoad);
        archWest=ModContent.Request<Texture2D>(AssetRoot+"FlyingArchWest",AssetRequestMode.ImmediateLoad);
        highRib=ModContent.Request<Texture2D>(AssetRoot+"HighRib",AssetRequestMode.ImmediateLoad);
        highRibWest=ModContent.Request<Texture2D>(AssetRoot+"HighRibWest",AssetRequestMode.ImmediateLoad);
        // The bay PNGs still belong to their ModTile types and the world builder.
        // For rendering, use the three preassembled surfaces. Sampling one
        // continuous RGBA surface prevents dark mask borders at fractional zoom.
        Register("WestWing",SanctuaryLayout.Residence.Left,SanctuaryLayout.Residence.Top);
        Register("Nave",SanctuaryLayout.HighSanctum.Left,SanctuaryLayout.HighSanctum.Top);
        Register("EastWing",SanctuaryLayout.Barracks.Left,SanctuaryLayout.Barracks.Top);
        tracery=ModContent.Request<Texture2D>(AssetRoot+"Tracery",AssetRequestMode.ImmediateLoad);
        zephyr=ModContent.Request<Texture2D>(AssetRoot+"Zephyr",AssetRequestMode.ImmediateLoad);
        string[] names={"Empyrean","Mist","Cloudbank","Nimbus"};
        for(int i=0;i<names.Length;i++)
            Layers[i]=ModContent.Request<Texture2D>(AssetRoot+names[i],AssetRequestMode.ImmediateLoad);
    }
    public override void Unload(){tracery=zephyr=null;Array.Clear(Layers,0,Layers.Length);Modules.Clear();arch=highRib=archWest=highRibWest=null;}
    private static readonly System.Collections.Generic.List<(Asset<Texture2D> Art,Vector2 Position)> Modules=new();
    private static Asset<Texture2D>? arch,highRib,archWest,highRibWest;
    private static void Register(string name,int x,int y)
    {
        Modules.Add((ModContent.Request<Texture2D>(AssetRoot+"Architecture/"+name,AssetRequestMode.ImmediateLoad),
            new Vector2(x*16,y*16)));
    }

    // Work in camera space. Only the repeat index is integral, never the displacement.
    private static void Sky(SpriteBatch sb)
    {
        Vector2 center=Main.screenPosition+new Vector2(Main.screenWidth,Main.screenHeight)*.5f;
        Vector2 delta=center-new Vector2(SanctuaryLayout.Axis*16,213*16);
        for(int k=0;k<4;k++)
        {
            Texture2D tex=Layers[k]!.Value;
            float drift=(float)(Main.GameUpdateCount/60.0*Drift[k]%tex.Width);
            float ox=Main.screenWidth*.5f-delta.X*Parallax[k]-Offset[k]+drift;
            float oy=Main.screenHeight*.5f-delta.Y*Parallax[k]-(k==0?757:k==1?298:k==2?135:904);
            int step=k==0?tex.Height:Rows[k];
            for(int j=(int)MathF.Floor((-oy-32)/step);oy+j*step<Main.screenHeight+32;j++)
            {
                float start=ox-(k==0?0:j*587);
                for(int i=(int)MathF.Floor((-start-32)/tex.Width);start+i*tex.Width<Main.screenWidth+32;i++)
                {
                    SpriteEffects flip=SpriteEffects.None;
                    if(k==0 && (i&1)!=0)flip|=SpriteEffects.FlipHorizontally;
                    if(k==0 && (j&1)!=0)flip|=SpriteEffects.FlipVertically;
                    sb.Draw(tex,new Vector2(start+i*tex.Width,oy+j*step),null,Tint[k],0f,Vector2.Zero,1f,flip,0);
                }
            }
        }
    }

    // Draw the preassembled visual surfaces once, before NPCs and players.
    // Tile and platform hooks still own collision and framing.
    internal static void DrawScene(SpriteBatch sb)
    {
        Sky(sb);
        int left=Math.Max(333,(int)(Main.screenPosition.X/16)-2);
        int right=Math.Min(605,(int)((Main.screenPosition.X+Main.screenWidth)/16)+3);
        int top=Math.Max(155,(int)(Main.screenPosition.Y/16)-2);
        int bottom=Math.Min(257,(int)((Main.screenPosition.Y+Main.screenHeight)/16)+3);
        for(int x=left;x<right;x++)
        for(int y=top;y<bottom;y++)
            Wall(sb,new Vector2(x*16,y*16)-Main.screenPosition,x,y);

        // The springers sit behind the parapet. Both feet land inside the roof trim.
        Rib(sb,516,171,false,true);
        Rib(sb,522,179,false,false);
        Rib(sb,417,171,true,true);
        Rib(sb,416,179,true,false);
        foreach(var m in Modules)
        {
            var p=m.Position-Main.screenPosition;
            var tex=m.Art.Value;
            if(p.X+tex.Width>=-32 && p.Y+tex.Height>=-32 && p.X<Main.screenWidth+32 && p.Y<Main.screenHeight+32)
                sb.Draw(tex,p,Color.White);
        }
        SanctuarySceneArt.DrawLips(sb);
    }

    private static void Rib(SpriteBatch sb,int x,int y,bool west,bool high)
    {
        // Each span is authored on the facade's 2px grid. The western bays have different spacing.
        var tex=(west ? (high ? highRibWest : archWest) : (high ? highRib : arch))!.Value;
        Vector2 p=new Vector2(x*16-(west?tex.Width:0),y*16)-Main.screenPosition;
        sb.Draw(tex,p,null,Color.White,0,Vector2.Zero,1f,
            west?SpriteEffects.FlipHorizontally:SpriteEffects.None,0);
    }
    private static int Wrap(int v,int size)=>((v%size)+size)%size;
    internal static bool Draw(int i,int j,int material,bool wall,SpriteBatch batch)
    {
        if(!SanctuaryAccess.Active)return true;
        return false;
    }
}

public abstract class SanctuarySolid : ModTile
{
    public override string Texture=>"Terraria/Images/Tiles_"+TileID.MarbleBlock;
    protected abstract int Material {get;}
    protected abstract Color MapColor {get;}
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type]=true;Main.tileBlockLight[Type]=true;Main.tileNoSunLight[Type]=true;
        MineResist=999f;MinPick=9999;AddMapEntry(MapColor);
    }
    public override bool CanKillTile(int i,int j,ref bool blockDamaged)=>false;
    public override bool CanExplode(int i,int j)=>false;
    public override bool Slope(int i,int j)=>false;
    public override bool PreDraw(int i,int j,SpriteBatch spriteBatch)=>SanctuaryMaterialArt.Draw(i,j,Material,false,spriteBatch);
}
public sealed class SanctuaryMarble : SanctuarySolid
{
    protected override int Material=>0;
    protected override Color MapColor=>new(235,240,246);
}
public sealed class SanctuarySteel : SanctuarySolid
{
    protected override int Material=>1;
    protected override Color MapColor=>new(159,180,199);
}
public sealed class SanctuaryCornice : SanctuarySolid
{
    protected override int Material=>2;
    protected override Color MapColor=>new(185,234,250);
}
public abstract class SanctuaryBaseWall : ModWall
{
    public override string Texture=>"Terraria/Images/Wall_"+WallID.MarbleBlock;
    protected abstract int Material {get;}
    protected abstract Color MapColor {get;}
    public override void SetStaticDefaults(){ Main.wallHouse[Type]=false;AddMapEntry(MapColor); }
    public override bool CanExplode(int i,int j)=>false;
    public override void KillWall(int i,int j,ref bool fail)=>fail=true;
    public override void ModifyLight(int i,int j,ref float r,ref float g,ref float b)
    {r=.68f;g=.73f;b=.84f;}
    public override bool PreDraw(int i,int j,SpriteBatch spriteBatch)=>SanctuaryMaterialArt.Draw(i,j,Material,true,spriteBatch);
}
public sealed class SanctuaryWall : SanctuaryBaseWall
{
    protected override int Material=>4;
    protected override Color MapColor=>new(205,222,235);
}
public sealed class SanctuaryRecess : SanctuaryBaseWall
{
    protected override int Material=>3;
    protected override Color MapColor=>new(126,158,183);
}
// The actual collision/framing is vanilla platforms; only the texture is replaced.
public sealed class SanctuaryPlatformArt : GlobalTile
{
    public override bool PreDraw(int i,int j,int type,SpriteBatch spriteBatch)
    {
        if(type!=TileID.Platforms||!SubworldSystem.IsActive<SanctuarySubworld>())return true;
        return SanctuarySceneArt.DrawPlatform(i,j,spriteBatch);
    }
}
