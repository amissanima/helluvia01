using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

// Three small reusable sprites, anchored to the actual head in each frame.
// All body atlases and the existing cat cosmetics remain untouched.
internal static class FamiliarWeaselAccessories
{
    private static readonly Point[] Idle={new(36,24),new(35,19)};
    private static readonly Point[] Run={new(39,26),new(40,25),new(41,25),new(42,24),new(41,25),new(39,22)};
    private static readonly Point[] Flight={new(36,14),new(37,16),new(38,16)};
    private static readonly Point[] Swim={new(39,15),new(39,15),new(39,15),new(39,15),new(39,15)};
    private static readonly Point[] Pet={new(40,34),new(35,33),new(35,33),new(35,30)};
    private static readonly Point[] Peek={new(36,27),new(32,14),new(30,8)};
    private static readonly Point[] Sleep={new(30,31),new(30,30)};
    private static Point Ear(PetClip clip,Rectangle frame)
    {
        var points=clip.Name switch
        {
            "Weasel_Run"=>Run,"Weasel_Flight"=>Flight,"Weasel_Swim"=>Swim,
            "Weasel_Pet"=>Pet,"Weasel_Peek"=>Peek,"Weasel_Sleep"=>Sleep,_=>Idle
        };
        return points[Math.Clamp(frame.Y/clip.Height,0,points.Length-1)];
    }
    public static bool TryGet(FamiliarSkin skin,FamiliarAccessory accessory,PetClip clip,Rectangle frame,
        Vector2 pivot,Vector2 origin,Vector2 scale,int facing,float angle,
        out Texture2D texture,out Vector2 at,out Vector2 accessoryOrigin)
    {
        texture=null;at=pivot;accessoryOrigin=Vector2.Zero;
        if(accessory==FamiliarAccessory.None)return false;
        string path="helluvia01/"+skin.Profile.Folder+"/Cosmetics/"+accessory;
        if(!ModContent.HasAsset(path))return false;
        texture=ModContent.Request<Texture2D>(path).Value;
        var ear=Ear(clip,frame);
        // Bow lies below the ear, the flower/star sit on the ear itself.
        float x=ear.X+(accessory==FamiliarAccessory.Bow?-2:0);
        float y=ear.Y+(accessory==FamiliarAccessory.Bow?5:-1);
        x=(x-origin.X)*scale.X*facing;y=(y-origin.Y)*scale.Y;
        float c=MathF.Cos(angle),s=MathF.Sin(angle);
        at=pivot+new Vector2(x*c-y*s,x*s+y*c);
        accessoryOrigin=new Vector2(texture.Width,texture.Height)*.5f;
        return true;
    }
}

// Draw the actual animal under the real player, including the real legs/armor.
// No baked-in boots, no fake mask, no second world projectile draw.
public sealed class FamiliarWeaselPeekLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition()=>PlayerDrawLayers.BeforeFirstVanillaLayer;
    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)=>
        drawInfo.shadow==0f && !drawInfo.drawPlayer.dead && !Main.gameMenu;
    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        var owner=drawInfo.drawPlayer;
        var data=owner.GetModPlayer<FamiliarPlayer>();
        var pet=data.ActivePet;
        if(pet==null || !pet.IsPeeking)return;
        var p=pet.Projectile;
        if(p.Distance(owner.Center)>90 || owner.gravDir!=1f)return;
        var clip=pet.Profile.Clips[FamiliarPose.Peek];
        int age=Math.Max(0,(int)p.ai[1]);
        int index=age<22?1:2;
        var frame=new Rectangle(0,index*clip.Height,clip.Width,clip.Height);
        int facing=p.ai[2]<0?-1:1;
        var flip=facing<0?SpriteEffects.FlipHorizontally:SpriteEffects.None;
        var scale=new Vector2(pet.Profile.Visual.Scale);
        // Keep the narrow upright body behind the legs; move only the reveal sideways.
        float reveal=MathHelper.Clamp((age-18)/20f,0f,1f)*MathHelper.Clamp((132-age)/22f,0f,1f);
        float edge=MathHelper.Lerp(8f,16f,reveal);
        float snout=index==1?42f:40f;
        float offset=edge-(snout-clip.Pivot.X)*scale.X;
        var pivot=new Vector2(owner.Center.X+facing*offset,owner.Bottom.Y)-Main.screenPosition;
        Point tile=p.Center.ToTileCoordinates();
        Color light=Lighting.GetColor(tile.X,tile.Y);
        var body=ModContent.Request<Texture2D>(pet.Profile.Path(pet.Mod.Name,FamiliarPose.Peek)).Value;
        drawInfo.DrawDataCache.Add(new DrawData(body,pivot,frame,light,0f,clip.Pivot,scale,flip,0));
        var accessory=owner.whoAmI==Main.myPlayer?data.CurrentAccessory:FamiliarAccessory.None;
        if(FamiliarWeaselAccessories.TryGet(pet.Skin,accessory,clip,frame,pivot,clip.Pivot,scale,facing,0f,out var tex,out var at,out var origin))
            drawInfo.DrawDataCache.Add(new DrawData(tex,at,null,light,0f,origin,scale,flip,0));
    }
}
