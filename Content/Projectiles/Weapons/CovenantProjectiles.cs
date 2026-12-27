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
/// Святой крест-снаряд арбалета Covenant:
/// - ai[0] == 0: дробный крест ЛКМ (плотная кучность в начале -> нарастающий широкий разброс по мере полёта, ai[1] = угловой индекс дробинки -1..+1);
/// - ai[0] > 0.5f: ОГРОМНЫЙ святой крест ПКМ (2.2с заряд, 200 MP, 5с КД — тоже ловит ВСЕ баффы кругов!);
/// - Проходя через белые зоны кругов вокруг игрока:
///   * Круг 1: вспышка белым крестом, +50% скорости, +50% урона, пробивание;
///   * Круг 2: Большой святой крест, +150% урона (2.5x базы), 100% КРИТ, -30% скорости;
///   * Круг 3: 100% хоминг!
/// </summary>
public sealed class CovenantHolyCrossBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _init;
    private int _age;
    private int _baseDamage;
    private int _boostTier; // 0..3
    private float _prevDistFromPlayer;
    private bool _checkedCircle1;
    private bool _checkedCircle2;
    private bool _checkedCircle3;
    private Vector2 _launchAxis;

    private bool IsColossalRmb => Projectile.ai[0] > 0.5f;
    private float ShotgunSpreadFactor => Projectile.ai[1]; // -1..+1 для нарастающего разброса дроби!
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 220;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        CovenantProfile cfg = Profile?.Covenant ?? new CovenantProfile();

        if (!_init)
        {
            _init = true;
            _baseDamage = Math.Max(1, Projectile.damage);
            _launchAxis = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            _prevDistFromPlayer = owner.active ? Vector2.Distance(owner.MountedCenter, Projectile.Center) : 0f;

            if (IsColossalRmb)
            {
                Vector2 oldC = Projectile.Center;
                Projectile.width = 36;
                Projectile.height = 36;
                Projectile.Center = oldC;
                Projectile.penetrate = 4;
                Projectile.tileCollide = false;
                Projectile.timeLeft = 260;
            }
        }

        _age++;

        // 1. Дробь ЛКМ: большая кучность в начале (легко завести весь пучок в белую зону!) и сильный разброс к концу полёта!
        if (!IsColossalRmb && _boostTier < 3 && MathF.Abs(ShotgunSpreadFactor) > 0.01f && _age >= 8 && _age <= 54)
        {
            // После прохода первых ~120px пучок постепенно расходится веером!
            float spreadRate = 0.0115f * ShotgunSpreadFactor;
            Projectile.velocity = Projectile.velocity.RotatedBy(spreadRate);
        }

        // 2. Непрерывная проверка пролёта сквозь 1-й, 2-й и 3-й круги (их белые зоны!)
        if (owner.active && !owner.dead && owner.TryGetModPlayer(out CovenantAstrolabePlayer cap) && cap.UnlockedCircles > 0)
        {
            Vector2 fromPlayer = Projectile.Center - owner.MountedCenter;
            float distNow = fromPlayer.Length();
            float angFromPlayer = fromPlayer.ToRotation();

            // Круг 1 (R1 = 74px)
            if (!_checkedCircle1 && cap.UnlockedCircles >= 1 && distNow >= cfg.Circle1RadiusPx - 8f)
            {
                _checkedCircle1 = true;
                if (_prevDistFromPlayer <= cfg.Circle1RadiusPx + 24f && cap.IsAngleInWhiteZone(0, angFromPlayer))
                    ApplyCircle1Boost(cfg);
            }

            // Круг 2 (R2 = 112px) — работает если уже прошёл 1-й круг (или напрямую попал в зону 2-го!)
            if (!_checkedCircle2 && cap.UnlockedCircles >= 2 && distNow >= cfg.Circle2RadiusPx - 8f)
            {
                _checkedCircle2 = true;
                if (_prevDistFromPlayer <= cfg.Circle2RadiusPx + 24f && cap.IsAngleInWhiteZone(1, angFromPlayer))
                    ApplyCircle2Boost(cfg);
            }

            // Круг 3 (R3 = 150px)
            if (!_checkedCircle3 && cap.UnlockedCircles >= 3 && distNow >= cfg.Circle3RadiusPx - 8f)
            {
                _checkedCircle3 = true;
                if (_prevDistFromPlayer <= cfg.Circle3RadiusPx + 24f && cap.IsAngleInWhiteZone(2, angFromPlayer))
                    ApplyCircle3Boost(cfg);
            }

            _prevDistFromPlayer = distNow;
        }

        // 3. Круг 3: 100% сильный хоминг прямо в врага (приоритет боссам)!
        if (_boostTier >= 3)
        {
            NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, cfg.Circle3HomingRangePx);
            if (target != null)
            {
                float spd = MathF.Max(14f, Projectile.velocity.Length());
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Vector2 cur = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Projectile.velocity = Vector2.Lerp(cur, desired, 0.24f).SafeNormalize(desired) * spd;
            }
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
            Lighting.AddLight(Projectile.Center, (_boostTier >= 2 || IsColossalRmb) ? new Vector3(1.32f, 1.24f, 0.78f) : new Vector3(0.95f, 0.84f, 0.42f));
            if ((_boostTier >= 1 || IsColossalRmb) && _age % 3 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.CovenantSolarSparkParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    -Projectile.velocity * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.15f + 0.15f * _boostTier),
                    lifetimeOverride: 12
                );
            }
        }
    }

    private void ApplyCircle1Boost(CovenantProfile cfg)
    {
        if (_boostTier >= 1) return;
        _boostTier = 1;
        // Круг 1: +50% скорости, +50% урона, пробивание врагов!
        Projectile.velocity *= cfg.Circle1SpeedMult;
        Projectile.damage = Math.Max(1, (int)MathF.Round(_baseDamage * cfg.Circle1DamageMult));
        if (Projectile.penetrate > 0) Projectile.penetrate += 3;
        Vector2 c1 = Projectile.Center;
        Projectile.width = Math.Max(Projectile.width, 20);
        Projectile.height = Math.Max(Projectile.height, 20);
        Projectile.Center = c1;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.65f }, Projectile.Center);
            EffectDrawing.SpawnCovenantWhiteZoneFlash(Projectile.Center, Projectile.rotation, newTier: 1);
        }
    }

    private void ApplyCircle2Boost(CovenantProfile cfg)
    {
        if (_boostTier >= 2) return;
        _boostTier = 2;
        // Круг 2: Большой святой крест, +150% урона (2.50x), 100% КРИТ, замедление на 30%!
        Projectile.velocity *= cfg.Circle2SpeedMult;
        Projectile.damage = Math.Max(1, (int)MathF.Round(_baseDamage * cfg.Circle2DamageMult));
        if (Projectile.penetrate > 0) Projectile.penetrate = Math.Max(Projectile.penetrate, 5);
        Vector2 c2 = Projectile.Center;
        Projectile.width = Math.Max(Projectile.width, IsColossalRmb ? 48 : 28);
        Projectile.height = Math.Max(Projectile.height, IsColossalRmb ? 48 : 28);
        Projectile.Center = c2;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = 0.40f, Volume = 0.82f }, Projectile.Center);
            EffectDrawing.SpawnCovenantWhiteZoneFlash(Projectile.Center, Projectile.rotation, newTier: 2);
        }
    }

    private void ApplyCircle3Boost(CovenantProfile cfg)
    {
        if (_boostTier >= 3) return;
        _boostTier = 3;
        // Круг 3: 100% хоминг + обход блоков для гарантированного попадания!
        Projectile.tileCollide = false;
        Projectile.timeLeft = Math.Max(Projectile.timeLeft, 160);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.72f, Volume = 0.88f }, Projectile.Center);
            EffectDrawing.SpawnCovenantWhiteZoneFlash(Projectile.Center, Projectile.rotation, newTier: 3);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_boostTier >= 2)
            modifiers.SetCrit(); // Гарант крита со 2-го круга!
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (Projectile.owner == Main.myPlayer && owner.active && owner.TryGetModPlayer(out CovenantAstrolabePlayer cap))
            cap.NotifyEnemyHitWithBoostTier(_boostTier);

        if (!Main.dedServ)
            EffectDrawing.SpawnCovenantSpearHit(target.Center, Projectile.rotation, _boostTier, IsColossalRmb);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawCovenantHolyCrossProjectile(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _boostTier,
            IsColossalRmb,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Холдаут арбалета Covenant:
/// - ai[0] == 0: ЛКМ (0.50с = 30 тиков -> дробь из 6 святых крестов, плотных в начале и с широким разбросом к концу!);
/// - ai[0] > 0.5f: ПКМ (2.2с = 132 тика -> 200 MP, КД 5с -> ОГРОМНЫЙ святой крест, собирающий все баффы кругов!).
/// </summary>
public sealed class CovenantHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Covenant.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

    private bool IsRmbColossal => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<FaithDamageClass>();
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
        CovenantProfile cfg = prof?.Covenant ?? new CovenantProfile();
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbColossal ? cfg.RmbChargeTicks : cfg.LmbDrawTicks, prof, isRmb: IsRmbColossal);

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
        if (!Main.dedServ && _ticks % (IsRmbColossal ? 3 : 4) == 0)
        {
            Vector2 mz = Projectile.Center + aimDir * 30f;
            Vector2 off = Main.rand.NextVector2CircularEdge(IsRmbColossal ? 68f : 44f, IsRmbColossal ? 68f : 44f);
            ParticleSystem.Spawn(
                EffectDrawing.CovenantSolarSparkParticle,
                mz + off,
                -off * 0.14f,
                scaleMult: Main.rand.NextFloat(0.55f, IsRmbColossal ? 1.45f : 1.05f),
                lifetimeOverride: 10
            );
        }

        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 30f;

            if (owner.whoAmI == Main.myPlayer)
            {
                if (IsRmbColossal)
                {
                    // ПКМ: 200 маны + 5.0с КД -> ОГРОМНЫЙ святой крест!
                    if (!owner.CheckMana(cfg.RmbManaCost, pay: true))
                    {
                        Projectile.Kill();
                        return;
                    }
                    owner.manaRegenDelay = (int)owner.maxRegenDelay;

                    int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(owner, owner.HeldItem, cfg.RmbCooldownTicks, cfg.RmbCooldownKey);
                    owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                        cfg.RmbCooldownKey,
                        resolvedCd,
                        readyLabel: cfg.RmbReadyLabel,
                        readyColor: new Color(255, 238, 152),
                        readySound: SoundID.Item35 with { Pitch = 0.45f, Volume = 0.72f }
                    );

                    int giantDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.RmbDamageMult));
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        muzzle,
                        aimDir * cfg.RmbBaseSpeed,
                        ModContent.ProjectileType<CovenantHolyCrossBolt>(),
                        giantDmg,
                        Projectile.knockBack * 1.65f,
                        owner.whoAmI,
                        ai0: 1f, // Огромный крест ПКМ!
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }
                else
                {
                    // ЛКМ: дробь из 6 святых крестов (плотная кучность в начале, сильный разброс к концу!)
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
                        int count = Math.Max(4, cfg.LmbShotgunCount);
                        int pelletDmg = Math.Max(1, (int)MathF.Round(finalDmg * cfg.LmbShotgunDamageRatio));
                        int boltType = ModContent.ProjectileType<CovenantHolyCrossBolt>();

                        for (int i = 0; i < count; i++)
                        {
                            // -1 .. +1: стартовый угол ОЧЕНЬ кучный (±0.055 рад), чтобы пучок дружно влетал в белую зону,
                            // а дальше ai[1] мягко разводит дробинки в широкий разброс!
                            float norm = count > 1 ? ((i / (float)(count - 1)) * 2f - 1f) : 0f;
                            float initAng = _aimAngle + norm * 0.055f;
                            float spd = cfg.LmbBaseSpeed * (0.94f + 0.12f * (1f - MathF.Abs(norm)));

                            Projectile.NewProjectile(
                                Projectile.GetSource_FromThis(),
                                muzzle,
                                initAng.ToRotationVector2() * spd,
                                boltType,
                                pelletDmg,
                                finalKb * 0.72f,
                                owner.whoAmI,
                                ai0: 0f,
                                ai1: norm,
                                ai2: SourceItemType
                            );
                        }
                    }
                }
            }

            if (!owner.mount.Active)
            {
                Vector2 kick = -aimDir * (IsRmbColossal ? 4.2f : 1.9f);
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = IsRmbColossal ? -0.15f : 0.25f, Volume = 0.90f }, muzzle);
                SoundEngine.PlaySound(IsRmbColossal ? SoundID.Item122 with { Pitch = 0.25f, Volume = 0.95f } : SoundID.Item29 with { Pitch = 0.45f, Volume = 0.65f }, muzzle);
                EffectDrawing.SpawnCovenantMuzzle(muzzle, _aimAngle, IsRmbColossal);
                if (owner.whoAmI == Main.myPlayer)
                {
                    float sScale = prof?.ScreenEffectScale ?? 0.98f;
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, IsRmbColossal ? 7.8f : 4.2f, 10f, IsRmbColossal ? 9 : 6, 1200f, "CovenantFire", owner.HeldItem, sScale);
                    if (IsRmbColossal)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, -0.28f, 0.78f, 0.16f, owner.HeldItem, sScale);
                }
            }

            _fired = true;
            _recoveryTicks = IsRmbColossal ? 8 : 5;
            return;
        }

        bool held = owner.whoAmI == Main.myPlayer
            ? (IsRmbColossal ? Main.mouseRight : (Main.mouseLeft || owner.channel))
            : owner.channel;
        if (!held)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        CovenantProfile cfg = prof?.Covenant ?? new CovenantProfile();
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbColossal ? cfg.RmbChargeTicks : cfg.LmbDrawTicks, prof, isRmb: IsRmbColossal);

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.41f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * 0.95f, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawCovenantChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, IsRmbColossal, Projectile.identity * 19.1f, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}
