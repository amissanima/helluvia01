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
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Заряженный тьмой крест-снаряд арбалета Nocturne (ЛКМ):
/// - При попадании по любому чёрно-бордовому светлячку тьмы на экране моментально разворачивается в сторону врага
///   (приоритет боссам) и летит в него на БЕЗУМНОЙ скорости!
/// - На сверхскорости использует НЕПРЕРЫВНЫЙ swept-отрезок (_prevCenter -> Center) на каждом подшаге:
///   НИКОГДА не пролетает сквозь врагов даже с самым крошечным хитбоксом!
/// </summary>
public sealed class NocturneDarkCrossBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private Vector2 _prevCenter;
    private bool _hasPrev;
    private bool _redirected;
    private int _lockedNpc = -1;
    private float _spinAngle;
    private float _seed;
    private readonly HashSet<int> _sweptHitNpcs = new();

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 2;
        Projectile.timeLeft = 200;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    // После перенаправления на безумной скорости урон считается нашим точным непрерывным swept-отрезком!
    public override bool? CanDamage() => !_redirected;

    public override void AI()
    {
        if (!_hasPrev)
        {
            _hasPrev = true;
            _prevCenter = Projectile.Center;
            _seed = Projectile.identity * 29.3f + 5.7f;
        }

        _spinAngle += _redirected ? 0.55f : 0.24f;
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        NocturneProfile cfg = Profile?.Nocturne ?? new NocturneProfile();
        Player owner = Main.player[Projectile.owner];

        if (!_redirected && Projectile.owner == Main.myPlayer && owner.active
            && owner.TryGetModPlayer(out NocturneFireflyPlayer nfp))
        {
            if (nfp.TryConsumeFireflyAlongSegment(_prevCenter, Projectile.Center, cfg.FireflyCatchRadiusPx, out Vector2 popWorld))
            {
                RedirectHypersonicAtEnemy(owner, popWorld, cfg);
            }
        }
        else if (_redirected)
        {
            // Плавная доводка на залоченного врага, чтобы гарантированно не промазать по быстрому боссу!
            if (_lockedNpc >= 0 && _lockedNpc < Main.maxNPCs)
            {
                NPC locked = Main.npc[_lockedNpc];
                if (locked.active && !locked.friendly && !locked.dontTakeDamage && locked.life > 0)
                {
                    float spd = Projectile.velocity.Length();
                    Vector2 toNpc = (locked.Center - Projectile.Center).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX));
                    Projectile.velocity = toNpc * spd;
                    Projectile.rotation = Projectile.velocity.ToRotation();
                }
            }

            // НЕПРЕРЫВНЫЙ SWEPT-ХИТБОКС (_prevCenter -> Center) на КАЖДОМ подшаге!
            // Даже на скорости 72+ px/тик гарантированно считывает врага с крошечным 8x8 хитбоксом!
            if (Projectile.owner == Main.myPlayer && owner.active)
                CheckContinuousSweptNpcHit(owner, _prevCenter, Projectile.Center, cfg);
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        _prevCenter = Projectile.Center;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, _redirected ? new Vector3(1.25f, 0.12f, 0.28f) : new Vector3(0.65f, 0.08f, 0.18f));
    }

    private void RedirectHypersonicAtEnemy(Player owner, Vector2 popWorld, NocturneProfile cfg)
    {
        NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(popWorld, 1850f);
        Vector2 dest = target != null ? target.Center : (popWorld + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 600f);
        Vector2 dir = (dest - popWorld).SafeNormalize(Vector2.UnitX);

        _redirected = true;
        _lockedNpc = target?.whoAmI ?? -1;
        Projectile.Center = popWorld;
        _prevCenter = popWorld;
        Projectile.tileCollide = false;
        // 72 px/тик распределены по 5 подшагам (extraUpdates = 4 => 14.4 px/подшаг + swept-линия!)
        Projectile.extraUpdates = 4;
        Projectile.velocity = dir * (cfg.CrossHypersonicSpeed / 5f);
        Projectile.rotation = dir.ToRotation();
        Projectile.timeLeft = 110;
        Projectile.damage = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.CrossRedirectDamageMult));

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.25f, Volume = 0.88f }, popWorld);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.40f, Volume = 0.72f }, popWorld);
            EffectDrawing.SpawnNocturneFireflyRedirect(popWorld, dest);
            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, popWorld, dir, 4.8f, 10f, 6, 1100f, "NocturneSnap", owner.HeldItem, 0.90f);
        }
    }

    private void CheckContinuousSweptNpcHit(Player owner, Vector2 segA, Vector2 segB, NocturneProfile cfg)
    {
        int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
        const float sweptWidth = 32f;

        // Ищем ближайшего пересечённого врага вдоль отрезка segA -> segB
        int bestIdx = -1;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (_sweptHitNpcs.Contains(i)) continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            float dummy = 0f;
            if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, segA, segB, sweptWidth, ref dummy))
                continue;

            float dSq = Vector2.DistanceSquared(segA, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestIdx = i;
            }
        }

        if (bestIdx < 0)
            return;

        NPC victim = Main.npc[bestIdx];
        _sweptHitNpcs.Add(bestIdx);

        bool crit = true; // Разгон через светлячка даёт мощнейший 100% КРИТ-удар!
        int hitDir = victim.Center.X >= segA.X ? 1 : -1;
        owner.ApplyDamageToNPC(victim, Math.Max(1, Projectile.damage), Projectile.knockBack * 1.4f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.15f, Volume = 0.85f }, victim.Center);
            EffectDrawing.SpawnNocturneCrossHit(victim.Center, Projectile.rotation, wasRedirected: true);
        }

        // Останавливаем снаряд после поражения цели (или 2 целей, если зацепил рядом)
        if (_sweptHitNpcs.Count >= 2 || bestIdx == _lockedNpc)
            Projectile.Kill();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            EffectDrawing.SpawnNocturneCrossHit(target.Center, Projectile.rotation, wasRedirected: false);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawNocturneDarkCross(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _spinAngle,
            _redirected,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ЛКМ-холдаут оккультного арбалета Nocturne (1.2 сек зарядка -> тратит 14 маны и 1 болт -> NocturneDarkCrossBolt).
/// </summary>
public sealed class NocturneHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Nocturne.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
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
        NocturneProfile cfg = prof?.Nocturne ?? new NocturneProfile();

        if (_ticks == 0)
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();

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
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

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
        if (!Main.dedServ && _ticks % 5 == 0)
        {
            Vector2 muzzle = Projectile.Center + aimDir * 24f;
            Vector2 off = Main.rand.NextVector2CircularEdge(42f, 42f);
            ParticleSystem.Spawn(
                EffectDrawing.NocturneFireflyAshParticle,
                muzzle + off,
                -off * 0.13f,
                scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                lifetimeOverride: 10
            );
        }

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbChargeTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 28f;
            if (owner.whoAmI == Main.myPlayer)
            {
                if (!owner.CheckMana(cfg.LmbManaCost, pay: true))
                {
                    Projectile.Kill();
                    return;
                }
                owner.manaRegenDelay = (int)owner.maxRegenDelay;

                int finalDmg = Projectile.damage;
                float finalKb = Projectile.knockBack;

                CrossbowPlayer cb = owner.GetModPlayer<CrossbowPlayer>();
                bool foundAmmo;
                cb.AllowBoltConsumptionNow = true;
                try
                {
                    foundAmmo = owner.PickAmmo(owner.HeldItem, out _, out _, out int pDmg, out float pKb, out _, dontConsume: false);
                    if (foundAmmo) { finalDmg = Math.Max(1, pDmg); finalKb = pKb; }
                }
                finally { cb.AllowBoltConsumptionNow = false; }

                if (foundAmmo)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        aimDir * cfg.CrossBaseSpeed,
                        ModContent.ProjectileType<NocturneDarkCrossBolt>(),
                        finalDmg,
                        finalKb,
                        owner.whoAmI,
                        ai0: 0f,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }
            }

            if (!owner.mount.Active)
            {
                Vector2 kick = -aimDir * 2.4f;
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.35f, Volume = 0.92f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.15f, Volume = 0.78f }, muzzle);
                EffectDrawing.SpawnNocturneLmbMuzzle(muzzle, _aimAngle);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 4.8f, 10f, 7, 1050f, "NocturneLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 0.96f);
            }

            _fired = true;
            _recoveryTicks = 7;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        NocturneProfile cfg = prof?.Nocturne ?? new NocturneProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * 0.94f, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbChargeTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawNocturneLmbChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, Projectile.identity * 17.3f, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}

