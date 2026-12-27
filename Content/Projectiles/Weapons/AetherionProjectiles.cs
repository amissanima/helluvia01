#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Холдаут процедурного энергетического лука Aetherion:
/// Материализует и натягивает нестабильный дрожащий шейдерный лук за 1.4 сек (84 тика, скейл от Attack Speed!),
/// тратит 100 маны (80 маны внутри области креста!) и выпускает сокрушительную энергетическую стрелу!
/// </summary>
public sealed class AetherionHoldout : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _seed;
    private float _recoilKick;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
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
        AetherionProfile cfg = prof?.Aetherion ?? new AetherionProfile();

        if (_ticks == 0 && !_fired)
        {
            _seed = Projectile.identity * 23.7f + 4.1f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.35f, Volume = 0.80f }, owner.Center);
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.10f, Volume = 0.72f }, owner.Center);
            }
        }

        if (!_fired && owner.whoAmI == Main.myPlayer)
        {
            Vector2 toCursor = Main.MouseWorld - CustomBowWeapon.GetPlayerVisualAnchor(owner);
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

        _recoilKick *= 0.72f;
        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (34f - _recoilKick);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
            {
                owner.itemTime = 0;
                owner.itemAnimation = 0;
                Projectile.Kill();
            }
            return;
        }

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.SummonAndChargeTicks, prof, isRmb: false, minTicksOverride: 24);
        _ticks++;

        if (!Main.dedServ)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            Lighting.AddLight(Projectile.Center, new Vector3(0.35f, 0.92f, 1.45f) * (0.55f + 0.65f * c01));

            if (_ticks % 3 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(72f * (1.15f - 0.45f * c01), 72f * (1.15f - 0.45f * c01));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.AetherionWhiteSparkParticle : EffectDrawing.AetherionAzureParticle,
                    Projectile.Center + off,
                    -off * 0.12f,
                    scaleMult: Main.rand.NextFloat(0.65f, 1.35f),
                    lifetimeOverride: 13
                );
            }

            if (_ticks == reqTicks / 2)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.25f, Volume = 0.72f }, Projectile.Center);
        }

        if (_ticks >= reqTicks)
        {
            FireEnergyArrow(owner, cfg, prof);
            _fired = true;
            _recoveryTicks = 12;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    private void FireEnergyArrow(Player owner, AetherionProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 30f;

        if (owner.whoAmI == Main.myPlayer)
        {
            if (!owner.CheckMana(cfg.LmbManaCost, pay: true))
                return;
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

            int finalDamage = Projectile.damage;
            float finalKb = Projectile.knockBack;

            if (owner.PickAmmo(owner.HeldItem, out _, out _, out int pickedDmg, out float pickedKb, out _, dontConsume: false))
            {
                finalDamage = Math.Max(1, pickedDmg);
                finalKb = pickedKb;
            }

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * cfg.ArrowSpeed,
                ModContent.ProjectileType<AetherionEnergyArrow>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilKick = 16f;
        if (!owner.mount.Active)
        {
            Vector2 kick = -aimDir * 4.8f;
            if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 0.96f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item72 with { Pitch = -0.15f, Volume = 0.92f }, muzzle);
            EffectDrawing.SpawnAetherionBowRelease(muzzle, _aimAngle);
            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 1.0f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, -0.24f, 0.72f, 0.17f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 8.2f, 11f, 9, 1400f, "AetherionFire", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        AetherionProfile cfg = prof?.Aetherion ?? new AetherionProfile();
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.SummonAndChargeTicks, prof, isRmb: false, minTicksOverride: 24);

        float charge01 = _fired ? 0f : Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
        float summon01 = _fired
            ? Math.Clamp(_recoveryTicks / 12f, 0f, 1f)
            : MathHelper.SmoothStep(0f, 1f, Math.Clamp(_ticks / MathF.Max(12f, reqTicks * 0.28f), 0f, 1f));

        EffectDrawing.DrawAetherionProceduralBow(
            Main.spriteBatch,
            Projectile.Center,
            _aimAngle,
            summon01,
            charge01,
            _fired,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Мощная энергетическая стрела лука Aetherion:
/// При попадании вызывает направленный вперёд взрыв, от которого визуально всё улетает НАЗАД
/// от колоссальной ударной волны!
/// </summary>
public sealed class AetherionEnergyArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 18;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private float _seed;
    private bool _init;
    private bool _detonated;
    private Vector2 _prevCenter;
    private bool _hasPrevCenter;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.arrow = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 3;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (projHitbox.Intersects(targetHitbox))
            return true;
        if (_hasPrevCenter && SweptCollisionHelper.CheckSegmentHitbox(_prevCenter, Projectile.Center, 22f, targetHitbox))
            return true;
        return false;
    }

    public override void AI()
    {
        _prevCenter = Projectile.Center;
        _hasPrevCenter = true;

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 31.3f + 7.1f;
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.45f, 0.95f, 1.50f));
            if (Main.rand.NextBool(2))
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.AetherionWhiteSparkParticle : EffectDrawing.AetherionAzureParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    -Projectile.velocity * 0.16f + Main.rand.NextVector2Circular(2.5f, 2.5f),
                    scaleMult: Main.rand.NextFloat(0.70f, 1.45f),
                    lifetimeOverride: 14
                );
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        AetherionProfile cfg = Profile?.Aetherion ?? new AetherionProfile();
        modifiers.FinalDamage *= cfg.ArrowDirectDamageMult;
        modifiers.ScalingArmorPenetration += cfg.ArmorPenRatio;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        DetonateDirectionalBlowback(target.Center, Projectile.rotation, target.whoAmI);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        DetonateDirectionalBlowback(Projectile.Center, oldVelocity.ToRotation(), -1);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (!_detonated)
            DetonateDirectionalBlowback(Projectile.Center, Projectile.rotation, -1);
    }

    private void DetonateDirectionalBlowback(Vector2 epicenter, float impactAngle, int directHitNpc)
    {
        if (_detonated)
            return;
        _detonated = true;

        BowWeaponProfile? prof = Profile;
        AetherionProfile cfg = prof?.Aetherion ?? new AetherionProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 fwd = impactAngle.ToRotationVector2();
        Vector2 forwardEnd = epicenter + fwd * cfg.ForwardConeLengthPx;
        float rSq = cfg.BlastRadiusPx * cfg.BlastRadiusPx;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.BlastDamageMult));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc) continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                float lineCol = 0f;
                bool hit = Vector2.DistanceSquared(epicenter, closest) <= rSq
                    || Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), epicenter, forwardEnd, cfg.ForwardConeWidthPx, ref lineCol);

                if (!hit)
                    continue;

                int penBonus = (int)MathF.Round(npc.defense * cfg.ArmorPenRatio * 0.5f);
                int hitDir = fwd.X >= 0f ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg + penBonus, Projectile.knockBack * 1.45f, hitDir, crit: true, DamageClass.Ranged);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 1.0f }, epicenter);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.10f, Volume = 1.0f }, epicenter);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.30f, Volume = 0.95f }, epicenter);

            EffectDrawing.SpawnAetherionDirectionalBlowbackBlast(epicenter, impactAngle, cfg.BlastRadiusPx, cfg.ForwardConeLengthPx);

            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = prof?.ScreenEffectScale ?? 1.0f;
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, epicenter, ticks: 3, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, -0.46f, 0.92f, 0.14f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, epicenter, 0.84f, impactAngle, 0.09f, 0.30f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, -fwd, 13.5f, 13f, 12, 1950f, "AetherionBlowback", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawAetherionEnergyArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ПКМ лука Aetherion: Дрожащий синий плазменный крест (живёт 10с, КД 60с),
/// образующий компактную область 235px с баффами скорости, макс. маны, регена маны и mana efficiency!
/// </summary>
public sealed class AetherionPlasmaCross : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private int _maxAge = 600;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        AetherionProfile cfg = Profile?.Aetherion ?? new AetherionProfile();
        if (_age == 0)
        {
            _seed = Projectile.identity * 29.7f + 3.3f;
            _maxAge = Math.Max(120, cfg.CrossDurationTicks); // 600 тиков = 10.0 сек!
            Projectile.timeLeft = _maxAge;
        }

        _age++;

        float radius = cfg.CrossAuraRadiusPx; // 235px компактная область!
        float rSq = radius * radius;

        // Выдаём баффы владельцу (и союзникам в той же команде), стоящим внутри области!
        Player owner = Main.player[Projectile.owner];
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;
            if (i != Projectile.owner && (owner.team == 0 || p.team != owner.team))
                continue;
            if (Vector2.DistanceSquared(p.Center, Projectile.Center) <= rSq)
                p.GetModPlayer<AetherionAuraPlayer>().NotifyInsideCrossAura();
        }

        if (!Main.dedServ)
        {
            float lifeP = Math.Clamp(_age / (float)_maxAge, 0f, 1f);
            float fade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeP) / 0.14f, 0f, 1f));
            Lighting.AddLight(Projectile.Center, new Vector3(0.28f, 0.78f, 1.45f) * fade);

            if (_age % 3 == 0)
            {
                Vector2 pt = Projectile.Center + Main.rand.NextVector2Circular(radius * 0.90f, radius * 0.90f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.AetherionWhiteSparkParticle : EffectDrawing.AetherionAzureParticle,
                    pt,
                    new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-3.8f, -1.2f)),
                    scaleMult: Main.rand.NextFloat(0.60f, 1.25f),
                    lifetimeOverride: 18
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        AetherionProfile cfg = Profile?.Aetherion ?? new AetherionProfile();
        float lifeP = Math.Clamp(_age / (float)Math.Max(1, _maxAge), 0f, 1f);
        EffectDrawing.DrawAetherionPlasmaCrossZone(
            Main.spriteBatch,
            Projectile.Center,
            cfg.CrossAuraRadiusPx,
            lifeP,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
