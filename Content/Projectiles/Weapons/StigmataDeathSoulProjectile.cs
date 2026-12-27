#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Душа погибшего связанного врага: срывается по цепям Stigmata к остальным связанным целям
/// и при попадании наносит 25% от максимального ХП погибшего!
/// </summary>
public sealed class StigmataDeathSoulProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _curveSign;

    private int TargetNpcIndex => (int)MathF.Round(Projectile.ai[0]);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 72;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (_age == 0)
            _curveSign = (Projectile.identity % 2 == 0) ? 1f : -1f;
        _age++;

        int idx = TargetNpcIndex;
        if (idx < 0 || idx >= Main.maxNPCs)
        {
            Projectile.Kill();
            return;
        }

        NPC target = Main.npc[idx];
        if (!target.active || target.life <= 0 || target.dontTakeDamage)
        {
            Projectile.Kill();
            return;
        }

        Vector2 toTarget = target.Center - Projectile.Center;
        float dist = toTarget.Length();
        if (dist <= 30f || _age >= 52)
        {
            ImpactSoul(target);
            Projectile.Kill();
            return;
        }

        Vector2 dir = toTarget / dist;
        Vector2 perp = new(-dir.Y, dir.X);
        float arcWave = MathF.Sin(Math.Clamp(_age / 24f, 0f, 1f) * MathHelper.Pi) * 0.42f * _curveSign;
        Vector2 desiredVel = (dir + perp * arcWave).SafeNormalize(dir) * MathHelper.Lerp(16f, 34f, Math.Clamp(_age / 18f, 0f, 1f));
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVel, 0.28f);
        Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.15f, 0.22f, 0.36f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.StigmataBloodParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                    -Projectile.velocity * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.75f, 1.30f),
                    lifetimeOverride: 12
                );
            }
        }
    }

    private void ImpactSoul(NPC target)
    {
        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active)
            {
                int hitDir = target.Center.X >= Projectile.Center.X ? 1 : -1;
                owner.ApplyDamageToNPC(target, Math.Max(1, Projectile.damage), 4f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.25f, Volume = 0.85f }, target.Center);
            EffectDrawing.SpawnStigmataSoulImpact(target.Center, Projectile.rotation);
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 14, 9f, 28f,
                new Color(235, 20, 54), new Color(255, 246, 232), 0.89f, 9, 18, 1.15f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.StigmataBloodParticle, target.Center, 10, 3f, 12f, 0.9f, 1.6f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawStigmataDeathSoul(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
