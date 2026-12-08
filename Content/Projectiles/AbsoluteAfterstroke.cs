using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class AbsoluteAfterstroke : ModProjectile
{
    public override string Texture => AbsoluteArt.Root + "Particles/Star";
    private bool Pillar => Projectile.ai[0] == 2;
    private int Age => 42 - Projectile.timeLeft;
    private float Aim => Projectile.ai[1];
    private Vector2 floor;
    private float Light => AbsoluteArt.Ramp(Age, 0, 5) * (1 - AbsoluteArt.Ramp(Age, 28, 38));
    private float RayLength => 550 * AbsoluteArt.Ramp(Age, 3, 8);
    private Vector2 Ray(int index) => (Aim + index * .22f).ToRotationVector2();
    private float PillarHeight => 740f + 2f * Math.Max(0f, floor.Y - Projectile.Center.Y);
    private Vector2 Top => floor - Vector2.UnitY * PillarHeight;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.timeLeft = 42;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => Age >= 4 && Age <= 33 ? null : false;
    public override bool? Colliding(Rectangle box, Rectangle target)
    {
        float hit = 0;
        if (Pillar)
            return Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), Top, floor, 29, ref hit);
        if (Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(),
            Projectile.Center - Ray(0) * 62, Projectile.Center + Ray(0) * 62, 18, ref hit)) return true;
        for (int i = -1; i <= 1; i++)
            if (Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), Projectile.Center,
                Projectile.Center + Ray(i) * RayLength, 8, ref hit)) return true;
        return false;
    }

    public override bool ShouldUpdatePosition() => false;

    private Vector2 FindFloor()
    {
        float x = Projectile.Center.X;
        int column = Math.Clamp((int)(x / 16), 1, Main.maxTilesX - 2);
        int start = Math.Clamp((int)(Projectile.Center.Y / 16), 1, Main.maxTilesY - 2);
        while (start > 1 && WorldGen.SolidTile(column, start) && WorldGen.SolidTile(column, start - 1))
            start--;
        for (int row = start; row < Main.maxTilesY - 1; row++)
        {
            Tile tile = Main.tile[column, row];
            if (!tile.HasUnactuatedTile || !(Main.tileSolidTop[tile.TileType]
                ? tile.TileFrameY == 0 : Main.tileSolid[tile.TileType])) continue;
            float localX = x - column * 16;
            float surface = tile.IsHalfBlock ? 8 : (int)tile.Slope switch { 1 => localX, 2 => 16 - localX, _ => 0 };
            return new Vector2(x, row * 16 + surface);
        }
        return new Vector2(x, (Main.maxTilesY - 1) * 16);
    }

    public override void AI()
    {
        Projectile.hide = !Pillar;
        if (Pillar)
        {
            Projectile.Center += Ray(0) * Math.Min(22, 1 + .72f * Age);
            if (!WorldGen.InWorld((int)(Projectile.Center.X / 16), (int)(Projectile.Center.Y / 16), 2))
            {
                Projectile.Kill();
                return;
            }
            floor = FindFloor();
        }
        if (Main.dedServ) return;
        if (Age == 3) SoundEngine.PlaySound(Pillar ? SoundID.Item122 : SoundID.Shatter, Projectile.Center);
        Lighting.AddLight(Projectile.Center, new Vector3(.85f, .58f, .25f) * Light);
        if (!Pillar && Age == 37)
            for (int i = -1; i <= 1; i++)
                for (int j = 0; j < 2; j++)
                    BladeParticles.FallingPetal(Projectile.Center + Ray(i) * RayLength * Main.rand.NextFloat(.15f + j * .4f, .48f + j * .4f));
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        if (!Pillar) overPlayers.Add(index);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 at = Projectile.Center;
        if (Pillar)
        {
            float height = floor.Y - Top.Y;
            if (height <= 0) return false;
            Vector2 mid = Top + Vector2.UnitY * (height * .5f);
            AbsoluteArt.Glow(mid, new(113, height), 0, .69f * Light);
            AbsoluteArt.Laser(floor, -Vector2.UnitY, height, Light, width: 3f);
            AbsoluteArt.Glow(floor, new(108, 25), 0, .85f * Light);
            AbsoluteArt.Lightning(floor, -Vector2.UnitY, height, 41, Age * .38f, Light);
        }
        else
        {
            float open = AbsoluteArt.Ramp(Age, 1, 8);
            Vector2 size = new Vector2(48 + 177 * open, 5 + 145 * open) * 1.16f;
            float tilt = MathF.Atan2(size.Y, size.X) + .07f;
            AbsoluteArt.Glow(at, size * 1.25f, Aim, Light * .68f);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 ray = Ray(i);
                Vector2 mid = at + ray * RayLength * .5f;
                float angle = ray.ToRotation();
                AbsoluteArt.Glow(mid, new(RayLength * 1.08f, 34), angle, .8f * Light);
                AbsoluteArt.Laser(at, ray, RayLength, Light);
                AbsoluteArt.Lightning(at, ray, RayLength, 10, Age * .42f + i * 2, Light);
            }
            Vector2 across = (Aim + MathHelper.PiOver2).ToRotationVector2();
            for (int side = -1; side <= 1; side += 2)
                AbsoluteArt.Laser(at, across * side, 37 * open, Light, width: .43f);
            AbsoluteArt.Draw("Combo/02_Rift/Rift_Open", at, size, Aim + tilt, AbsoluteArt.Ivory, .86f * Light);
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
