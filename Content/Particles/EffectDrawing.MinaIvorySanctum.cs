#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private const string IvorySanctumAsset = "helluvia01/Content/Effects/MinaIvorySanctum";
    private static Effect? IvoryEffect => ModContent.FileExists(IvorySanctumAsset + ".fxb") ? GetShader(IvorySanctumAsset) : null;

    internal static bool DrawMinaIvorySanctumSky(SpriteBatch sb, Viewport target, Vector2 size,
        Vector2 center, float opacity, float charge)
    {
        if (Main.dedServ || target.Width < 1 || target.Height < 1 || IvoryEffect is not { } fx)
            return false;
        fx.CurrentTechnique = fx.Techniques["Sky"];
        fx.Parameters["uCanvasSize"].SetValue(new Vector2(target.Width, target.Height));
        fx.Parameters["uVisibleSize"].SetValue(size);
        fx.Parameters["uOrigin"].SetValue(center);
        fx.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uCharge"].SetValue(charge);
        fx.Parameters["uOpacity"].SetValue(opacity);
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, fx, Matrix.Identity);
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, target.Width, target.Height), Color.White);
        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Matrix.Identity);
        return true;
    }

    internal static bool DrawMinaIvoryPrismCore(SpriteBatch sb, Vector2 screen, float diameter,
        float charge, float opacity, float seed, Matrix transform)
    {
        if (Main.dedServ || opacity <= 0.005f || IvoryEffect is not { } fx) return false;
        fx.CurrentTechnique = fx.Techniques["Prism"];
        fx.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uCharge"].SetValue(charge);
        fx.Parameters["uOpacity"].SetValue(opacity);
        fx.Parameters["uPhase"].SetValue(seed);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, fx, transform);
        // The core occupies 42% of this quad, the rest is a feathered optical corona.
        sb.Draw(pixel, screen, null, Color.White, 0f, pixel.Size() * 0.5f,
            new Vector2(diameter / 0.42f) / pixel.Size(), SpriteEffects.None, 0f);
        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, transform);
        return true;
    }

    private static void IvoryEllipse(SpriteBatch sb, Vector2 center, float radius, float squash,
        float angle, float opacity, Color color)
    {
        Texture2D ring = SoftShockwaveRing;
        sb.Draw(ring, center, null, Emission(color, opacity), angle, ring.Size() * 0.5f,
            new Vector2(radius * 2f, radius * 2f * squash) / ring.Size(), SpriteEffects.None, 0f);
    }

    internal static void DrawMinaIvoryOrbitCrown(SpriteBatch sb, Vector2 center, float radius,
        float time, float charge, float opacity)
    {
        if (opacity <= 0.005f) return;
        var pal = MinaIvoryWardPalette.Default;
        for (int i = 0; i < 3; i++)
        {
            float a = time * (i % 2 == 0 ? 0.46f : -0.59f) + i * MathHelper.Pi / 3f;
            float squash = 0.28f + 0.25f * (0.5f + 0.5f * MathF.Sin(time * 1.6f + i * 2.1f));
            float r = radius * (1f + i * 0.13f);
            IvoryEllipse(sb, center, r, squash, a, opacity * 0.52f,
                i == 1 ? pal.IvoryGold : pal.SeraphAzure);
            IvoryEllipse(sb, center, r * 0.985f, squash, a, opacity * 0.24f, pal.PureWhite);
            // Orbiting bright nodes ride on the exact ellipse, not its circular hull.
            float v = time * (1.9f + charge) + i * 1.83f;
            Vector2 node = center + new Vector2(MathF.Cos(v) * r, MathF.Sin(v) * r * squash).RotatedBy(a);
            DrawIvoryFacet(sb, node, a + v, 9f + 6f * charge, opacity * 0.80f, i);
        }
    }

    private static void DrawIvoryFacet(SpriteBatch sb, Vector2 center, float angle, float size,
        float opacity, int index)
    {
        if (size <= 1f || opacity <= 0.005f) return;
        var pal = MinaIvoryWardPalette.Default;
        Texture2D diamond = SoftSharpDiamond, bloom = SoftBloomCircle;
        Color tint = index % 3 == 1 ? pal.IvoryGold : pal.SeraphAzure;
        Vector2 dimensions = new Vector2(size * 2.1f, size * 0.68f) / diamond.Size();
        sb.Draw(bloom, center, null, Emission(tint, opacity * 0.25f), 0f, bloom.Size()*0.5f,
            size * 3.1f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Surface(pal.SlateShadow, opacity * 0.85f), angle, diamond.Size()*0.5f,
            dimensions * new Vector2(1.08f, 1.35f), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Emission(tint, opacity * 0.9f), angle, diamond.Size()*0.5f,
            dimensions, SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Emission(pal.PureWhite, opacity), angle, diamond.Size()*0.5f,
            dimensions * new Vector2(0.83f, 0.31f), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Emission(pal.PureWhite, opacity * 0.66f), angle + MathHelper.PiOver2, diamond.Size()*0.5f,
            dimensions * new Vector2(0.54f, 0.68f), SpriteEffects.None, 0f);
    }

    private static void IvoryRibbon(SpriteBatch sb, Vector2 a, Vector2 b, float width, float opacity, Color color)
    {
        Vector2 d = b-a;
        if (d.LengthSquared() <= 0.1f) return;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 pivot = new(0f, ribbon.Height*0.5f);
        sb.Draw(ribbon, a, null, Emission(color, opacity * 0.32f), d.ToRotation(), pivot,
            new Vector2((d.Length()+1f)/ribbon.Width, width*3.2f/ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, a, null, Emission(Color.White, opacity * 0.68f), d.ToRotation(), pivot,
            new Vector2((d.Length()+1f)/ribbon.Width, width/ribbon.Height), SpriteEffects.None, 0f);
    }

    // Six disarticulated glass prisms. Time is attack-local, not a world-clock speed switch.
    private static Vector2 IvoryPrismPosition(int index, float age, float gatherAt, float gatherLength)
    {
        float birth = Math.Clamp((age - index * 1.8f)/38f, 0f, 1f);
        float open = 1f - MathF.Pow(1f-birth, 3f);
        float progress = Math.Clamp((age-gatherAt)/gatherLength, 0f, 1f);
        float delay = (index % 3)*0.085f;
        float local = Math.Clamp((progress-delay)/(0.95f-delay), 0f, 1f);
        float pull = local*local*local;
        float a = index * MathHelper.TwoPi/6f + age*0.009f + 3.8f*pull;
        float radius = (390f+54f*(index%3))*open*(1f-pull);
        return new Vector2(MathF.Cos(a)*radius, MathF.Sin(a)*radius*(0.70f+0.08f*(index%3)));
    }

    internal static void DrawMinaIvoryOrrery(SpriteBatch sb, Vector2 center, float age, float gatherAt,
        float gatherLength, float time, float opacity)
    {
        var pal = MinaIvoryWardPalette.Default;
        float g = Math.Clamp((age-gatherAt)/gatherLength,0f,1f);
        Span<Vector2> nodes = stackalloc Vector2[6];
        for (int i=0; i<6; i++)
            nodes[i] = center + IvoryPrismPosition(i, age, gatherAt, gatherLength);
        float appear = MathHelper.SmoothStep(0f,1f,Math.Clamp(age/22f,0f,1f))*opacity;
        for (int i=0; i<6; i++)
        {
            Vector2 a=nodes[i], b=nodes[(i+1)%6];
            float distance=Vector2.Distance(a,center);
            float presence=appear * MathHelper.SmoothStep(0f,1f,Math.Clamp(distance/44f,0f,1f));
            if (presence <= 0.006f) continue;
            Vector2 chord=b-a;
            Vector2 mid=(a+b)*0.5f + chord.RotatedBy(MathHelper.PiOver2)*0.07f*MathF.Sin(time*1.7f+i);
            Vector2 prev=a;
            for (int j=1;j<=8;j++)
            {
                float t=j/8f, u=1f-t;
                Vector2 next=a*(u*u)+mid*(2f*u*t)+b*(t*t);
                IvoryRibbon(sb,prev,next,1.8f,presence*0.46f,pal.SeraphAzure);
                prev=next;
            }
            // Lens ribbons stream into the core; their travel never jumps when the verdict starts.
            if (g > 0f)
            {
                Vector2 radial=a-center;
                Vector2 bend=center+radial*0.54f+radial.RotatedBy(MathHelper.PiOver2)*0.24f;
                Vector2 Q(float t) => (1f-t)*(1f-t)*a+2f*t*(1f-t)*bend+t*t*center;
                prev=a;
                for (int j=1;j<=12;j++)
                {
                    float t=j/12f;
                    Vector2 next=Q(t);
                    float wave=0.35f+0.65f*MathF.Pow(0.5f+0.5f*MathF.Cos(t*10f-time*8f+i),5f);
                    IvoryRibbon(sb,prev,next,MathHelper.Lerp(1.4f,3.8f,g),
                        presence * wave * MathHelper.SmoothStep(0f,1f,g*2f),pal.IvoryGold);
                    prev=next;
                }
                for (int j=0;j<3;j++)
                {
                    float t=(time*(0.55f+g*0.30f)+i*0.13f+j/3f)%1f;
                    DrawIvoryFacet(sb,Q(t),(center-a).ToRotation(),6f+5f*g,presence*g,i);
                }
            }
            for (int j=5;j>=1;j--)
            {
                Vector2 old=center+IvoryPrismPosition(i, Math.Max(0f,age-j*2.5f),gatherAt,gatherLength);
                IvoryRibbon(sb,old,Vector2.Lerp(old,a,0.48f),1.7f+g,presence*(1f-j/6f)*0.30f,pal.SeraphAzure);
            }
            float scintillation=0.82f+0.18f*MathF.Sin(time*4.4f+i*2.3f);
            DrawIvoryFacet(sb,a,(a-center).ToRotation()+MathHelper.PiOver2,27f+8f*scintillation,presence,i);
        }
        DrawMinaIvoryOrbitCrown(sb,center,60f+42f*g,time, g, opacity);
        if (g>0.02f)
            DrawVortexSuctionArms(sb,center,time*(1f+g),5,120f+170f*g,24f,
                twistRadians:2.9f,maxThicknessPx:3.8f,darkColor:pal.SlateShadow,
                glowColor:pal.SeraphAzure,coreColor:pal.PureWhite,opacity:g*0.55f*opacity);
    }

    internal static void DrawMinaIvoryShockfront(SpriteBatch sb, Vector2 center, float age, bool verdict)
    {
        var pal=MinaIvoryWardPalette.Default;
        for(int i=0;i<4;i++)
        {
            float t=(age-i*4f)/(verdict?34f:28f);
            if(t<0f || t>=1f) continue;
            float ease=1f-MathF.Pow(1f-t,3f), fade=(1f-t)*(1f-t);
            float r=28f+(verdict?1050f:680f)*ease;
            float a=i*MathHelper.Pi/3f+0.24f;
            IvoryEllipse(sb,center,r,i==0?1f:0.35f+i*0.12f,a,fade*0.86f,i%2==0?pal.PureWhite:pal.SeraphAzure);
            IvoryEllipse(sb,center,r*0.94f,i==0?1f:0.35f+i*0.12f,a,fade*0.31f,pal.IvoryGold);
            for(int j=0;j<8;j++)
            {
                float v=j*MathHelper.TwoPi/8f+i*0.83f;
                Vector2 point=center+new Vector2(MathF.Cos(v)*r,MathF.Sin(v)*r*(i==0?1f:0.35f+i*0.12f)).RotatedBy(a);
                DrawIvoryFacet(sb,point,v+a,18f+24f*fade,fade*0.72f,j);
            }
        }
    }

    internal static void DrawMinaIvoryDangerRails(SpriteBatch sb, Vector2 startWorld, Vector2 endWorld,
        float halfWidth, float charge, bool firing)
    {
        var pal=MinaIvoryWardPalette.Default;
        Vector2 a=startWorld-Main.screenPosition, b=endWorld-Main.screenPosition;
        Vector2 axis=(b-a).SafeNormalize(Vector2.UnitX), n=new(-axis.Y,axis.X);
        float alpha=(0.34f+0.54f*charge)*(firing?0.55f:1f);
        for(int side=-1;side<=1;side+=2)
        {
            Vector2 shift=n*halfWidth*side;
            // Continuous white rails remain at the actual collision width, independent of beam glow.
            MinaTellStroke(sb,a+shift,b+shift,4.4f,Surface(pal.SlateShadow,alpha));
            MinaTellStroke(sb,a+shift,b+shift,1.6f,Emission(pal.PureWhite,alpha));
        }
    }
}
