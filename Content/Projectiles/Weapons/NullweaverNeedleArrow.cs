#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// ЛКМ-стрела лука Nullweaver:
/// - Быстрая тёмная игла-стрела (extraUpdates = 1);
/// - Если ai[0] > 0.5f — это каждый 10-й выстрел: при попадании взрывает цель 100% КРИТОМ (155px);
/// - При попадании в активный ПКМ-портал владельца поглощается и запускает рефракцию по всем врагам на экране!
/// </summary>
public sealed class NullweaverNeedleArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private bool _exploded;

    private bool IsCrit10 => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, IsCrit10 ? new Vector3(1.1f, 0.16f, 0.36f) : new Vector3(0.65f, 0.18f, 0.95f));
            if (IsCrit10 && Main.rand.NextBool(3))
            {
                ParticleSystem.Spawn(
                    EffectDrawing.NullweaverVoidNeedleParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                    -Projectile.velocity * 0.12f,
                    scaleMult: Main.rand.NextFloat(0.55f, 0.95f),
                    lifetimeOverride: 10
                );
            }
        }

        // Проверяем попадание ЛКМ-стрелы в активный ПКМ-портал владельца -> поглощение и рефракция!
        if (Projectile.owner == Main.myPlayer)
        {
            int portalType = ModContent.ProjectileType<NullweaverPortalProjectile>();
            float absorbR = Profile?.Nullweaver?.PortalAbsorbRadiusPx ?? 74f;
            float absorbRSq = absorbR * absorbR;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.owner != Projectile.owner || p.type != portalType)
                    continue;
                if (Vector2.DistanceSquared(Projectile.Center, p.Center) <= absorbRSq
                    && p.ModProjectile is NullweaverPortalProjectile portal)
                {
                    portal.AbsorbArrowAndRefract(IsCrit10, Projectile.damage, Projectile.knockBack);
                    _exploded = true; // Не взрываем локально на портале — крит-эффект уходит в рефрактированные стрелы!
                    Projectile.Kill();
                    return;
                }
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsCrit10)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsCrit10)
            DetonateCrit10(target.Center, target.whoAmI);
        else if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 5, 7f, 18f,
                new Color(168, 42, 245), new Color(242, 206, 255), 0.88f, 6, 12, 0.72f,
                coneAngle: Projectile.rotation + MathHelper.Pi, coneSpread: 1.0f
            );
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (IsCrit10)
            DetonateCrit10(Projectile.Center, -1);
        return true;
    }

    internal static void DetonateCrit10At(Player owner, Vector2 epicenter, float angle, int baseDamage, float knockback, int directHitNpc, BowWeaponProfile? prof)
    {
        NullweaverProfile cfg = prof?.Nullweaver ?? new NullweaverProfile();
        float radius = cfg.CritExplosionRadiusPx;
        float radiusSq = radius * radius;

        if (owner.whoAmI == Main.myPlayer && owner.active)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(baseDamage * cfg.CritExplosionDamageMult));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc)
                    continue;

                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > radiusSq)
                    continue;

                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg, knockback * 1.3f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.05f, Volume = 0.88f }, epicenter);
        SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.15f, Volume = 0.82f }, epicenter);

        EffectDrawing.SpawnNullweaverCritExplosion(epicenter, angle, radius);
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenter, 20, 12f, 38f,
            new Color(245, 24, 68), new Color(255, 224, 244), 0.90f, 10, 20, 1.35f
        );
        ParticleSystem.SpawnBurst(EffectDrawing.NullweaverVoidNeedleParticle, epicenter, 12, 3f, 14f, 0.9f, 1.65f);

        if (owner.whoAmI == Main.myPlayer && owner.active)
        {
            float sScale = prof?.ScreenEffectScale ?? 1f;
            WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, -0.22f, 0.62f, 0.18f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, angle.ToRotationVector2(), 5.8f, 10f, 8, 1100f, "NullweaverCrit10", owner.HeldItem, sScale);
        }
    }

    private void DetonateCrit10(Vector2 epicenter, int directHitNpc)
    {
        if (_exploded)
            return;
        _exploded = true;

        DetonateCrit10At(Main.player[Projectile.owner], epicenter, Projectile.rotation, Projectile.damage, Projectile.knockBack, directHitNpc, Profile);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawNullweaverNeedleArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsCrit10,
            isRefracted: false,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Рефрактированная игла-стрела, вылетающая из мини-портала рядом с врагом на экране:
/// строго залочена на целевого NPC, игнорирует блоки и гарантированно попадает без промаха!
/// </summary>
public sealed class NullweaverRefractedNeedle : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private bool _hitDone;

    private int TargetNpcIndex => (int)MathF.Round(Projectile.ai[0]);
    private bool IsCrit10 => Projectile.ai[1] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        _age++;
        int idx = TargetNpcIndex;
        if (idx < 0 || idx >= Main.maxNPCs)
        {
            Projectile.Kill();
            return;
        }

        NPC target = Main.npc[idx];
        if (!target.active || target.friendly || target.dontTakeDamage || target.life <= 0)
        {
            Projectile.Kill();
            return;
        }

        Vector2 toTarget = target.Center - Projectile.Center;
        float dist = toTarget.Length();
        float speed = MathHelper.Lerp(18f, 34f, Math.Clamp(_age / 14f, 0f, 1f));

        if (dist <= speed + 16f || _age >= 55)
        {
            StrikeTargetGuaranteed(target);
            Projectile.Kill();
            return;
        }

        Vector2 desiredVel = (toTarget / dist) * speed;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVel, 0.36f);
        Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, IsCrit10 ? new Vector3(1.0f, 0.16f, 0.36f) : new Vector3(0.75f, 0.20f, 1.0f));
    }

    private void StrikeTargetGuaranteed(NPC target)
    {
        if (_hitDone)
            return;
        _hitDone = true;

        Player owner = Main.player[Projectile.owner];
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
            bool crit = IsCrit10 || Main.rand.Next(100) < critChance;
            int hitDir = target.Center.X >= Projectile.Center.X ? 1 : -1;
            owner.ApplyDamageToNPC(target, Math.Max(1, Projectile.damage), Projectile.knockBack * 0.7f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
        }

        // Стрелы из портала НЕ прокают индивидуальный взрыв каждая своя — только чистый удар и искры!
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 6, 8f, 20f,
                new Color(196, 56, 255), new Color(255, 224, 248), 0.88f, 6, 12, 0.78f,
                coneAngle: Projectile.rotation, coneSpread: 0.85f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawNullweaverNeedleArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsCrit10,
            isRefracted: true,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
