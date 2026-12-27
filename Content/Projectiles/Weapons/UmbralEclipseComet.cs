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
/// ЛКМ-снаряд Umbral Eclipse:
/// Тёмная 3D-комета с дистанционным скейлом урона (+20% в упор <= 120px -> -15% на максимальной дистанции >= 720px)!
/// </summary>
public sealed class UmbralEclipseComet : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 18;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _seed;
    private int _ricochetsDone;
    private int _lastHitNpcIndex = -1;
    private int _ricochetSideKickTicks;
    private int _ricochetReturnDelayTicks;
    private bool _finalDetonated;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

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
        Projectile.penetrate = 2;
        Projectile.timeLeft = 185;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    private float EvaluateOwnerDistanceMult(NPC target, UmbralEclipseProfile cfg)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return 1f;
        Vector2 closest = Vector2.Clamp(owner.Center, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());
        float dist = Vector2.Distance(owner.Center, closest);
        return cfg.EvaluateDistanceDamageMult(dist, cfg.CometCloseDistPx, cfg.CometMaxDistPx);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        UmbralEclipseProfile cfg = Profile?.UmbralEclipse ?? new UmbralEclipseProfile();
        modifiers.FinalDamage *= EvaluateOwnerDistanceMult(target, cfg);
    }

    public override void AI()
    {
        UmbralEclipseProfile cfg = Profile?.UmbralEclipse ?? new UmbralEclipseProfile();

        if (_age == 0)
        {
            _seed = Projectile.identity * 21.7f + 3.3f;
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Projectile.velocity = dir * cfg.CometInitialSpeed;
            Projectile.rotation = dir.ToRotation();
        }

        _age++;

        if (_ricochetSideKickTicks > 0)
            _ricochetSideKickTicks--;
        if (_ricochetReturnDelayTicks > 0)
            _ricochetReturnDelayTicks--;

        float curSpeed = Projectile.velocity.Length();
        float nextSpeed = MathF.Min(cfg.CometMaxSpeed, MathF.Max(cfg.CometInitialSpeed, curSpeed) * cfg.CometAccelRate);
        Vector2 moveDir = Projectile.velocity.SafeNormalize(Projectile.rotation.ToRotationVector2());

        if (_ricochetsDone > 0)
        {
            NPC? nextTarget = FindTarget(cfg.CometRicochetHomingRangePx, moveDir, requireForwardCone: false, excludeNpcIndex: _lastHitNpcIndex);
            if (nextTarget == null && _ricochetReturnDelayTicks <= 0)
                nextTarget = FindTarget(cfg.CometRicochetHomingRangePx, moveDir, requireForwardCone: false, excludeNpcIndex: -1);

            if (nextTarget != null)
            {
                Vector2 toTarget = nextTarget.Center - Projectile.Center;
                Vector2 desiredDir = toTarget.SafeNormalize(moveDir);
                float steer = _ricochetSideKickTicks > 0
                    ? 0.045f
                    : (toTarget.LengthSquared() < 180f * 180f ? 0.24f : cfg.CometRicochetHomingLerp);
                moveDir = Vector2.Lerp(moveDir, desiredDir, steer).SafeNormalize(moveDir);
            }
        }
        else if (_age >= 5)
        {
            NPC? target = FindTarget(cfg.CometHomingRangePx, moveDir, requireForwardCone: true, excludeNpcIndex: -1);
            if (target != null)
            {
                Vector2 desiredDir = (target.Center - Projectile.Center).SafeNormalize(moveDir);
                moveDir = Vector2.Lerp(moveDir, desiredDir, cfg.CometHomingLerp).SafeNormalize(moveDir);
            }
        }

        Projectile.velocity = moveDir * nextSpeed;
        Projectile.rotation = moveDir.ToRotation();

        PushTrail(Projectile.Center);

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.12f, 0.28f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.UmbralIndigoNeedleParticle : EffectDrawing.UmbralDarkWispParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                    -moveDir * Main.rand.NextFloat(2.5f, 7.5f) + Main.rand.NextVector2Circular(1.6f, 1.6f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: Main.rand.Next(12, 20)
                );
            }
        }
    }

    private NPC? FindTarget(float maxRange, Vector2 forwardDir, bool requireForwardCone, int excludeNpcIndex)
    {
        NPC? best = null;
        float bestScore = float.MaxValue;
        float maxSq = maxRange * maxRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeNpcIndex)
                continue;

            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            Vector2 toNpc = npc.Center - Projectile.Center;
            float dSq = toNpc.LengthSquared();
            if (dSq > maxSq || dSq < 4f)
                continue;

            float dist = MathF.Sqrt(dSq);
            float dot = Vector2.Dot(toNpc / dist, forwardDir);
            if (requireForwardCone && dot < -0.10f)
                continue;

            float score = requireForwardCone ? dist * (1.35f - 0.45f * dot) : dist;
            if (score < bestScore)
            {
                bestScore = score;
                best = npc;
            }
        }

        return best;
    }

    private void PushTrail(Vector2 pos)
    {
        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = pos;
        _trailCount = keep + 1;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        UmbralEclipseProfile cfg = Profile?.UmbralEclipse ?? new UmbralEclipseProfile();
        bool willRicochet = _ricochetsDone < cfg.CometMaxRicochets && Projectile.penetrate > 1;

        TriggerCometExplosion(target.whoAmI, isFinal: !willRicochet);

        if (willRicochet)
        {
            _ricochetsDone++;
            _lastHitNpcIndex = target.whoAmI;
            _ricochetSideKickTicks = 9;
            _ricochetReturnDelayTicks = 13;

            Vector2 inDir = Projectile.velocity.SafeNormalize(Projectile.rotation.ToRotationVector2());
            Vector2 perp = new(-inDir.Y, inDir.X);

            NPC? otherEnemy = FindTarget(cfg.CometRicochetHomingRangePx, inDir, requireForwardCone: false, excludeNpcIndex: target.whoAmI);
            float sideSign = otherEnemy != null
                ? (Vector2.Dot(otherEnemy.Center - Projectile.Center, perp) >= 0f ? 1f : -1f)
                : (Main.rand.NextBool() ? 1f : -1f);

            Vector2 bounceDir = (perp * sideSign * 0.92f - inDir * 0.34f).SafeNormalize(perp * sideSign);
            Projectile.velocity = bounceDir * MathF.Max(16f, cfg.CometMaxSpeed * 0.54f);
            Projectile.rotation = bounceDir.ToRotation();
            Projectile.timeLeft = Math.Max(Projectile.timeLeft, 115);
            Projectile.netUpdate = true;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item10 with { Pitch = 0.25f, Volume = 0.72f }, Projectile.Center);
        }
        else
        {
            _finalDetonated = true;
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!_finalDetonated)
        {
            _finalDetonated = true;
            TriggerCometExplosion(-1, isFinal: true);
        }
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (!_finalDetonated)
        {
            _finalDetonated = true;
            TriggerCometExplosion(-1, isFinal: true);
        }
    }

    private void TriggerCometExplosion(int directHitNpcIndex, bool isFinal)
    {
        BowWeaponProfile? prof = Profile;
        UmbralEclipseProfile cfg = prof?.UmbralEclipse ?? new UmbralEclipseProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 epicenter = Projectile.Center;
        float radius = cfg.CometBlastRadiusPx;
        float radiusSq = radius * radius;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            DamageClass occult = ModContent.GetInstance<OccultDamageClass>();
            int critChance = (int)owner.GetTotalCritChance(occult);
            float baseSplash = Projectile.damage * (isFinal ? 0.85f : 0.65f);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpcIndex)
                    continue;

                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > radiusSq)
                    continue;

                float distMult = EvaluateOwnerDistanceMult(npc, cfg);
                int splashDmg = Math.Max(1, (int)MathF.Round(baseSplash * distMult));
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, splashDmg, Projectile.knockBack * 0.8f, hitDir, crit, occult);
            }
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = isFinal ? -0.22f : 0.05f, Volume = isFinal ? 0.82f : 0.65f }, epicenter);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = isFinal ? 0.72f : 0.52f }, epicenter);

        EffectDrawing.SpawnUmbralCometExplosion(epicenter, Projectile.rotation, isFinal ? radius : radius * 0.88f);

        EffectDrawing.SpawnParallaxNeedleWave(
            epicenter,
            count: isFinal ? 26 : 16,
            minSpeed: 10f,
            maxSpeed: isFinal ? 34f : 26f,
            glowColor: new Color(5, 0, 8),
            coreColor: new Color(235, 20, 50),
            drag: 0.90f,
            minLife: 10,
            maxLife: 20,
            lengthScale: isFinal ? 1.35f : 1.05f
        );

        ParticleSystem.SpawnBurst(EffectDrawing.UmbralDarkWispParticle, epicenter, isFinal ? 18 : 11, 3f, 12f, 1.05f, 1.85f);
        ParticleSystem.SpawnBurst(EffectDrawing.UmbralIndigoNeedleParticle, epicenter, isFinal ? 14 : 8, 5f, 16f, 0.95f, 1.6f);

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            float sScale = prof?.ScreenEffectScale ?? 1f;
            WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, isFinal ? -0.22f : -0.14f, 0.48f, 0.19f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, Projectile.rotation.ToRotationVector2(), isFinal ? 4.5f : 2.8f, 11f, 8, 950f, "UmbralCometBlast", owner.HeldItem, sScale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        UmbralEclipseProfile cfg = Profile?.UmbralEclipse ?? new UmbralEclipseProfile();
        float speedRatio = Math.Clamp((Projectile.velocity.Length() - cfg.CometInitialSpeed) / MathF.Max(1f, cfg.CometMaxSpeed - cfg.CometInitialSpeed), 0f, 1f);

        EffectDrawing.DrawUmbral3DComet(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            speedRatio,
            _seed,
            _age,
            Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
