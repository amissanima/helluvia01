#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    internal static void DrawMinaMirror(SpriteBatch sb,Vector2 p,float scale,float crack,int seed)
    {
        var pal=MinaIvoryWardPalette.Default;
        Texture2D bloom=SoftBloomCircle;
        sb.Draw(bloom,p,null,Emission(pal.SeraphAzure,0.4f),0,bloom.Size()/2,370f*scale/bloom.Width,SpriteEffects.None,0);
        Vector2 size=new Vector2(103,157)*scale;
        for(int j=0;j<80;j++)
        {
            float angle=j*MathHelper.TwoPi/80;
            Vector2 a=p+angle.ToRotationVector2()*size,b=p+(angle+MathHelper.TwoPi/80).ToRotationVector2()*size;
            MinaTellStroke(sb,a,b,6,Surface(pal.SlateShadow,0.72f));
            MinaTellStroke(sb,a,b,2,Emission(pal.IvoryGold,0.96f));
            if(j%10==0) DrawIvoryFacet(sb,a,angle,16,0.95f,j);
        }
        for(int y=-150;y<150;y+=3)
        {
            float w=MathF.Sqrt(1f-y*y/(157f*157f))*100*scale;
            MinaTellStroke(sb,p+new Vector2(-w,y*scale),p+new Vector2(w,y*scale),3.1f*scale,
                Surface(pal.ColdSteel,0.34f+0.09f*MathF.Sin(y*0.027f+seed)));
        }
        if(crack>0) MirrorCracks(sb,p,size,crack,seed);
    }
    internal static void MirrorCracks(SpriteBatch sb,Vector2 p,Vector2 size,float amount,int seed,float alpha=1f)
    {
        for(int i=0;i<13;i++)
        {
            float angle=i*2.39996f+seed;
            Vector2 a=p;
            for(int j=1;j<=10;j++)
            {
                float t=Math.Min(j*0.1f,amount);
                Vector2 b=p+(angle+0.086f*MathF.Sin(i*3+j*5)).ToRotationVector2()*size*t;
                MinaTellStroke(sb,a,b,3,Surface(new Color(19,28,55),0.73f*alpha));
                MinaTellStroke(sb,a,b,1.3f,Emission(Color.White,0.98f*alpha));
                if(j%3==0) MinaTellStroke(sb,b,b+(angle+0.7f).ToRotationVector2()*size*0.12f,1,Color.White*alpha);
                a=b;
                if(t>=amount) break;
            }
        }
    }

    private static bool DrawGlassFacet(SpriteBatch sb,Texture2D world,Vector2 p,float width,float rot,
        float spin,float alpha,Matrix view)
    {
        if(IvoryEffect is not { } fx) return false;
        EffectTechnique? technique=null;
        foreach(EffectTechnique t in fx.Techniques) if(t.Name=="Glass") technique=t;
        if(technique==null) return false;
        fx.CurrentTechnique=technique;
        fx.Parameters["uOrigin"].SetValue(Vector2.Transform(p,view));
        fx.Parameters["uCanvasSize"].SetValue(world.Size());
        fx.Parameters["uPhase"].SetValue(spin);
        fx.Parameters["uOpacity"].SetValue(alpha);
        fx.Parameters["uFacet"].SetValue(new Vector4(width,145f,MathF.Cos(rot),MathF.Sin(rot)));
        sb.End();
        sb.Begin(SpriteSortMode.Immediate,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,
            RasterizerState.CullNone,fx,view);
        sb.Draw(world,p,null,Color.White,rot,world.Size()*0.5f,new Vector2(width*2,290)/world.Size(),SpriteEffects.None,0);
        sb.End();
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,DepthStencilState.None,Main.Rasterizer,null,view);
        return true;
    }

    internal static void DrawMinaShard(SpriteBatch sb,Texture2D? world,Vector2 p,int i,float time,float alpha,Matrix view)
    {
        float spin=time*0.49f+i*2.4f;
        float width=54f+42f*(0.5f+0.5f*MathF.Cos(spin));
        float rot=0.45f*MathF.Sin(spin)+i*0.75f;
        Vector2 Point(float x,float y) => p+new Vector2(x*width,y*145).RotatedBy(rot);
        Vector2 a=Point(-0.28f,-1),b=Point(0.98f,0.28f),c=Point(-0.53f,1),d=Point(-0.91f,-0.31f);
        if(world!=null && !DrawGlassFacet(sb,world,p,width,rot,spin,alpha,view))
        {
            // Thin horizontal slices of the pre-composite world form a skewed, refracting shard.
            Vector2 sample=Vector2.Transform(p,view);
            for(int j=0;j<96;j++)
            {
                float t=j/96f;
                Vector2 l=t<0.345f?Vector2.Lerp(a,d,t/0.345f):Vector2.Lerp(d,c,(t-0.345f)/0.655f);
                Vector2 r=t<0.64f?Vector2.Lerp(a,b,t/0.64f):Vector2.Lerp(b,c,(t-0.64f)/0.36f);
                float len=(r-l).Length();
                if(len<1) continue;
                int w=Math.Clamp((int)(len*1.28f),1,world.Width);
                int x=Math.Clamp((int)(sample.X-w*0.5f+35*MathF.Sin(spin+t*2)),0,world.Width-w);
                int y=Math.Clamp((int)(sample.Y+(t-0.5f)*328),0,world.Height-4);
                sb.Draw(world,l,new Rectangle(x,y,w,4),Color.White*(alpha*0.8f),rot,Vector2.Zero,
                    new Vector2(len/w,0.93f),SpriteEffects.FlipHorizontally,0);
            }
        }
        void Edge(Vector2 x,Vector2 y)
        {
            Vector2 n=(y-x).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
            MinaTellStroke(sb,x-n*2,y-n*2,2,Surface(new Color(244,116,158),alpha*0.86f));
            MinaTellStroke(sb,x+n*2,y+n*2,2,Surface(new Color(42,166,245),alpha*0.94f));
            MinaTellStroke(sb,x,y,2,Color.White*alpha);
        }
        Edge(a,b);Edge(b,c);Edge(c,d);Edge(d,a);
        DrawIvoryFacet(sb,a,rot,33,alpha,i);
        IvoryRibbon(sb,a,c,1.8f,alpha*0.45f,Color.White);
    }

    internal static void DrawMirrorHeaven(SpriteBatch sb,float time,float alpha)
    {
        var vp=Main.instance.GraphicsDevice.Viewport;
        Vector2 span=new(vp.Width,vp.Height);
        sb.Draw(TextureAssets.MagicPixel.Value,new Rectangle(0,0,vp.Width,vp.Height),new Color(197,218,236)*alpha);
        for(int i=0;i<3;i++)
        {
            Vector2 p=span*new Vector2(0.18f+i*0.33f,0.29f+0.13f*MathF.Sin(time*0.23f+i*4));
            float r=(i==1?97:48)*span.Y/900f;
            var bloom=SoftBloomCircle;
            sb.Draw(bloom,p,null,Emission(Color.White,alpha),0,bloom.Size()/2,r*5/bloom.Width,SpriteEffects.None,0);
            for(int y=-(int)r;y<r;y++)
            {
                float w=MathF.Sqrt(r*r-y*y);
                MinaTellStroke(sb,p+new Vector2(-w,y),p+new Vector2(w,y),1.2f,new Color(12,19,36)*alpha);
            }
            IvoryEllipse(sb,p,r*1.23f,1,0,alpha,Color.White);
            IvoryEllipse(sb,p,r*1.83f,0.27f,i-0.3f,alpha,Color.White);
        }
        for(int i=0;i<125;i++)
        {
            float t=(i*0.618f+time*(0.028f+i%7*0.008f))%1;
            Vector2 p=span*new Vector2((i*0.75488f)%1,1-t);
            DrawIvoryFacet(sb,p,time+i,4+i%9,alpha*0.7f,i);
        }
    }

    internal static void DrawMinaStillness(SpriteBatch sb,Vector2 p,float w,float h,int tick,bool failed,float[] contour)
    {
        float fade=Math.Clamp((tick-24)/62f,0,1)*Math.Clamp((140-tick)/9f,0,1);
        float reach=new Vector2(Main.screenWidth,Main.screenHeight).Length();
        for(int i=0;i<240;i++)
        {
            Vector2 n=(i*MathHelper.TwoPi/240f).ToRotationVector2();
            float dist=Math.Min((w/2+5)/Math.Max(0.001f,Math.Abs(n.X)),(h/2+5)/Math.Max(0.001f,Math.Abs(n.Y)));
            if(contour[i]>0) dist=contour[i];
            float gap=tick>=126?(failed?0:dist):dist+MathF.Pow(1f-Math.Clamp((tick-26)/97f,0,1),3)*reach;
            if(gap>=reach) continue;
            Vector2 a=p+n*gap,b=p+n*reach;
            float intensity=fade*(tick>=126?0.94f:0.35f);
            MinaTellStroke(sb,a,b,tick>=126?2.7f:1.8f,Surface(new Color(30,53,86),intensity*0.63f));
            MinaTellStroke(sb,a,b,tick>=126?1.6f:0.84f,(failed?new Color(255,124,132):Color.White)*intensity);
        }
    }
}
