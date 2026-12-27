#nullable enable
using System;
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
/// Орбитальный рельсовый болт арбалета Aphelion (ЛКМ):
/// - После попадания по врагу выходит на эллиптическую орбиту вокруг цели на 3.5 сек (до 5 спутников);
/// - На каждом обороте ускоряется, прорезает цель (DrawSeraphicRiftSlash) и даёт +12% Спина Пульсара!
/// - При зарядке ПКМ (Gamma-Ray Burst) отрывается с орбиты и втягивается прямо в ядро арбалета!
/// </summary>
public sealed class AphelionOrbitalBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _orbiting;
    private bool _recalling;
    private int _orbitNpcIndex = -1;
    private int _orbitAge;
    private float _orbitPhase;
    private float _orbitTilt;
    private float _orbitRadiusX;
    private float _orbitRadiusY;
    private float _orbitAngularSpeed;
    private int _completedHalfTurns;
    private int _orbitDamageTicks;
    private int _baseDamage;
    private bool _init;

    public bool IsOrbiting => _orbiting && !_recalling;
    public int OrbitNpcIndex => _orbitNpcIndex;
    public void RefreshOrbitDuration(int ticks) => Projectile.timeLeft = Math.Max(Projectile.timeLeft, ticks);
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override bool? CanDamage() => !_orbiting && !_recalling;

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _baseDamage = Math.Max(1, Projectile.damage);
        }

        Player owner = Main.player[Projectile.owner];
        AphelionProfile cfg = Profile?.Aphelion ?? new AphelionProfile();

        // Проверяем, начал ли владелец ПКМ-зарядку Gamma-Ray Burst -> втягиваем спутник в дуло арбалета!
        if (_orbiting && !_recalling && owner.active
            && owner.TryGetModPlayer(out AphelionPulsarPlayer appCheck) && appCheck.IsRecallingSatellites)
        {
            _recalling = true;
            Projectile.extraUpdates = 1;
            Projectile.timeLeft = 75;
        }

        if (_recalling)
        {
            if (!owner.active || !owner.TryGetModPlayer(out AphelionPulsarPlayer appRec) || !appRec.IsRecallingSatellites)
            {
                Projectile.Kill();
                return;
            }

            Vector2 goal = appRec.RecallMuzzleWorld;
            Vector2 toGoal = goal - Projectile.Center;
            float dist = toGoal.Length();
            if (dist <= 32f)
            {
                appRec.RegisterRecalledSatellite();
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.65f }, goal);
                Projectile.Kill();
                return;
            }

            Projectile.velocity = (toGoal / dist) * MathHelper.Lerp(24f, 44f, Math.Clamp(1f - dist / 700f, 0f, 1f));
            Projectile.rotation = Projectile.velocity.ToRotation();
        }
        else if (_orbiting)
        {
            _orbitAge++;
            if (_orbitNpcIndex < 0 || _orbitNpcIndex >= Main.maxNPCs
                || !Main.npc[_orbitNpcIndex].active || Main.npc[_orbitNpcIndex].life <= 0)
            {
                // Если цель умерла — пробуем перепрыгнуть на ближайшего врага или умираем
                NPC? next = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, 520f);
                if (next != null)
                    _orbitNpcIndex = next.whoAmI;
                else
                {
                    Projectile.Kill();
                    return;
                }
            }

            NPC host = Main.npc[_orbitNpcIndex];
            // Эллиптическая орбита ускоряется с каждым оборотом!
            _orbitAngularSpeed = MathF.Min(0.32f, _orbitAngularSpeed + 0.00055f);
            _orbitPhase += _orbitAngularSpeed;

            Vector2 localEllipse = new(MathF.Cos(_orbitPhase) * _orbitRadiusX, MathF.Sin(_orbitPhase) * _orbitRadiusY);
            Vector2 nextPos = host.Center + localEllipse.RotatedBy(_orbitTilt);
            Vector2 moveDelta = nextPos - Projectile.Center;
            Projectile.velocity = Vector2.Zero;
            Projectile.Center = nextPos;
            if (moveDelta.LengthSquared() > 0.25f)
                Projectile.rotation = moveDelta.ToRotation();

            // На каждом полном обороте (переход 2*PI -> острая прорезка через цель + +12% Спина Пульсара!)
            int halfTurnNow = (int)MathF.Floor(_orbitPhase / MathHelper.Pi);
            if (halfTurnNow > _completedHalfTurns)
            {
                _completedHalfTurns = halfTurnNow;
                if (halfTurnNow % 2 == 0)
                {
                    StrikeOrbitHost(owner, host, cfg);
                }
            }
        }
        else
        {
            if (Projectile.velocity.LengthSquared() > 0.5f)
                Projectile.rotation = Projectile.velocity.ToRotation();
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, _orbiting ? new Vector3(0.95f, 0.38f, 1.15f) : new Vector3(0.35f, 0.92f, 1.15f));
    }

    private void StrikeOrbitHost(Player owner, NPC host, AphelionProfile cfg)
    {
        _orbitDamageTicks++;
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            owner.GetModPlayer<AphelionPulsarPlayer>().AddSpin(cfg.SpinGainPerOrbitPass);
            int sliceDmg = Math.Max(1, (int)MathF.Round(_baseDamage * cfg.OrbitPassDamageMult));
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = host.Center.X >= Projectile.Center.X ? 1 : -1;
            owner.ApplyDamageToNPC(host, sliceDmg, Projectile.knockBack * 0.45f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());

            // Каждый 2-й тик урона орбитального снаряда ускоряет восстановление ПКМ на 2 сек (-120 тиков)!
            if (_orbitDamageTicks % 2 == 0)
            {
                var cdPlayer = owner.GetModPlayer<OccultCooldownPlayer>();
                int rem = cdPlayer.GetRemainingTicks(cfg.GammaCooldownKey);
                if (rem > 1)
                {
                    int reduced = Math.Max(1, rem - cfg.OrbitCooldownReductionTicks);
                    cdPlayer.StartCooldown(
                        cfg.GammaCooldownKey,
                        reduced,
                        readyLabel: cfg.GammaReadyLabel,
                        readyColor: new Color(118, 240, 255),
                        readySound: SoundID.Item122 with { Pitch = 0.35f, Volume = 0.85f }
                    );
                    if (!Main.dedServ)
                        CombatText.NewText(owner.Hitbox, new Color(118, 240, 255), "-2.0s Burst CD", dramatic: false);
                }
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.35f, Volume = 0.55f }, host.Center);
            EffectDrawing.SpawnAphelionOrbitSlash(host.Center, _orbitTilt + Main.rand.NextFloat(-0.35f, 0.35f));
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_orbiting)
            return;

        AphelionProfile cfg = Profile?.Aphelion ?? new AphelionProfile();

        // СТРОГО максимум 1 орбитальный снаряд на одну цель! Если на цели уже крутится наш спутник — обновляем его и убираем дубль!
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (i == Projectile.whoAmI) continue;
            Projectile other = Main.projectile[i];
            if (!other.active || other.owner != Projectile.owner || other.type != Type) continue;
            if (other.ModProjectile is AphelionOrbitalBolt existing && existing.IsOrbiting && existing.OrbitNpcIndex == target.whoAmI)
            {
                existing.RefreshOrbitDuration(cfg.OrbitDurationTicks);
                if (!Main.dedServ)
                    EffectDrawing.SpawnAphelionOrbitSlash(target.Center, Projectile.rotation);
                Projectile.Kill();
                return;
            }
        }
        _orbiting = true;
        _orbitNpcIndex = target.whoAmI;
        _orbitAge = 0;
        _orbitTilt = Projectile.rotation + Main.rand.NextFloat(-0.45f, 0.45f);
        float hostSize = Math.Clamp(MathF.Max(target.width, target.height) * 0.72f, 52f, 145f);
        _orbitRadiusX = hostSize + Main.rand.NextFloat(42f, 78f);
        _orbitRadiusY = hostSize * 0.42f + Main.rand.NextFloat(16f, 34f);
        _orbitPhase = (Projectile.Center - target.Center).ToRotation() - _orbitTilt;
        _orbitAngularSpeed = 0.17f;
        _completedHalfTurns = (int)MathF.Floor(_orbitPhase / MathHelper.Pi);

        Projectile.tileCollide = false;
        Projectile.extraUpdates = 0;
        Projectile.timeLeft = Math.Max(60, cfg.OrbitDurationTicks); // 4.55 сек (+30%) на орбите!
        Projectile.velocity = Vector2.Zero;

        EnforceSatelliteCap(Projectile.owner, cfg.MaxOrbitalSatellites);

        if (Projectile.owner == Main.myPlayer && Main.player[Projectile.owner].active)
            Main.player[Projectile.owner].GetModPlayer<AphelionPulsarPlayer>().AddSpin(cfg.SpinGainPerOrbitPass * 0.5f);

        if (!Main.dedServ)
            EffectDrawing.SpawnAphelionOrbitSlash(target.Center, Projectile.rotation);
    }

    private void EnforceSatelliteCap(int owner, int maxCount)
    {
        int count = 0;
        int oldestIdx = -1;
        int lowestTime = int.MaxValue;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != Type) continue;
            if (p.ModProjectile is AphelionOrbitalBolt b && b.IsOrbiting)
            {
                count++;
                if (i != Projectile.whoAmI && p.timeLeft < lowestTime)
                {
                    lowestTime = p.timeLeft;
                    oldestIdx = i;
                }
            }
        }
        if (count > maxCount && oldestIdx >= 0)
            Main.projectile[oldestIdx].Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawAphelionOrbitalBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _orbiting,
            _recalling,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Управляемый 2200px релятивистский Гамма-Джет пульсара на 1.8 сек (ПКМ Aphelion)!
