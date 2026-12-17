using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Particles;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Familiar;

internal static class FamiliarText
{
    public static string Get(string key,params object[] args)=>Language.GetTextValue("Mods.helluvia01.Familiar."+key,args);
}

// The meme uses a normal vertical sprite sheet; no GPU readback or runtime textures.
internal static class FamiliarVisuals
{
    private static readonly Color Ink=new(81,56,48), Paper=new(255,244,218), HeartPink=new(246,139,160);
    // Kept for the existing UI unload hook. No manually allocated textures remain.
    internal static void Clear() { }
    private static void Rect(Rectangle rect,Color color)=>Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,rect,new Rectangle(0,0,1,1),color);
    private static void Dot(Vector2 pos,int size,Color color)=>Rect(new Rectangle((int)pos.X-size/2,(int)pos.Y-size/2,size,size),color);
    public static void Draw(FamiliarPet pet,PetStateMachine state,Color light)
    {
        var p=pet.Projectile;var profile=pet.Profile;var skin=pet.Skin;
        var pose=state.State;
        bool wetManul=pet.HasCustomSwim && FamiliarMovement.InWater(p);
        if(wetManul)pose=Pose.Swim;
        if(!profile.Clips.ContainsKey(pose))pose=Pose.Idle;
        var clip=profile.Clips[pose];var sheet=ModContent.Request<Texture2D>(profile.Path(pet.Mod.Name,pose)).Value;
        var frame=clip.Frame(Math.Max(0,state.Age));
        var preset=profile.Visual.Sprites;
        float phase=(float)(Main.GameUpdateCount%3600)*preset.Frequency;
        float breath=pet.UsesMeme && (pose==Pose.Idle||pose==Pose.Sleep||pose==FamiliarPose.Sit)?MathF.Sin(phase)*preset.Breath:0;
        Vector2 pivot=p.Bottom-Main.screenPosition;
        Vector2 scale=new Vector2(1+breath,1-breath)*profile.Visual.Scale;
        if(pet.UsesMeme && pet.StretchTicks>0 && (pose==Pose.Idle || pose==FamiliarPose.Sit))
        {float stretch=MathF.Sin(pet.StretchTicks/25f*MathHelper.Pi)*.12f;scale*=new Vector2(1+stretch,1-stretch*.6f);}
        float angle=pose==Pose.Fly?Math.Clamp(p.velocity.X*.012f,-.2f,.2f)+MathF.Sin(phase)*.045f:wetManul?Math.Clamp(p.velocity.Y*.014f*state.Facing,-.13f,.13f):0;
        if(pose==Pose.Fly)pivot.Y+=MathF.Sin(phase)*2;
        var flip=state.Facing<0?SpriteEffects.FlipHorizontally:SpriteEffects.None;
        // Soft shared glow texture doubles as a subdued ground shadow.
        if(pose!=Pose.Fly && pose!=Pose.Swim)
        {
            var shadow=EffectDrawing.SoftBloomCircle;
            Main.EntitySpriteDraw(shadow,pivot+new Vector2(0,1),null,EffectDrawing.Surface(Color.Black,.35f),0,shadow.Size()/2,new Vector2((pet.IsWeasel?26f:37f)/shadow.Width,(pet.IsWeasel?6f:9f)/shadow.Height),SpriteEffects.None);
        }
        if(pet.UsesMeme && pet.MemeTicks>0)
        {
            // Fixed upright anchor; the sheet changes yaw, never screen-space rotation.
            FamiliarMeme.Draw(pet,p.Bottom-Main.screenPosition,light);
            return;
        }
        if(pet.IsManul && pose==Pose.Fly)DrawManulBalloon();
        Main.EntitySpriteDraw(sheet,pivot,frame,light,angle,clip.Pivot,scale,flip);
        // Wardrobe preferences are local; other players still see the standard skin.
        var care=p.owner==Main.myPlayer?Main.LocalPlayer.GetModPlayer<FamiliarPlayer>().Care:null;
        var selectedAccessory=care==null?FamiliarAccessory.None:Main.LocalPlayer.GetModPlayer<FamiliarPlayer>().CurrentAccessory;
        if(pet.IsWeasel)
        {
            if(FamiliarWeaselAccessories.TryGet(skin,selectedAccessory,clip,frame,pivot,clip.Pivot,scale,state.Facing,angle,out var jewel,out var jewelAt,out var jewelOrigin))
                Main.EntitySpriteDraw(jewel,jewelAt,null,light,angle,jewelOrigin,scale,flip);
        }
        else
        {
            var accessory=FamiliarCosmetics.Overlay(skin,clip.Name,selectedAccessory);
            if(accessory!=null)Main.EntitySpriteDraw(accessory,pivot,frame,light,angle,clip.Pivot,scale,flip);
        }
        if(pet.IsManul && pose==Pose.Fly)
        {
            var harness=ModContent.Request<Texture2D>(skin.Prop(pet.Mod.Name,"Harness")).Value;
            Main.EntitySpriteDraw(harness,pivot,frame,light,angle,clip.Pivot,scale,flip);
        }
        if(wetManul)
        {
            // A few tiny trailing bubbles, synchronized to the stroke cycle.
            for(int i=0;i<3;i++)
            {
                float t=((state.Age+i*9)%27)/27f;
                var at=pivot+new Vector2(-state.Facing*(20+12*t),-9-18*t+MathF.Sin(t*5+i)*2);
                Dot(at,2,EffectDrawing.Surface(new Color(179,219,229),(1-t)*.65f));
                Dot(at-new Vector2(1,1),1,EffectDrawing.Surface(Color.White,(1-t)*.55f));
            }
        }
        if(pet.MemeTicks==0)
        {
            if(pet.Task==FamiliarTask.Light)
            {
                var glow=EffectDrawing.SoftBloomCircle;
                if(pet.IsWeasel)
                {
                    var at=FamiliarWeaselLantern.Anchor(clip,frame,pivot,scale,state.Facing,angle);
                    float swing=Math.Clamp(p.velocity.X*.025f,-.2f,.2f)+MathF.Sin(phase)*.07f;
                    var lantern=ModContent.Request<Texture2D>(skin.Prop(pet.Mod.Name,"Lantern")).Value;
                    Main.EntitySpriteDraw(glow,at+new Vector2(0,7),null,EffectDrawing.Surface(pet.LanternColor,.24f*pet.LightStrength/100f),0,glow.Size()/2,50f/glow.Width,SpriteEffects.None);
                    FamiliarWeaselLantern.Draw(Main.spriteBatch,lantern,at,light,pet.LanternColor,swing,FamiliarWeaselLantern.WorldScale);
                }
                else
                {
                    Vector2 pos=pivot+new Vector2(state.Facing*(pet.IsManul?26:19),-15);
                    Main.EntitySpriteDraw(glow,pos,null,EffectDrawing.Surface(pet.LanternColor,.24f*pet.LightStrength/100f),0,glow.Size()/2,64f/glow.Width,SpriteEffects.None);
                    Prop("Lantern",pos,new Vector2(10,3),FamiliarCosmetics.LanternSprite(pet.LanternColor));
                }
            }
            else if(pet.CarryType>0)DrawItem(pet.CarryType,pivot+new Vector2(state.Facing*(pet.IsManul?25:15),-11),light,16);
            else if(pet.WeaselGiftType>0)DrawItem(pet.WeaselGiftType,pivot+new Vector2(state.Facing*17,-12),light,12);
            else if(Main.raining && Main.player[p.owner].ZoneOverworldHeight && (pose is Pose.Idle or FamiliarPose.Sit || pet.IsManul && pose==FamiliarPose.Rest))
                Prop("Umbrella",pivot+new Vector2(0,-29),new Vector2(15,23));
            else if(pet.UsesMeme && pose==FamiliarPose.Sit && state.Age%240<95)
                Prop("Book",pivot+new Vector2(state.Facing*10,-3),new Vector2(14,14));
        }
        if(pet.PetTicks>0)
        {
            float t=1-pet.PetTicks/(float)FamiliarSettings.PetDuration;
            for(int i=0;i<3;i++)
            {
                float k=(t+i*.18f)%1;Vector2 pos=pivot+new Vector2((i-1)*12+MathF.Sin(k*5+i)*3,-32-k*26);
                Heart(pos,EffectDrawing.Surface(HeartPink,Math.Min(1,(1-k)*2)));
            }
        }
        if(pet.JoyTicks>0)
        {
            var star=EffectDrawing.PointedStarRay;
            for(int i=0;i<3;i++)
            {
                float a=phase+i*MathHelper.TwoPi/3;
                Main.EntitySpriteDraw(star,pivot+new Vector2(MathF.Cos(a)*22,-29+MathF.Sin(a)*9),null,EffectDrawing.Surface(Color.Gold,pet.JoyTicks/45f),a,star.Size()/2,9f/star.Width,SpriteEffects.None);
            }
        }
        if(pose==Pose.Sleep && pet.SpeechTicks<=0)
            Utils.DrawBorderString(Main.spriteBatch,"z",pivot+new Vector2(9,-28-MathF.Sin(phase)*4),Paper,.75f);
        if(pet.SpeechTicks>0 && pet.Speech!=FamiliarSpeech.None && pet.Speech!=FamiliarSpeech.Meme)
            Bubble(pet.IsWeasel?FamiliarWeaselSpeech.Line(pet.Speech,pet.SpeechVariant):FamiliarDialogue.Line(pet.Speech,pet.SpeechVariant,pet.IsManul),p.Top-Main.screenPosition-new Vector2(0,pet.IsManul && pose==Pose.Fly?90:22),Math.Min(1,pet.SpeechTicks/12f));
        else if(p.owner==Main.myPlayer && !Main.playerInventory && !Main.LocalPlayer.mouseInterface && pet.Hovered && Main.LocalPlayer.Distance(p.Center)<FamiliarSettings.InteractionRange)
            Heart(p.Top-Main.screenPosition-new Vector2(0,18),HeartPink);
        if(p.owner==Main.myPlayer && Main.LocalPlayer.GetModPlayer<FamiliarPlayer>().ShowMarkers && pet.Brain.DiscoveryTicks>0 && pet.Brain.Discovery.HasValue)
        {
            var center=pet.Brain.Discovery.Value.ToVector2()*16+new Vector2(8,8)-Main.screenPosition;
            float opacity=Math.Min(1,pet.Brain.DiscoveryTicks/30f)*.7f;
            for(int i=0;i<12;i++)
            {
                float a=i*MathHelper.TwoPi/12+phase*.18f;
                Dot(center+new Vector2(MathF.Cos(a),MathF.Sin(a))*(14+MathF.Sin(phase)*2),2,EffectDrawing.Surface(Color.Gold,opacity));
            }
        }
        if(p.owner==Main.myPlayer && !Main.playerInventory)
        {
            var data=Main.LocalPlayer.GetModPlayer<FamiliarPlayer>();var work=data.Work;
            if(work.Aim!=FamiliarWorkKind.None || work.Pending is FamiliarWorkKind.Torch or FamiliarWorkKind.Plant)
            {
                Point site=work.Aim!=FamiliarWorkKind.None?Main.MouseWorld.ToTileCoordinates():work.Tile;
                if(WorldGen.InWorld(site.X,site.Y,10))
                {
                    Vector2 at=site.ToVector2()*16-Main.screenPosition;
                    var tint=EffectDrawing.Surface(HeartPink,.8f);
                    int x=(int)at.X,y=(int)at.Y;
                    Rect(new Rectangle(x,y,16,2),tint);Rect(new Rectangle(x,y+14,16,2),tint);
                    Rect(new Rectangle(x,y,2,16),tint);Rect(new Rectangle(x+14,y,2,16),tint);
                }
            }
        }
        void DrawManulBalloon()
        {
            // The cat is about 50 pixels wide in world space; the balloon is about 54.
            // Its knot and the two harness cords move together, behind the body.
            var tex=ModContent.Request<Texture2D>(skin.Prop(pet.Mod.Name,"Balloon")).Value;
            int index=frame.Y/clip.Height;
            float bob=index==1?1:index==3?-1:0;
            Vector2 Anchor(float x,float y)
            {
                x=(x-clip.Pivot.X)*scale.X*state.Facing;
                y=(y+bob-clip.Pivot.Y)*scale.Y;
                return pivot+new Vector2(x*MathF.Cos(angle)-y*MathF.Sin(angle),x*MathF.Sin(angle)+y*MathF.Cos(angle));
            }
            var left=Anchor(29,20);var right=Anchor(46,17);
            var knot=(left+right)*.5f+new Vector2(MathF.Sin(phase*.75f)*3-Math.Clamp(p.velocity.X*.35f,-5f,5f),-19);
            Cord(knot,left);Cord(knot,right);
            // Premultiplied-safe uniform transparency on a binary-alpha texture.
            Main.EntitySpriteDraw(tex,knot,null,light*.58f,MathF.Sin(phase*.75f)*.06f,new Vector2(30,63),.87f,SpriteEffects.None);
            void Cord(Vector2 a,Vector2 b)
            {
                var delta=b-a;
                var tint=new Color(light.R*100/255,light.G*83/255,light.B*78/255,(int)light.A);
                Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value,a,new Rectangle(0,0,1,1),tint,MathF.Atan2(delta.Y,delta.X),new Vector2(0,.5f),new Vector2(delta.Length(),1.15f),SpriteEffects.None);
            }
        }
        void Prop(string name,Vector2 pos,Vector2 origin,Color? tint=null)
        {
            string path=skin.Prop(pet.Mod.Name,name);
            if(!ModContent.HasAsset(path))path=FamiliarSkins.Munchkin.Prop(pet.Mod.Name,name);
            if(!ModContent.HasAsset(path))return;
            var tex=ModContent.Request<Texture2D>(path).Value;
            Main.EntitySpriteDraw(tex,pos,null,tint.HasValue?new Color(light.R*tint.Value.R/255,light.G*tint.Value.G/255,light.B*tint.Value.B/255,(int)light.A):light,0,origin,.76f,SpriteEffects.None);
        }
    }
    private static void Heart(Vector2 pos,Color color)
    {
        // 7x6 pixel heart, no asset needed.
        string[] mask={"0110110","1111111","1111111","0111110","0011100","0001000"};
        for(int y=0;y<mask.Length;y++)for(int x=0;x<7;x++)if(mask[y][x]=='1')Dot(pos+new Vector2(x-3,y-3)*1.5f,2,color);
    }
    private static void Bubble(string text,Vector2 anchor,float alpha)
    {
        var font=FontAssets.MouseText.Value;const float scale=.82f;
        var size=font.MeasureString(text)*scale;
        var box=new Rectangle((int)(anchor.X-size.X/2-9),(int)(anchor.Y-size.Y-10),(int)size.X+18,(int)size.Y+10);
        Rect(new Rectangle(box.X-1,box.Y-1,box.Width+2,box.Height+2),EffectDrawing.Surface(Ink,alpha));
        Rect(box,EffectDrawing.Surface(Paper,alpha));
        for(int i=0;i<5;i++)Rect(new Rectangle((int)anchor.X-5+i,box.Bottom+i,10-i*2,1),EffectDrawing.Surface(Ink,alpha));
        for(int i=0;i<4;i++)Rect(new Rectangle((int)anchor.X-4+i,box.Bottom+i,8-i*2,1),EffectDrawing.Surface(Paper,alpha));
        Main.spriteBatch.DrawString(font,text,new Vector2(box.X+9,box.Y+5),EffectDrawing.Surface(Ink,alpha),0,Vector2.Zero,scale,SpriteEffects.None,0);
    }
    internal static void DrawItem(int type,Vector2 pos,Color tint,float size)
    {
        if(type<=0 || type>=ItemLoader.ItemCount)return;
        Main.instance.LoadItem(type);var tex=TextureAssets.Item[type].Value;
        var frame=Main.itemAnimations[type]?.GetFrame(tex)??tex.Bounds;
        Main.EntitySpriteDraw(tex,pos,frame,tint,0,new Vector2(frame.Width,frame.Height)/2,Math.Min(size/frame.Width,size/frame.Height),SpriteEffects.None);
    }
}
