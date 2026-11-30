using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class AbsoluteAfterstroke : ModProjectile
{
    public override string Texture => AbsoluteArt.Root + "Particles/Star";
    private bool Echo => Projectile.ai[0] == 2;
    private int Age => 42 - Projectile.timeLeft;
    private float Aim => Projectile.ai[1];
    private float Angle(int tick) => Aim + ModContent.GetInstance<Absolute>().Profile.Combo[2].AngleAt(
        Math.Clamp((tick - 7) / 31f, 0f, 1f)) * Projectile.ai[2];

        

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.timeLeft = 42;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool? CanDamage() => (Echo ? Age >= 18 && Age <= 29 : Age >= 15 && Age <= 20) ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = 0; i <= 4; i++)
        {
            float a = Echo ? MathHelper.Lerp(Angle(Age-1), Angle(Age), i / 4f) : Aim - .55f + i * .275f;
            Vector2 ray = a.ToRotationVector2();
            float hit = 0;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center - ray * (Echo ? 0 : 45), Projectile.Center + ray * (Echo ? 238 : 94),
                Echo ? 36 : 14, ref hit)) return true;
        }
        return false;
    }

    public override void AI()
    {
        Projectile.hide = Echo;
        if (Age == 15)
        {
            if (!Main.dedServ) SoundEngine.PlaySound(Echo ? SoundID.Item122 : SoundID.Shatter, Projectile.Center);
            if (!Echo && Projectile.owner == Main.myPlayer)
                for (int i = -2; i <= 2; i++)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                        (Aim + i * .23f).ToRotationVector2() * 9f, ModContent.ProjectileType<AbsoluteShard>(),
                        Projectile.damage / 3, 1, Projectile.owner);
        }
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        if (Echo) behindNPCs.Add(index);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        
        var at = Projectile.Center;
        float fade = 1 - AbsoluteArt.Ramp(Age,26,42);
        if (Echo)
        {
            float reveal = AbsoluteArt.Ramp(Age, 0, 18);
            Player owner = Main.player[Projectile.owner];
            Vector2 center = owner.MountedCenter + new Vector2(-8 * owner.direction, -(10 + 4 * reveal) * owner.gravDir);
            AbsoluteArt.Draw("Seraph/Presence_Faint", center, new(82,56),0,Color.White,
                AbsoluteArt.Ramp(Age,0,5)*(1-reveal));
            AbsoluteArt.Draw("Combo/03_Revelation/Revelation_Full", center, new Vector2(92,60)*(.88f+.12f*reveal),
                .08f * MathF.Sin(Angle(Age)), new Color(224, 206, 222), .55f*reveal*fade);
        }
        else
        {
            
            float cut = AbsoluteArt.Ramp(Age, 0, 9);
            float opening = AbsoluteArt.Ramp(Age, 7, 21);
            Vector2 size = new(28 + 112 * cut + 50 * opening, 4 + 6 * cut + 114 * opening);

            // Наклоняем разлом вдоль восходящего разреза второго удара
            float slashAngle = Aim - 0.35f * Projectile.ai[2];
            float tilt = MathF.Atan2(size.Y, size.X) + .07f;
            AbsoluteArt.Draw("Combo/02_Rift/Rift_Open", at, size, slashAngle + tilt,
                Color.Lerp(AbsoluteArt.Ivory, Color.White, opening), AbsoluteArt.Ramp(Age, 0, 5) * fade);

            float burst = AbsoluteArt.Ramp(Age, 13, 20);
            for (int i = -2; i <= 2; i++)
            {
                float angle = Aim + i * .275f;
                float length = 106 * burst;
                AbsoluteArt.Draw("Particles/SpearA", at + angle.ToRotationVector2() * (length * .5f),
                    new(14 * burst, length), angle + MathHelper.PiOver2, AbsoluteArt.Ivory, burst * (1 - AbsoluteArt.Ramp(Age, 20, 27)));
            }
        }
        return false;
    }
}

public sealed class AbsoluteShard : ModProjectile
{
    public override string Texture => AbsoluteArt.Root + "Particles/ShardA";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.timeLeft = 51;
        Projectile.penetrate = 1;
    }
    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        if (Projectile.ai[0] == 1) Projectile.velocity.Y += .12f;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        AbsoluteArt.Draw(Projectile.ai[0] == 1 ? "Particles/FeatherB" : "Particles/ShardA",
            Projectile.Center, new(13,22), Projectile.rotation, Color.White, Math.Min(1f,Projectile.timeLeft/10f));
        return false;
    }
}