/// Плавно следует за курсором, масштабируется от Спина и числа втянутых спутников,
/// а на 100% Спине критует 100% и завершается Коллапсом Звезды!
/// </summary>
public sealed class AphelionGammaJetProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private int _maxAge = 108;
    private float _beamAngle;
    private Vector2 _muzzleWorld;
    private Vector2 _endWorld;
    private float _seed;
    private bool _collapseDone;

    // ai[0] = spin01 (0..1), ai[1] = absorbedSatellites (0..5), ai[2] = SourceItemType
    private float Spin01 => Math.Clamp(Projectile.ai[0], 0f, 1f);
    private int AbsorbedSatellites => Math.Clamp((int)MathF.Round(Projectile.ai[1]), 0, 8);
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 108;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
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
        AphelionProfile cfg = prof?.Aphelion ?? new AphelionProfile();

        if (_age == 0)
        {
            _seed = Projectile.identity * 27.3f + 4.1f;
            _maxAge = Math.Max(45, cfg.GammaBeamDurationTicks);
            Projectile.timeLeft = _maxAge;
            _beamAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
        }

        _age++;

        if (owner.whoAmI == Main.myPlayer)
        {
            Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
            Vector2 toCursor = Main.MouseWorld - anchor;
            if (toCursor.LengthSquared() > 8f)
                _beamAngle = _beamAngle.AngleLerp(toCursor.ToRotation(), 0.14f);
        }

        Vector2 dir = _beamAngle.ToRotationVector2();
        owner.ChangeDir(dir.X >= 0f ? 1 : -1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(dir.Y * owner.direction, dir.X * owner.direction);

        float armRot = _beamAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + dir * 10f;
        _muzzleWorld = playerAnchor + dir * 34f;
        _endWorld = _muzzleWorld + dir * cfg.GammaBeamLengthPx;

        // Тикающий урон по всей длине 2200px джета!
        float powerScale = Math.Clamp(Spin01 * 0.55f + AbsorbedSatellites * 0.15f, 0f, 1.35f);
        bool isFullSpinCrit = Spin01 >= 0.99f;

        if (_age % Math.Max(3, cfg.GammaBeamHitInterval) == 0 && Projectile.owner == Main.myPlayer)
        {
            float dmgMult = cfg.GammaBaseTickDamageMult + AbsorbedSatellites * cfg.GammaBonusPerSatellite + Spin01 * cfg.GammaSpinMaxBonus;
            int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));
            float hitWidth = 68f + 36f * powerScale;
            int baseCrit = (int)owner.GetTotalCritChance<OccultDamageClass>();
            float dummy = 0f;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, _muzzleWorld, _endWorld, hitWidth, ref dummy))
                    continue;

                bool crit = isFullSpinCrit || Main.rand.Next(100) < baseCrit;
                int hitDir = npc.Center.X >= _muzzleWorld.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, tickDmg, Projectile.knockBack * 0.5f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());

                if (!Main.dedServ && Main.rand.NextBool(2))
                    EffectDrawing.SpawnAphelionOrbitSlash(npc.Center, _beamAngle + Main.rand.NextFloat(-0.6f, 0.6f));
            }
        }

        if (!Main.dedServ)
        {
            if (_age % 12 == 0)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f + 0.35f * Spin01, Volume = 0.55f }, _muzzleWorld);
            if (_age % 4 == 0 && owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, _muzzleWorld, -dir, 3.2f + 2.4f * powerScale, 10f, 5, 1200f, "AphelionJetRumble", owner.HeldItem, prof?.ScreenEffectScale ?? 1.0f);
        }

        // Финальный Звёздный Коллапс при 100% Спине (или втянутых >= 3 спутниках) в последние тики джета!
        if (!_collapseDone && Projectile.timeLeft <= 6 && (isFullSpinCrit || AbsorbedSatellites >= 3))
        {
            _collapseDone = true;
            Vector2 collapseCenter = owner.whoAmI == Main.myPlayer
                ? (_muzzleWorld + dir * Math.Clamp(Vector2.Distance(_muzzleWorld, Main.MouseWorld), 160f, cfg.GammaBeamLengthPx * 0.72f))
                : Vector2.Lerp(_muzzleWorld, _endWorld, 0.45f);

            TriggerFinaleStarCollapse(owner, collapseCenter, cfg, prof);
        }
    }

    private void TriggerFinaleStarCollapse(Player owner, Vector2 epicenter, AphelionProfile cfg, BowWeaponProfile? prof)
    {
        if (owner.whoAmI == Main.myPlayer)
        {
            float rSq = cfg.FinaleCollapseRadiusPx * cfg.FinaleCollapseRadiusPx;
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (cfg.FinaleCollapseDamageMult + AbsorbedSatellites * 0.45f)));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) <= rSq)
                {
                    int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                    owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 1.6f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());
                }
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.0f }, epicenter);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.20f, Volume = 0.95f }, epicenter);
            EffectDrawing.SpawnAphelionStarCollapse(epicenter, cfg.FinaleCollapseRadiusPx);

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 1.0f;
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, epicenter, ticks: 3, withDesaturate: true, item: owner.HeldItem, weaponBaseScale: sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, -0.46f, 0.92f, 0.14f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, epicenter, 0.78f, _beamAngle, 0.10f, 0.28f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, -_beamAngle.ToRotationVector2(), 11.5f, 12f, 12, 1800f, "AphelionStarCollapse", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.42f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float lifeP = Math.Clamp(_age / (float)Math.Max(1, _maxAge), 0f, 1f);
        float powerScale = Math.Clamp(Spin01 * 0.55f + AbsorbedSatellites * 0.15f, 0f, 1.35f);

        EffectDrawing.DrawAphelionGammaJet(
            Main.spriteBatch,
            _muzzleWorld,
            _endWorld,
            _beamAngle,
            lifeP,
            powerScale,
            isFullSpinCrit: Spin01 >= 0.99f,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _beamAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White, _beamAngle, origin, scale, fx, 0);
        }

        return false;
    }
}

