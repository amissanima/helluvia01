using System;
using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class AbsoluteThrone : ModProjectile
{
    public override string Texture => AbsoluteArt.Root + "Throne/Effects/BeamColumn";
    internal int Age => 240 - Projectile.timeLeft;
    private SlotId voice;
    private bool singing;
    private Player Owner => Main.player[Projectile.owner];
    private float BeamWidth => MathHelper.Lerp(5, 152, AbsoluteArt.Ramp(Age,108,119));
    private Vector2 Crown => Projectile.Center - new Vector2(0, 222);
    private Vector2 Ground => new(Projectile.Center.X, Math.Max(Projectile.Center.Y, Projectile.ai[0]));

    public override void SetStaticDefaults() => Terraria.ID.ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 17;
        Projectile.timeLeft = 240;
    }
    public override bool? CanDamage() => Age >= 108 && Age < 150 ? null : false;
    public override bool? Colliding(Rectangle box, Rectangle target)
    {
        float contact = 0;
        return Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), Ground + Vector2.UnitY * 6,
            new Vector2(Projectile.Center.X, 0), BeamWidth, ref contact);
    }
    public override void AI()
    {
        if (!Owner.active || Owner.dead || (Projectile.owner == Main.myPlayer && Owner.HeldItem.ModItem is not Absolute))
        {
            Projectile.Kill();
            return;
        }
        Owner.heldProj = Projectile.whoAmI;
        Owner.ChangeDir(Projectile.Center.X < Owner.Center.X ? -1 : 1);
        Owner.itemTime = Owner.itemAnimation = 2;
        Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, -2.45f * Owner.direction * Owner.gravDir);
        if (Age == 30 && !Main.dedServ)
        {
            voice = SoundEngine.PlaySound(new SoundStyle(AbsoluteArt.Root + "Descent") { Volume = .94f }, Owner.Center);
            singing = true;
        }
        if (Age >= 154 && Age <= 196 && (Age - 154) % 7 == 0 && Projectile.owner == Main.myPlayer)
        {
            int i = (Age-154)/7;
            float x = MathF.Sin(i*2.4f) * 97;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Crown + new Vector2(x, 32),
                new Vector2(-x*.018f,2.7f), ModContent.ProjectileType<AbsoluteShard>(), Projectile.damage / 2,
                1, Projectile.owner, 1);
        }
        if (!Main.dedServ && Age >= 108 && Age < 150)
            Lighting.AddLight(Projectile.Center - Vector2.UnitY*30, 1.4f,.97f,.64f);
        if (!Main.dedServ && Age >= 124 && Age <= 160 && Age % 3 == 1)
            for (int i = 0; i < 4; i++)
            {
                float angle = -MathHelper.PiOver2 + Main.rand.NextFloat(-1.24f, 1.24f);
                BladeParticles.SwingFeather(Ground, angle.ToRotationVector2() * Main.rand.NextFloat(3, 8), i);
            }
    }
    public override void OnKill(int timeLeft)
    {
        if (singing && SoundEngine.TryGetActiveSound(voice, out var sound)) sound.Stop();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float t = Age;
        Vector2 floor = Ground, crown = Crown;
        float appear = AbsoluteArt.Ramp(t,30,72);
        float remain = 1 - AbsoluteArt.Ramp(t,154,232);
        Vector2 hand = Owner.MountedCenter + new Vector2(12*Owner.direction, -5);
        float returnToHand = AbsoluteArt.Ramp(t,194,239);
        float lift = AbsoluteArt.Ramp(t,23,49);
        Vector2 bladeOrigin = Vector2.Lerp(hand, Owner.Center - new Vector2(0,51), lift * (1-returnToHand));
        float spread = appear * (1-returnToHand);
        AbsoluteArt.Blade(bladeOrigin,-MathHelper.PiOver2,.86f,t,spread,opacity:1-spread);
        if (t < 30) return false;

        AbsoluteArt.Draw("Seraph/Presence_Full", crown - Vector2.UnitY * 22, new(528,352),0,
            AbsoluteArt.Ivory,.57f*appear*remain);
        for (int i=0;i<8;i++)
        {
            float a = i*MathHelper.TwoPi/8 + t*.006f;
            Vector2 point = crown + new Vector2(MathF.Cos(a)*149, MathF.Sin(a)*47);
            Vector2 fragment = Vector2.Lerp(bladeOrigin - Vector2.UnitY * 42,point,spread);
            AbsoluteArt.Draw(i%2==0?"Sword/Layers/FragmentHelixA":"Sword/Layers/FragmentHelixB",
                fragment,new(79),a+1.02f,AbsoluteArt.Ivory,spread);
        }
        for (int i=0;i<3;i++)
        {
            float opening = AbsoluteArt.Ramp(t,55+i*7,79+i*7);
            Vector2 at = crown + Vector2.UnitY * (i-1)*26;
            AbsoluteArt.Draw("Halo/Ring",at,new((285-i*35)*opening,48+i*9),
                .08f*MathF.Sin(t*.035f+i),i==1?AbsoluteArt.Lilac:Color.White,opening*remain);
        }
        for (int i=0;i<7;i++)
        {
            Vector2 eye = crown + new Vector2((i-3)*34,MathF.Cos(i*.98f)*20);
            float blink = AbsoluteArt.Ramp(t,72+i*3,81+i*3);
            if (blink <= 0) continue;
            Vector2 gaze = (floor-eye).SafeNormalize(Vector2.UnitY);
            Vector2 scanning = new(MathF.Sin(i + t*.055f), -.25f);
            gaze = Vector2.Lerp(scanning,gaze,AbsoluteArt.Ramp(t,84+i,105));
            AbsoluteArt.Draw(AbsoluteArt.Eyes[(int)(blink*5)],eye,new(49,32),gaze.X*.38f,AbsoluteArt.Ivory,remain);
            AbsoluteArt.Draw("Eyes/Watch",eye+gaze*5,new(28,18),gaze.X*.38f,Color.White,blink*remain);
        }
        float beam = AbsoluteArt.Ramp(t,106,109) * (1-AbsoluteArt.Ramp(t,145,158));
        float viewWidth = Main.screenWidth / Main.GameViewMatrix.Zoom.X;
        if (beam > 0)
        {
            // Frame the shaft against the actual viewport. Both upper edges stay off-screen at any zoom.
            float top = Math.Min(Crown.Y - 140, Main.Camera.Center.Y - Main.screenHeight / (2 * Main.GameViewMatrix.Zoom.Y) - 120);
            float bottom = Math.Min(floor.Y, Main.Camera.Center.Y + Main.screenHeight / (2 * Main.GameViewMatrix.Zoom.Y) + 120);
            float height = Math.Max(1,bottom - top);
            Vector2 mid = new(floor.X, top + height * .5f);
            float flare = AbsoluteArt.Ramp(t,108,120);
            AbsoluteArt.Draw("Throne/Effects/BeamBody_Tile",mid,new(BeamWidth*2.15f,height+4),0,
                AbsoluteArt.Gold,beam*.30f,source:new Rectangle(32,0,60,256));
            AbsoluteArt.Draw("Throne/Effects/BeamBody_Tile",mid,new(BeamWidth*1.62f,height+4),0,
                AbsoluteArt.Ivory,beam*.85f,source:new Rectangle(32,0,60,256));
            AbsoluteArt.Draw("Throne/Effects/BeamNeedle",mid,new(18,height*1.15f),0,Color.White,beam,
                source:new Rectangle(88,97,17,60));
            for (int i=0; i<4; i++)
            {
                float phase = (t*.008f + i*.25f)%1f;
                Vector2 at = new(floor.X,bottom-height*phase);
                AbsoluteArt.Draw("Halo/Ring",at,new(BeamWidth*(2.4f+phase),30+phase*42),
                    -.13f,AbsoluteArt.Ivory,beam*flare*MathF.Sin(phase*MathHelper.Pi)*.75f);
            }
            AbsoluteArt.Draw("Throne/Effects/BeamColumn",floor-Vector2.UnitY*83,new(BeamWidth*1.86f,175),0,
                Color.White,beam,source:new Rectangle(66,79,61,99));
            float impact = beam * AbsoluteArt.Ramp(t, 108, 114);
            Vector2 contact = floor - Vector2.UnitY * 3;
            float flash = impact * (1 - AbsoluteArt.Ramp(t, 125, 145));
            for (int i = -3; i <= 3; i++)
            {
                float phase = (t - 108) * .16f + i * 2.1f;
                float angle = -MathHelper.PiOver2 + i * .43f;
                float length = Main.screenHeight / Main.GameViewMatrix.Zoom.Y * (.49f + .045f * MathF.Sin(phase)) * flare;
                AbsoluteArt.Laser(contact, angle.ToRotationVector2(), length, flash);
            }
            for (int i = 0; i < 28; i++)
            {
                float angle = i * 2.4f + t * .009f;
                Vector2 orbit = i % 2 == 0
                    ? new Vector2(MathF.Cos(angle) * (105 + i * 3), -Math.Abs(MathF.Sin(angle)) * 110)
                    : new Vector2(MathF.Cos(angle) * 96, -height * (i / 28f));
                Vector2 point = contact + orbit;
                float pulse = .5f + .5f * MathF.Sin(t * .13f + i);
                AbsoluteArt.Draw(i % 3 == 0 ? "Particles/Star" : AbsoluteArt.Eyes[(int)(5 * pulse)],
                    point, i % 3 == 0 ? new Vector2(25) : new Vector2(37, 24), 0, AbsoluteArt.Ivory, impact);
            }
            AbsoluteArt.Glow(contact, new Vector2(224, 56) * flare, 0, impact, tint: AbsoluteArt.Ivory);
            AbsoluteArt.Glow(contact, new Vector2(96, 24) * flare, 0, impact, tint: Color.White);
            AbsoluteArt.Draw("Throne/Effects/CrossFlash",crown,new(285,78),0,Color.White,
                beam*(1-AbsoluteArt.Ramp(t,112,125)));
        }
        for (int i=0;i<3;i++)
        {
            float wave=(t-108-i*9)/38;
            if (wave<=0 || wave>=1) continue;
            AbsoluteArt.Draw("Throne/Effects/GroundRing",floor,new(35+viewWidth*1.65f*wave,6+86*wave),0,
                AbsoluteArt.Ivory,1-wave);
        }
        if (t>=150)
            for(int i=0;i<20;i++)
            {
                float fall = (t-150)/88f;
                Vector2 at = crown + new Vector2(MathF.Sin(i*4.12f)*166 + 12*MathF.Sin(i+fall*5),
                    i%5*19 + fall*(130+i%4*23));
                AbsoluteArt.Draw(AbsoluteArt.Feathers[i%3],at,new(13,21),i+fall,AbsoluteArt.Ivory,
                    AbsoluteArt.Ramp(t,150,160)*(1-AbsoluteArt.Ramp(t,207,240)));
            }
        return false;
    }
}
