#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Быстрый баллистический снаряд лука Sightbreaker:
/// - На ЛКМ летит быстро, но по выраженной баллистической дуге;
/// - При пролёте сквозь боевую мишень:
///   1) Поглощает мишень (мишень работает ровно 1 выстрел);
///   2) Усиливается (1.55x урона) и рикошетит в ближайшую цель (СТРОГИЙ ПРИОРИТЕТ — БОССЫ!);
///   3) При попадании усиленной стрелы взрывается по области 150px, нанося 50% урона!
/// - На ПКМ (ai[1] > 0): летит без гравитации прямо в залоченную мишень, запуская усиленный рикошет и взрыв 150px!
/// </summary>
public sealed class SightbreakerArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _empowered;
    private bool _exploded;
    private int _lockedRicochetNpc = -1;

    private int RmbLockedTargetId => (int)MathF.Round(Projectile.ai[1]);
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.arrow = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        SightbreakerProfile cfg = Profile?.Sightbreaker ?? new SightbreakerProfile();
        Player owner = Main.player[Projectile.owner];

        if (!_empowered && RmbLockedTargetId > 0)
        {
            Projectile.tileCollide = false;
            if (owner.active && owner.TryGetModPlayer(out SightbreakerTargetPlayer stpLock)
                && stpLock.TryGetTargetPositionById(RmbLockedTargetId, out Vector2 targetPos))
            {
                Vector2 toT = targetPos - Projectile.Center;
                float dist = toT.Length();
                float spd = MathF.Max(26f, Projectile.velocity.Length());
                if (dist > 2f)
                    Projectile.velocity = (toT / dist) * spd;
            }
        }
        else if (_empowered && _lockedRicochetNpc >= 0 && _lockedRicochetNpc < Main.maxNPCs)
        {
            NPC target = Main.npc[_lockedRicochetNpc];
            if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
            {
                float spd = MathF.Max(28f, Projectile.velocity.Length());
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * spd;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.28f);
            }
        }
        else if (!_empowered)
        {
            Projectile.velocity.Y = MathF.Min(22f, Projectile.velocity.Y + cfg.BallisticGravity);
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, _empowered ? new Vector3(1.15f, 0.65f, 0.18f) : new Vector3(0.85f, 0.34f, 0.14f));

        if (!_empowered && Projectile.owner == Main.myPlayer && owner.active
            && owner.TryGetModPlayer(out SightbreakerTargetPlayer stp)
            && stp.TryConsumeTargetAt(Projectile.Center, cfg.TargetHitRadiusPx, RmbLockedTargetId, out Vector2 targetWorld))
        {
            TriggerTargetRicochet(targetWorld, cfg);
        }
    }

    private void TriggerTargetRicochet(Vector2 targetWorld, SightbreakerProfile cfg)
    {
        _empowered = true;
        Projectile.Center = targetWorld;
        Projectile.damage = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.EmpoweredDamageMult));
        Projectile.timeLeft = 140;
        Projectile.extraUpdates = 2;
        Projectile.tileCollide = false;

        NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(targetWorld, cfg.RicochetSearchRadiusPx);
        float newSpeed = MathF.Max(26f, Projectile.velocity.Length() * 1.18f);

        if (target != null)
        {
            _lockedRicochetNpc = target.whoAmI;
            Vector2 dir = (target.Center - targetWorld).SafeNormalize(Vector2.UnitX);
            Projectile.velocity = dir * newSpeed;
        }
        else
        {
            Projectile.tileCollide = true;
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * newSpeed;
        }

        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.25f, Volume = 0.82f }, targetWorld);
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = 0.50f, Volume = 0.72f }, targetWorld);
            EffectDrawing.SpawnSightbreakerTargetShatter(targetWorld, Projectile.rotation);
            EffectDrawing.SpawnParallaxNeedleWave(
                targetWorld, 12, 9f, 26f,
                new Color(255, 198, 72), Color.White, 0.89f, 7, 14, 1.0f
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_empowered)
            DetonateArea150(target.Center, target.whoAmI);
        else if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 5, 7f, 18f,
                new Color(242, 44, 34), new Color(255, 224, 152), 0.88f, 5, 11, 0.72f,
                coneAngle: Projectile.rotation + MathHelper.Pi, coneSpread: 1.0f
            );
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_empowered)
            DetonateArea150(Projectile.Center, -1);
        return true;
    }

    private void DetonateArea150(Vector2 epicenter, int directHitNpc)
    {
        if (_exploded)
            return;
        _exploded = true;

        BowWeaponProfile? prof = Profile;
        SightbreakerProfile cfg = prof?.Sightbreaker ?? new SightbreakerProfile();
        Player owner = Main.player[Projectile.owner];

        float radius = cfg.ExplosionRadiusPx;
        float radiusSq = radius * radius;
        int splashDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ExplosionDamageRatio));

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc) continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > radiusSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, splashDmg, Projectile.knockBack * 0.85f, hitDir, crit, DamageClass.Ranged);
            }
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.15f, Volume = 0.78f }, epicenter);
        EffectDrawing.SpawnSightbreakerExplosion(epicenter, radius);
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenter, 16, 10f, 30f,
            new Color(255, 162, 42), new Color(255, 246, 212), 0.89f, 8, 16, 1.15f
        );

        if (Projectile.owner == Main.myPlayer && owner.active)
            WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, Vector2.Zero, 4.2f, 10f, 7, 1000f, "SightbreakerBlast", owner.HeldItem, prof?.ScreenEffectScale ?? 0.9f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawSightbreakerArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _empowered,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ПКМ-холдаут лука Sightbreaker.
