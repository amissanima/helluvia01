using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

// Mouth anchors measured from the seven existing 56x44 Weasel sheets. No new body atlases.
internal static class FamiliarWeaselLantern
{
    public const float WorldScale=.68f;
    private static readonly Vector2 Hinge=new(8,2);
    private static readonly Rectangle Glass=new(6,10,5,8);
    private static readonly Point[] Idle={new(48,26),new(47,20)};
    private static readonly Point[] Run={new(50,29),new(50,28),new(51,28),new(52,27),new(51,28),new(49,25)};
    private static readonly Point[] Flight={new(47,16),new(48,18),new(49,18)};
    private static readonly Point[] Swim={new(50,18),new(50,18),new(50,18),new(50,18),new(50,18)};
    private static readonly Point[] Pet={new(51,38),new(45,37),new(45,37),new(45,34)};
    private static readonly Point[] Peek={new(48,29),new(42,16),new(40,14)};
    private static readonly Point[] Sleep={new(40,34),new(40,33)};

    public static Vector2 Anchor(PetClip clip,Rectangle frame,Vector2 pivot,Vector2 scale,int facing,float angle)
    {
        var points=clip.Name switch
        {
            "Weasel_Run"=>Run,"Weasel_Flight"=>Flight,"Weasel_Swim"=>Swim,
            "Weasel_Pet"=>Pet,"Weasel_Peek"=>Peek,"Weasel_Sleep"=>Sleep,_=>Idle
        };
        var mouth=points[Math.Clamp(frame.Y/clip.Height,0,points.Length-1)];
        float x=(mouth.X+1-clip.Pivot.X)*scale.X*facing;
        float y=(mouth.Y-clip.Pivot.Y)*scale.Y;
        float c=MathF.Cos(angle),s=MathF.Sin(angle);
        return pivot+new Vector2(x*c-y*s,x*s+y*c);
    }

    public static void Draw(SpriteBatch sb,Texture2D texture,Vector2 hinge,Color light,Color glassColor,float angle,float scale)
    {
        // Metal keeps its own colors; only the neutral, opaque glass rectangle takes RGB.
        sb.Draw(texture,hinge,null,light,angle,Hinge,scale,SpriteEffects.None,0);
        Color tint=new((int)light.R*glassColor.R/255,(int)light.G*glassColor.G/255,(int)light.B*glassColor.B/255,(int)light.A);
        sb.Draw(texture,hinge,Glass,tint,angle,Hinge-new Vector2(Glass.X,Glass.Y),scale,SpriteEffects.None,0);
    }
}
