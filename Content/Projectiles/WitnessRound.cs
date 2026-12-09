using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.Audio;
using Terraria.ID;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Projectiles;

public sealed class WitnessHoldout : ModProjectile
{

    private const int Lifetime = 120;
    private int ShotAge => Lifetime - Projectile.timeLeft - (int)Projectile.ai[1];
    public override string Texture => WitnessArt.Root + "weapon/revolver";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.timeLeft = Lifetime;
        Projectile.tileCollide = false;
    }
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        var p = Main.player[Projectile.owner];
        int age = ShotAge;
        if (p.dead || !p.active || p.HeldItem.ModItem is not TheLastWitness || age >= Math.Max(p.itemAnimationMax, Projectile.ai[0]))
        {
            Projectile.Kill();
            return;
        }
        p.heldProj = Projectile.whoAmI;
        p.ChangeDir(Projectile.velocity.X < 0 ? -1 : 1);
        Projectile.Center = WitnessRevolverArt.Hand(p,Projectile.velocity,true)
            - Projectile.velocity * (age < 0 ? 0 : 3*MathF.Exp(-age/4f));
        if (age == 0 && Projectile.ai[2] == 0) SoundEngine.PlaySound(SoundID.Item40,Projectile.Center);
        if (Projectile.ai[0] > 0 && (age == 35 || age == 72))
            SoundEngine.PlaySound(SoundID.Unlock with { Volume = .45f, Pitch = age == 35 ? .25f : -.15f },Projectile.Center);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        int age = ShotAge;
        bool reload = (age >= 14 || Projectile.ai[2] == 1) && Projectile.ai[0] > 0;
        int frame = reload ? Math.Clamp((age-14)/10,0,6) : Math.Clamp(age/2,0,6);
        Texture2D tex = WitnessArt.Get(reload ? WitnessArt.Frame("weapon/reload/reload_", frame+1) : WitnessArt.Frame("weapon/fire/fire_", frame+1));
        Vector2 pos = Projectile.Center - Main.screenPosition;
        var player = Main.player[Projectile.owner];
        bool flip = Projectile.velocity.X < 0 ^ player.gravDir < 0;
        float rot = Projectile.velocity.ToRotation();
        Vector2 grip = reload ? WitnessRevolverArt.ReloadGrip[frame] : WitnessRevolverArt.FireGrip[frame];
        Vector2 muzzle = WitnessRevolverArt.FireMuzzle[frame];
        float barrelAngle = reload ? 0 : (muzzle-new Vector2(85,80)).ToRotation();
        float intensity = player.GetModPlayer<WitnessPlayer>().Visual;
        WitnessRevolverArt.Draw(tex,grip,pos,rot,flip,lightColor,intensity,
            age >= 0 && age < 6 ? intensity*(1-age/6f) : 0,barrelAngle);
        Vector2 Offset(Vector2 d) => WitnessRevolverArt.Offset(d,rot,flip);
        if (age >= 0 && age < 9 && Projectile.ai[2] == 0)
        {
            int f = age*6/9;
            bool animated = Projectile.identity % 3 != 0;
            Texture2D flash = WitnessArt.Get(animated ? WitnessArt.Frame("combat/muzzle_alt/flash_", f+1) :
                WitnessArt.Frame("combat/muzzle/flash_", 1+Projectile.identity%4));
            Vector2 pivot = animated ? WitnessRevolverArt.FlashOrigin[f] : new Vector2(3,flash.Height*.5f);
            if (flip) pivot.Y = flash.Height-pivot.Y;
            Main.spriteBatch.Draw(flash,pos+Offset((muzzle-grip)*WitnessRevolverArt.Scale),null,
                Color.White*(animated ? 1 : 1-age/9f),rot+(flip ? -barrelAngle : barrelAngle),pivot,.29f,
                flip ? SpriteEffects.FlipVertically : SpriteEffects.None,0);
        }
        if (reload)
        {
            for (int i=0;i<6;i++)
            {
                int t = age-35-i;
                if (t >= 0 && t < 19)
                    WitnessArt.Draw(WitnessArt.Frame("weapon/ammo/casing_", 1+i%5),pos+Offset(new Vector2(8-t*(1+i*.09f),-3-t*.65f+t*t*.075f)),
                        new(6,6),Color.White*(1-t/20f),rot+t*(.1f+i*.012f));
                int insert = age-47-i*2;
                if (insert >= 0 && insert < 8)
                    WitnessArt.Draw(WitnessArt.Frame("weapon/ammo/cartridge_", i+1),pos+Offset(new Vector2(7+insert*.7f,15-insert*1.55f)),
                        WitnessArt.Get(WitnessArt.Frame("weapon/ammo/cartridge_", i+1)).Size()*.12f,Color.White,rot);
            }
        }
        return false;
    }
}

