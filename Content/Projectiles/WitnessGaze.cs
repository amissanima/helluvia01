using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Projectiles;

public sealed class WitnessGaze : ModProjectile
{
    private const int Lock = 62, FirstCut = 76, LastCut = 94, Duration = 125;
    private static readonly string[] Lids = { "eyes/variants/eye_3_01","wrong_door/eyes/eye_09","eyes/variants/eye_3_04","eyes/variants/eye_3_02" };
    private static readonly string[] Pupils = { "eyes/pupils/pupil_01","eyes/pupils/pupil_05","eyes/pupils/pupil_07" };
    private static readonly float[] CutAngles = { -.57f, .84f, -.17f };
    private int Age => (int)Projectile.ai[2];
    private Vector2 extent;
    private bool lostTarget;
    private Rectangle frame;
    private Vector2 spriteCenter;
    private float spriteRotation, spriteScale;
    private SpriteEffects flip;
    public override string Texture => WitnessArt.Root + Lids[0];

    internal static NPC SelectTarget(Player player)
    {
        NPC best = null;
        float bestScore = float.MaxValue;
        Vector2 cursor = Main.MouseWorld;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy() || Vector2.DistanceSquared(player.Center,npc.Center) > 900*900) continue;
            Vector2 closest = Vector2.Clamp(cursor,npc.position,npc.position+npc.Size);
            float distance = Vector2.Distance(cursor,closest);
            float score = distance + Vector2.Distance(cursor,npc.Center)*.01f;
            if (distance > 70 || score >= bestScore) continue;
            best = npc;
            bestScore = score;
        }
        return best;
    }
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.timeLeft = Duration;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 8;
        Projectile.netImportant = true;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => !lostTarget && (Age == FirstCut || Age == FirstCut+9 || Age == LastCut);
    public override bool? CanHitNPC(NPC target) => target.whoAmI == (int)Projectile.ai[0] && target.type == (int)Projectile.ai[1];
    public override bool CanHitPvp(Player target) => false;

    public override void AI()
    {
        Projectile.ai[2]++;
        NPC npc = Main.npc[(int)Projectile.ai[0]];
        if (!npc.active || npc.type != (int)Projectile.ai[1] || npc.life <= 0) lostTarget = true;
        if (lostTarget)
        {
            if (Age < LastCut) { Projectile.ai[2] = LastCut; Projectile.timeLeft = Duration-LastCut; }
            return;
        }
        Projectile.Center = npc.Center;
        extent = Vector2.Clamp(npc.Size*.5f, new Vector2(12),new Vector2(120));
        if (Main.dedServ) return;
        frame = npc.frame;
        spriteRotation = npc.rotation;
        spriteScale = npc.scale;
        spriteCenter = npc.Bottom + new Vector2(0,npc.gfxOffY+4-frame.Height*npc.scale*.5f);
        flip = npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
    }

    private static float Ramp(float value) => MathHelper.SmoothStep(0,1,Math.Clamp(value,0,1));

    internal float SceneFocus => Ramp((Age+1)/9f)*Ramp((Duration-Age)/19f);

    internal void DrawEyeOpenings()
    {
        Vector2 center = Projectile.Center - Main.screenPosition;
        for (int i = 0; i < 16; i++) DrawEye(i, center, true);
    }

    private void DrawEye(int i, Vector2 center, bool openingOnly = false)
    {
        float show = Ramp((Age-i*3.2f)/10f)*Ramp((101-Age-i*.25f)/12f);
        if (show <= 0) return;
        float seed = Projectile.identity*.81f;
        float theta = i*2.4f + seed + .35f*MathF.Sin(i*4.6f+seed);
        float radius = .55f+.45f*MathF.Abs(MathF.Sin(i*8.17f+seed));
        Vector2 offset = theta.ToRotationVector2()*(extent + new Vector2(24+64*radius,16+54*radius));
        Vector2 focus = -offset.SafeNormalize(Vector2.UnitX);
        float align = Ramp((Age-48)/14f);
        float search = MathF.Sin(Age*.075f+i*1.7f)*(1-align);
        float angle = MathF.Atan2(focus.Y*(focus.X<0 ? -1:1),MathF.Abs(focus.X))*.32f + search*.25f;
        float blink = (Age+i*19)%53;
        float opening = Age >= Lock ? 1 : .10f+.90f*Ramp(MathF.Abs(blink-26)/4f);
        int style = i%Lids.Length;
        Texture2D lid = WitnessArt.Get(openingOnly ? Lids[style] + "_opening" : Lids[style]);
        float w = 17+17*MathF.Abs(MathF.Sin(i*5.7f+seed));
        float scale = w/lid.Width;
        float irisY = style == 1 ? -.22f : -.045f;
        Vector2 pos = center+offset;
        Main.spriteBatch.Draw(lid,pos,null,Color.White*show,angle,lid.Size()/2,new Vector2(scale,scale*opening),SpriteEffects.None,0);
        if (openingOnly) return;
        Vector2 gaze = focus.RotatedBy(-angle);
        Vector2 pupilOffset = new Vector2(w*(gaze.X*.13f+search*.11f),
            lid.Height*scale*irisY+w*gaze.Y*.044f)*new Vector2(1,opening);
        WitnessArt.Draw(Pupils[i%Pupils.Length],pos+pupilOffset.RotatedBy(angle),
            new Vector2(w*.22f,w*.25f*opening),Color.White*show,angle);
        if (i%2 == 0 && Age < FirstCut+2)
        {
            Vector2 tangent = new Vector2(-focus.Y,focus.X);
            Vector2 mark = center+offset*.57f;
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,mark,new Rectangle(0,0,1,1),
                Color.White*(show*.55f*Ramp((Age-32)/21f)),tangent.ToRotation()+search*.25f,
                new Vector2(.5f),new Vector2(w*.7f,1),SpriteEffects.None,0);
            WitnessArt.Draw("combat/trails/trail_01",mark,new Vector2(w*.95f,4),
                Color.White*(show*.67f*Ramp((Age-32)/21f)),tangent.ToRotation() + search*.25f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 center = Projectile.Center-Main.screenPosition;
        for (int i=0;i<16;i++) DrawEye(i,center);
        for (int i=0;i<CutAngles.Length;i++)
        {
            int t = Age-FirstCut-9*i;
            if (t<0 || t>10) continue;
            float strength = 1-t/11f;
            float angle = CutAngles[i]+.13f*MathF.Sin(Projectile.identity);
            float length = Math.Min(320,138+extent.Length()*1.25f);
            Vector2 normal = angle.ToRotationVector2().RotatedBy(MathHelper.PiOver2);
            WitnessArt.Draw("combat/trails_alt/trail_03",center,new(length,16*strength+3),Color.White*strength,angle);
            Texture2D pencil = WitnessArt.Get("combat/pencil_margin");
            int frameHeight = pencil.Height/8;
            int exposure = t/3;
            for (int side=-1; side<=1; side+=2)
            {
                int frameIndex = (exposure+2*i+(side+1)*2)%8;
                int span = Math.Min(pencil.Width/2,(int)(length*1.5f));
                var crop = new Rectangle(i*61+(side+1)*17,frameIndex*frameHeight,span,frameHeight);
                Main.spriteBatch.Draw(pencil,center+normal*(side*4.5f*strength),crop,Color.White*strength,
                    angle,crop.Size()*.5f,new Vector2(length/span,.44f),SpriteEffects.None,0);
            }
        }
        return false;
    }

    internal bool HasOutline => Age >= LastCut && frame.Width > 0 && frame.Height > 0;
    internal void DrawOutline(Effect effect)
    {
        Texture2D sprite = TextureAssets.Npc[(int)Projectile.ai[1]].Value;
        Vector2 size = sprite.Size();
        effect.Parameters["Texel"].SetValue(Vector2.One/size);
        effect.Parameters["FrameBounds"].SetValue(new Vector4((frame.X+.5f)/size.X,(frame.Y+.5f)/size.Y,
            (frame.Right-.5f)/size.X,(frame.Bottom-.5f)/size.Y));
        effect.Parameters["Phase"].SetValue((float)(Age/4));
        effect.Parameters["Opacity"].SetValue(Ramp((Duration-Age)/20f));
        Main.spriteBatch.Draw(sprite,spriteCenter-Main.screenPosition,frame,Color.White,spriteRotation,
            frame.Size()/2,spriteScale*1.09f,flip,0);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class WitnessOutlinePass : ModSystem
{
    private Effect pencil;
    public override void Unload()
    {
        var fx = pencil;
        Main.QueueMainThreadAction(() => fx?.Dispose());
    }

    public override void PostDrawTiles()
    {
        bool begun = false;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.ModProjectile is not WitnessGaze gaze || !gaze.HasOutline) continue;
            if (!begun)
            {
                pencil ??= new Effect(Main.graphics.GraphicsDevice,Mod.GetFileBytes("Content/Mechanics/WitnessOutline.fxc"));
                Main.spriteBatch.Begin(SpriteSortMode.Immediate,BlendState.AlphaBlend,SamplerState.PointClamp,
                    DepthStencilState.None,Main.Rasterizer,pencil,Main.GameViewMatrix.TransformationMatrix);
                begun = true;
            }
            gaze.DrawOutline(pencil);
        }
        if (begun) Main.spriteBatch.End();
    }
}