/// </summary>
public sealed class SightbreakerRmbHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Sightbreaker.AssetPath;

    private readonly List<(int id, Vector2 worldPos)> _lockedTargets = new(4);
    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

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
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.noItems || owner.CCed || owner.HeldItem.type != SourceItemType)
        {
            Projectile.Kill();
            return;
        }

        BowWeaponProfile? prof = Profile;
        SightbreakerProfile cfg = prof?.Sightbreaker ?? new SightbreakerProfile();

        if (_ticks == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.25f, Volume = 0.72f }, owner.Center);
        }

        if (!_fired && owner.whoAmI == Main.myPlayer)
        {
            owner.GetModPlayer<SightbreakerTargetPlayer>().CollectTargetsOnScreen(_lockedTargets);

            Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
            Vector2 toCursor = Main.MouseWorld - anchor;
            if (toCursor.LengthSquared() > 4f)
                _aimAngle = toCursor.ToRotation();
        }

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        owner.ChangeDir(aimDir.X >= 0f ? 1 : -1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(aimDir.Y * owner.direction, aimDir.X * owner.direction);

        float armRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * owner.direction);

        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 14f;
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        _ticks++;
        int prepTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.RmbPrepTicks, prof, isRmb: true);
        float prep01 = Math.Clamp(_ticks / (float)Math.Max(1, prepTicks), 0f, 1f);
        if (!Main.dedServ)
        {
            Vector2 emitterWorld = Projectile.Center + aimDir * 14f;
            Lighting.AddLight(emitterWorld, new Vector3(1.15f, 0.62f, 0.18f) * (0.35f + 0.85f * prep01));

            if (_ticks % 15 == 0 && _ticks < prepTicks)
                SoundEngine.PlaySound(SoundID.Tink with { Pitch = 0.15f + 0.65f * prep01, Volume = 0.58f }, emitterWorld);

            if (_ticks % 3 == 0)
            {
                float r = MathHelper.Lerp(54f, 22f, prep01);
                Vector2 off = Main.rand.NextVector2CircularEdge(r, r);
                ParticleSystem.Spawn(
                    EffectDrawing.TartarusEmberParticle,
                    emitterWorld + off,
                    -off * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.50f, 0.95f) * (0.65f + 0.55f * prep01),
                    lifetimeOverride: 10
                );
            }
        }

        if (_ticks >= prepTicks)
        {
            FireSimultaneousVolley(owner, cfg, prof);
            _fired = true;
            _recoveryTicks = 8;
        }
    }

    private void FireSimultaneousVolley(Player owner, SightbreakerProfile cfg, BowWeaponProfile? prof)
    {
        if (owner.whoAmI == Main.myPlayer)
        {
            owner.GetModPlayer<SightbreakerTargetPlayer>().CollectTargetsOnScreen(_lockedTargets);
            if (_lockedTargets.Count == 0)
                return;

            if (!owner.CheckMana(cfg.RmbManaCost, pay: true))
                return;
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                owner,
                owner.HeldItem,
                cfg.RmbCooldownTicks,
                cfg.VolleyCooldownKey
            );
            owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.VolleyCooldownKey,
                resolvedCd,
                readyLabel: cfg.VolleyReadyLabel,
                readyColor: new Color(255, 206, 86),
                readySound: SoundID.Tink with { Pitch = 0.45f, Volume = 0.78f }
            );

            Vector2 muzzle = Projectile.Center + _aimAngle.ToRotationVector2() * 18f;
            int arrowType = ModContent.ProjectileType<SightbreakerArrow>();

            for (int i = 0; i < _lockedTargets.Count; i++)
            {
                var (tId, tWorld) = _lockedTargets[i];
                Vector2 dir = (tWorld - muzzle).SafeNormalize(Vector2.UnitX);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    muzzle,
                    dir * 28f,
                    arrowType,
                    Projectile.damage,
                    Projectile.knockBack,
                    owner.whoAmI,
                    ai0: 0f,
                    ai1: tId,
                    ai2: SourceItemType
                );
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.15f, Volume = 0.95f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.30f, Volume = 0.75f }, Projectile.Center);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 16, 10f, 30f,
                new Color(255, 192, 68), Color.White, 0.89f, 8, 16, 1.05f
            );

            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, Projectile.Center, -_aimAngle.ToRotationVector2(), 6.2f, 10f, 8, 1000f, "SightbreakerVolley", owner.HeldItem, prof?.ScreenEffectScale ?? 0.9f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        SightbreakerProfile cfg = prof?.Sightbreaker ?? new SightbreakerProfile();
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.38f;
        Vector2 origin = bowTex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        if (!_fired && _lockedTargets.Count > 0)
        {
            int prepTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.RmbPrepTicks, prof, isRmb: true);
            float prep01 = Math.Clamp(_ticks / (float)Math.Max(1, prepTicks), 0f, 1f);
            Vector2 muzzleWorld = Projectile.Center + _aimAngle.ToRotationVector2() * 14f;
            Span<(int id, Vector2 worldPos)> span = stackalloc (int, Vector2)[Math.Min(4, _lockedTargets.Count)];
            for (int i = 0; i < span.Length; i++)
                span[i] = _lockedTargets[i];
            EffectDrawing.DrawSightbreakerRmbLockLines(Main.spriteBatch, muzzleWorld, span, prep01);
        }

        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, Projectile.rotation, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, Projectile.rotation, origin, scale, fx, 0);
        }

        return false;
    }
}
