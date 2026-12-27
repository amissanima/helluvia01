#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ПКМ-снаряд Tartarus Pyre (после заряда двойной пентаграммы):
/// Моментальный пламя-лазер, ПРОШИВАЮЩИЙ НАСКВОЗЬ ВСЕХ ВРАГОВ И СТЕНЫ,
/// вешая инфернальную метку на КАЖДОГО поражённого врага!
/// </summary>
public sealed class TartarusFlameLaser : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int DurationTicks = 20;
    private int _age;
    private float _seed;
    private Vector2 _startWorld;
    private Vector2 _endWorld;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = DurationTicks;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 23.3f + 4.1f;
            ExecuteInstantLaser();
        }
        _age++;
    }

    private void ExecuteInstantLaser()
    {
        BowWeaponProfile? prof = Profile;
        TartarusPyreProfile cfg = prof?.TartarusPyre ?? new TartarusPyreProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float angle = dir.ToRotation();

        // Прошивает НАСКВОЗЬ все стены и всех врагов на полную дистанцию!
        _startWorld = Projectile.Center;
        _endWorld = _startWorld + dir * cfg.LaserRangePx;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            int laserDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.LaserDamageMultiplier));
            int hitDir = dir.X >= 0f ? 1 : -1;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                float col = 0f;
                if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), _startWorld, _endWorld, cfg.LaserHitWidthPx, ref col))
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                owner.ApplyDamageToNPC(npc, laserDmg, Projectile.knockBack * 1.4f, hitDir, crit, DamageClass.Ranged);

                // Вешаем метку на КАЖДОГО прошитого врага!
                if (npc.TryGetGlobalNPC(out TartarusPyreMarkGlobalNPC mark))
                    mark.ApplyMark(Projectile.owner, cfg.MarkDurationTicks, clearOtherMarks: false);

                if (!Main.dedServ)
                {
                    ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, npc.Center, 12, 3f, 14f, 1.0f, 1.85f);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        npc.Center, 16, 12f, 34f,
                        new Color(6, 0, 5), new Color(245, 24, 52), 0.90f, 9, 18, 1.35f,
                        coneAngle: angle, coneSpread: 0.85f
                    );
                }
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.32f, Volume = 0.95f }, _startWorld);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.18f, Volume = 0.82f }, _startWorld);

            EffectDrawing.SpawnParallaxNeedleWave(
                _startWorld, 22, 12f, 38f,
                new Color(6, 0, 5), new Color(245, 24, 52), 0.90f, 9, 18, 1.45f,
                coneAngle: angle + MathHelper.Pi, coneSpread: 0.90f
            );

            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = prof?.ScreenEffectScale ?? 1f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, _startWorld, -0.30f, 0.72f, 0.17f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, _startWorld, 0.56f, angle, 0.11f, 0.22f, 0.20f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, _startWorld, -dir, 8.2f, 11f, 10, 1100f, "TartarusFlameLaser", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float p = Math.Clamp(_age / (float)DurationTicks, 0f, 1f);
        EffectDrawing.DrawTartarusFlameLaser(
            Main.spriteBatch,
            _startWorld,
            _endWorld,
            p,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
