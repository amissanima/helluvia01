#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Сверхбыстрая стрела плотной струи из 2.5D параллакс-портала Tenebris Harpoon (extraUpdates = 2).
/// Даже если портал остался далеко за экраном и за стенами — стрелы без задержки пролетают в боевую зону к курсору!
/// </summary>
public sealed class TenebrisRainArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private float _seed;
    private int _age;

    private Vector2 CursorAimWorld => new(Projectile.ai[0], Projectile.ai[1]);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 8;
    }

    public override void AI()
    {
        if (_seed == 0f)
            _seed = Projectile.identity * 13.7f + 1.1f;

        _age++;

        if (Projectile.velocity.LengthSquared() > 1f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        // Коллизия с блоками включается только после вылета из портала И приближения к зоне курсора,
        // чтобы струя из далёкого заэкранного портала никогда не застревала в случайной скале на полпути!
        if (!Projectile.tileCollide && _age >= 18)
        {
            if (Vector2.DistanceSquared(Projectile.Center, CursorAimWorld) <= 360f * 360f
                && !Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height))
            {
                Projectile.tileCollide = true;
            }
        }

        if (!Main.dedServ && Main.rand.NextBool(4))
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.18f, 0.52f, 0.96f));
            ParticleSystem.Spawn(
                EffectDrawing.TenebrisDarkNeedleParticle,
                Projectile.Center + Main.rand.NextVector2Circular(4f, 4f),
                -Projectile.velocity * 0.14f,
                scaleMult: Main.rand.NextFloat(0.6f, 1.0f),
                lifetimeOverride: 8
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            ParticleSystem.SpawnBurst(EffectDrawing.TenebrisDarkNeedleParticle, target.Center, 5, 4f, 12f, 0.75f, 1.25f);
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 6, 8f, 20f,
                new Color(14, 42, 118), new Color(165, 232, 255), 0.89f, 6, 12, 0.80f
            );
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
            ParticleSystem.SpawnBurst(EffectDrawing.TenebrisVoidWispParticle, Projectile.Center, 4, 2f, 6f, 0.65f, 1.1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawTenebrisRainArrow(Main.spriteBatch, Projectile.Center, Projectile.rotation, isSignalUpward: false, _seed);
        return false;
    }
}