/// <summary>
/// ПКМ арбалета Nocturne (100 маны, КД 15с, длительность 3.0с = 180 тиков):
/// Создаёт под игроком детализированный столб чёрного пламени, сжигающий всё под собой,
/// пока игрок плавно парит без фрикшена и асселерейта на -40% скорости!
/// </summary>
public sealed class NocturneBlackFlamePillar : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private int _maxAge = 180;
    private Vector2 _topWorld;
    private Vector2 _bottomWorld;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 180;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        NocturneProfile cfg = Profile?.Nocturne ?? new NocturneProfile();

        if (_age == 0)
        {
            _seed = Projectile.identity * 31.7f + 4.9f;
            _maxAge = Math.Max(60, cfg.PillarDurationTicks); // 180 тиков = 3.0 сек!
            Projectile.timeLeft = _maxAge;
            owner.GetModPlayer<NocturneFireflyPlayer>().StartPillarHover(_maxAge, cfg.PillarMoveSpeedFactor);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 1.0f }, owner.Bottom);
                SoundEngine.PlaySound(SoundID.DD2_BetsyFlameBreath with { Pitch = -0.25f, Volume = 0.85f }, owner.Bottom);
                EffectDrawing.SpawnNocturnePillarBurst(owner.Bottom);
                if (owner.whoAmI == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.Bottom, -0.30f, 0.80f, 0.16f, owner.HeldItem, 0.96f);
                    WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Bottom, Vector2.UnitY, 7.5f, 11f, 9, 1300f, "NocturnePillar", owner.HeldItem, 0.96f);
                }
            }
        }

        _age++;
        _topWorld = owner.Bottom + new Vector2(0f, -6f);
        _bottomWorld = _topWorld + new Vector2(0f, cfg.PillarDepthPx);
        Projectile.Center = _topWorld;

        // Плотный сжигающий Occult-урон всем врагам под столбом каждые 6 тиков!
        if (_age % Math.Max(3, cfg.PillarTickInterval) == 1 && Projectile.owner == Main.myPlayer)
        {
            int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.PillarTickDamageMult));
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
            float dummy = 0f;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, _topWorld, _bottomWorld, cfg.PillarWidthPx, ref dummy))
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= _topWorld.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, tickDmg, 1.5f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
                npc.AddBuff(BuffID.ShadowFlame, 240);

                if (!Main.dedServ)
                    ParticleSystem.SpawnBurst(EffectDrawing.NocturneFireflyAshParticle, npc.Center, 4, 2.5f, 10f, 0.65f, 1.25f);
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(_topWorld + new Vector2(0f, 80f), new Vector3(1.15f, 0.10f, 0.24f));
            if (_age % 18 == 0)
                SoundEngine.PlaySound(SoundID.Item34 with { Pitch = -0.35f, Volume = 0.65f }, _topWorld);

            if (_age % 2 == 0)
            {
                float yOff = Main.rand.NextFloat(0f, cfg.PillarDepthPx * 0.85f);
                Vector2 spawnPt = new(_topWorld.X + Main.rand.NextFloat(-cfg.PillarWidthPx * 0.45f, cfg.PillarWidthPx * 0.45f), _topWorld.Y + yOff);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.NocturneFireflyAshParticle : EffectDrawing.UmbralDarkWispParticle,
                    spawnPt,
                    new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(5.5f, 12.5f)),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.45f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        NocturneProfile cfg = Profile?.Nocturne ?? new NocturneProfile();
        float lifeP = Math.Clamp(_age / (float)Math.Max(1, _maxAge), 0f, 1f);
        EffectDrawing.DrawNocturneBlackFlamePillar(
            Main.spriteBatch,
            _topWorld,
            _bottomWorld,
            cfg.PillarWidthPx,
            lifeP,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
