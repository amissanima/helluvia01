using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class AbsoluteDeathBurst : ModProjectile
{
    public override string Texture => AbsoluteArt.Root + "Particles/Star";
    private const int Rays = 8;
    private int Age => 18 - Projectile.timeLeft;
    private float Reach => 112 * AbsoluteArt.Ramp(Age, 0, 5);
    private Vector2 Direction(int i) => (Projectile.ai[0] + i * MathHelper.TwoPi / Rays).ToRotationVector2();

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 18;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => Age >= 1 && Age <= 9 ? null : false;
    public override bool? Colliding(Rectangle box, Rectangle target)
    {
        float hit = 0;
        for (int i = 0; i < Rays; i++)
            if (Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), Projectile.Center,
                Projectile.Center + Direction(i) * Reach, 10, ref hit)) return true;
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = 1 - AbsoluteArt.Ramp(Age, 5, 18);
        AbsoluteArt.Glow(Projectile.Center, new Vector2(85), 0, fade);
        for (int i = 0; i < Rays; i++)
            AbsoluteArt.Laser(Projectile.Center, Direction(i), Reach, fade);
        return false;
    }
}