public sealed class WitnessRound : ModProjectile
{
    public override string Texture => WitnessArt.Root + "combat/trails/trail_01";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 6;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.extraUpdates = TheLastWitness.Settings.RoundUpdates;
        Projectile.timeLeft = TheLastWitness.Settings.RoundLifetime;
    }
    private Vector2 start;
    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0) start = Projectile.Center;
        if (Projectile.owner == Main.myPlayer && Projectile.ai[1] > 0 &&
            Vector2.DistanceSquared(start, Projectile.Center) >= Projectile.ai[1] * Projectile.ai[1])
            Projectile.Kill();
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 delta = Projectile.Center - start;
        float length = Math.Min(32, delta.Length());
        string trail = WitnessArt.Frame("combat/trails/trail_", 1+Projectile.identity%5);
        WitnessArt.Draw(trail, Projectile.Center - Main.screenPosition -
            Projectile.velocity.SafeNormalize(Vector2.UnitX) * length / 2, new(length,5), Color.White, delta.ToRotation());
        return false;
    }
    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        var state = Main.LocalPlayer.GetModPlayer<WitnessPlayer>();
        if (Projectile.ai[2] == 1 && !state.IsInPaintedWorld)
        {
            state.Rift?.BeginClosing();
            int riftIndex = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<WitnessRift>(), TheLastWitness.Settings.RiftDamagePerTick,
                Projectile.knockBack, Projectile.owner, ai2: state.NextSceneSeed());
            if (riftIndex >= 0 && riftIndex < Main.maxProjectiles) state.RiftIndex = riftIndex;
        }
        Vector2 delta = Projectile.Center - start;
        Main.LocalPlayer.GetModPlayer<WitnessPlayer>().OpenTear(start, Projectile.Center, false);
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<WitnessImpact>(), 0, 0, Projectile.owner,
            Projectile.velocity.ToRotation(), Math.Min(delta.Length(), 28), Projectile.ai[0]);
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner != Main.myPlayer) return;
        var state = Main.LocalPlayer.GetModPlayer<WitnessPlayer>();
        if (state.Visual == 0 && state.Distortion == 0) state.Scar = target.Center;
        state.ScarAge = 0;
        state.Distortion = Math.Min(1, state.Distortion + TheLastWitness.Settings.HitDistortion);

    }
}
public sealed class WitnessImpact : ModProjectile
{
    public override string Texture => WitnessArt.Root + "combat/impacts/impact_01";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 4;
        Projectile.timeLeft = 16;
        Projectile.tileCollide = false;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 point = Projectile.Center - Main.screenPosition;
        float fade = Projectile.timeLeft / 16f;
        float angle = Projectile.ai[0], length = Projectile.ai[1];
        Vector2 axis = angle.ToRotationVector2();
        for (int i=0;i<3;i++)
        {
            float alpha = Math.Clamp(fade*(1.4f+i*.19f)-i*.19f,0,1);
            string trail = WitnessArt.Frame("combat/trails/trail_", 1+(Projectile.identity+i)%5);
            WitnessArt.Draw(trail,point-axis*(length*(i+.5f)/3),new(length/3,3+i),Color.White*alpha,angle);
        }
        string impact = WitnessArt.Frame("combat/impacts/impact_", 1+Projectile.identity%7);
        string fragments = WitnessArt.Frame("combat/particles/fragments_", 1+Projectile.identity%3);
        WitnessArt.Draw(impact,point,new Vector2(38-18*fade),Color.White*fade,angle);
        WitnessArt.Draw(fragments,point,new Vector2(64-35*fade),Color.White*fade,angle);
        return false;
    }
}