/// <summary>
/// Холдаут пульсар-арбалета Aphelion:
/// - ЛКМ (ai0 == 0): 0.65с -> 0.36с (от Спина), 14 MP + 1 болт -> AphelionOrbitalBolt;
/// - ПКМ (ai0 == 1): 1.2с (72 тика), КД 18с, 140 MP -> втягивает все орбитальные спутники и запускает AphelionGammaJetProjectile!
/// </summary>
public sealed class AphelionHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Aphelion.AssetPath;

    private int _ticks;
    private int _reqTicks = 156;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;
    private float _seed;

    private bool IsGammaBurst => Projectile.ai[0] > 0.5f;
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
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (IsGammaBurst && !_fired && owner.active && owner.TryGetModPlayer(out AphelionPulsarPlayer app))
            app.CancelRecall();
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.noItems || owner.CCed || owner.HeldItem.type != SourceItemType)
        {
            Projectile.Kill();
            return;
        }

        BowWeaponProfile? prof = Profile;
        AphelionProfile cfg = prof?.Aphelion ?? new AphelionProfile();
        AphelionPulsarPlayer app = owner.GetModPlayer<AphelionPulsarPlayer>();

        if (_ticks == 0)
        {
            _seed = Projectile.identity * 29.7f + 2.7f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            int baseReq = IsGammaBurst
                ? cfg.GammaChargeTicks
                : app.ResolveLmbDrawTicks(cfg.BaseLmbDrawTicks, cfg.MinLmbDrawTicks);
            _reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, baseReq, prof, isRmb: IsGammaBurst);

            if (IsGammaBurst)
                app.BeginRecallCharge(CustomBowWeapon.GetPlayerVisualAnchor(owner) + _aimAngle.ToRotationVector2() * 32f);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = IsGammaBurst ? -0.35f : 0.20f, Volume = 0.72f }, owner.Center);
        }

        if (!_fired && owner.whoAmI == Main.myPlayer)
        {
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
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        _recoilVisual *= 0.74f;
        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        if (IsGammaBurst)
            app.UpdateRecallMuzzle(Projectile.Center + aimDir * 32f);

        _ticks++;
        float c01 = Math.Clamp(_ticks / (float)Math.Max(1, _reqTicks), 0f, 1f);

        if (!Main.dedServ && IsGammaBurst && _ticks % 3 == 0)
        {
            Vector2 muzzle = Projectile.Center + aimDir * 32f;
            Vector2 off = Main.rand.NextVector2CircularEdge(MathHelper.Lerp(82f, 28f, c01), MathHelper.Lerp(82f, 28f, c01));
            ParticleSystem.Spawn(
                Main.rand.NextBool() ? EffectDrawing.AphelionCyanStarParticle : EffectDrawing.AphelionMagentaParticle,
                muzzle + off,
                -off * 0.14f,
                scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                lifetimeOverride: 10
            );
        }

        if (_ticks >= _reqTicks)
        {
            if (IsGammaBurst)
                FireGammaBurst(owner, app, cfg, prof);
            else
                FireOrbitalBolt(owner, cfg, prof);

            _fired = true;
            _recoveryTicks = IsGammaBurst ? 2 : 6;
            return;
        }

        if (!IsGammaBurst)
        {
            bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
            if (!lmbHeld)
                Projectile.Kill();
        }
    }

    private void FireOrbitalBolt(Player owner, AphelionProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 30f);

        if (owner.whoAmI == Main.myPlayer)
        {
            if (!owner.CheckMana(cfg.LmbManaCost, pay: true))
                return;
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

            int finalDamage = Projectile.damage;
            float finalKb = Projectile.knockBack;

            CrossbowPlayer cbPlayer = owner.GetModPlayer<CrossbowPlayer>();
            bool foundAmmo;
            cbPlayer.AllowBoltConsumptionNow = true;
            try
            {
                foundAmmo = owner.PickAmmo(
                    owner.HeldItem,
                    out _,
                    out _,
                    out int pickedDamage,
                    out float pickedKb,
                    out _,
                    dontConsume: false
                );
                if (foundAmmo)
                {
                    finalDamage = Math.Max(1, pickedDamage);
                    finalKb = pickedKb;
                }
            }
            finally
            {
                cbPlayer.AllowBoltConsumptionNow = false;
            }

            if (!foundAmmo)
                return;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * cfg.BoltSpeed,
                ModContent.ProjectileType<AphelionOrbitalBolt>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 9.5f;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.45f, Volume = 0.65f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.15f, Volume = 0.78f }, muzzle);
            EffectDrawing.SpawnAphelionMuzzleShot(muzzle, _aimAngle);
            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 3.6f, 10f, 6, 950f, "AphelionLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 1.0f);
        }
    }

    private void FireGammaBurst(Player owner, AphelionPulsarPlayer app, AphelionProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 32f;

        if (owner.whoAmI == Main.myPlayer)
        {
            if (!owner.CheckMana(cfg.GammaManaCost, pay: true))
            {
                app.CancelRecall();
                return;
            }
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

            var (consumedSpin01, absorbedSats) = app.ConsumeBurstCharge();

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(owner, owner.HeldItem, cfg.GammaCooldownTicks, cfg.GammaCooldownKey);
            owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.GammaCooldownKey,
                resolvedCd,
                readyLabel: cfg.GammaReadyLabel,
                readyColor: new Color(118, 240, 255),
                readySound: SoundID.Item122 with { Pitch = 0.35f, Volume = 0.85f }
            );

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir,
                ModContent.ProjectileType<AphelionGammaJetProjectile>(),
                Projectile.damage,
                Projectile.knockBack,
                owner.whoAmI,
                ai0: consumedSpin01,
                ai1: absorbedSats,
                ai2: SourceItemType
            );
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 1.0f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.10f, Volume = 0.92f }, muzzle);

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 1.0f;
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, muzzle, ticks: 2, withDesaturate: true, item: owner.HeldItem, weaponBaseScale: sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, -0.36f, 0.85f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, muzzle, 0.72f, _aimAngle, 0.10f, 0.26f, 0.18f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 9.5f, 12f, 10, 1500f, "AphelionGammaLaunch", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        AphelionPulsarPlayer app = owner.GetModPlayer<AphelionPulsarPlayer>();

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.42f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * (10f + 12f * app.Spin01));
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, _reqTicks), 0f, 1f);
            EffectDrawing.DrawAphelionChargeVfx(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                IsGammaBurst,
                app.Spin01,
                app.RecalledCountForBurst,
                _seed,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        return false;
    }
}
