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
/// Тяжёлый медленный кроваво-костный крест-якорь (ПКМ Ossiarch):
/// - Увесистая баллистика (+0.36f гравитация/тик, инерционное вращение — ощущается как бросок настоящего якоря!);
/// - При попадании во врага впивается в него и привязывает игрока кинетической оккультной цепью через OssiarchChainPlayer!
/// </summary>
public sealed class OssiarchAnchorCross : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool _embedded;
    private int _pinnedNpc = -1;
    private float _spinRot;
    private float _seed;
    private bool _init;

    public bool IsEmbedded => _embedded;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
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
        Projectile.ignoreWater = false;
        Projectile.extraUpdates = 0; // Намеренно медленный, тяжёлый, увесистый полёт якоря!
    }

    public override bool? CanDamage() => !_embedded;

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 21.7f + 3.3f;
            _spinRot = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
        }

        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        OssiarchProfile cfg = Profile?.Ossiarch ?? new OssiarchProfile();

        if (!_embedded)
        {
            // Очень тяжёлая баллистика и инерционное вращение якоря!
            Projectile.velocity.Y = MathF.Min(22f, Projectile.velocity.Y + cfg.AnchorGravityPerTick);
            Projectile.velocity.X *= 0.994f;
            _spinRot += (Projectile.velocity.X >= 0f ? 1f : -1f) * MathHelper.Clamp(Projectile.velocity.Length() * 0.015f, 0.08f, 0.24f);

            // Если улетел слишком далеко от игрока — обрываем
            if (Vector2.DistanceSquared(owner.Center, Projectile.Center) > cfg.MaxRopeLengthPx * cfg.MaxRopeLengthPx * 1.45f)
            {
                Projectile.Kill();
                return;
            }

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(1.05f, 0.14f, 0.28f));
                if (Main.rand.NextBool(2))
                {
                    ParticleSystem.Spawn(
                        EffectDrawing.OssiarchBloodSparkParticle,
                        Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                        -Projectile.velocity * 0.15f,
                        scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                        lifetimeOverride: 14
                    );
                }
            }
            return;
        }

        // Вбитый в босса якорь держится пока активна цепь в OssiarchChainPlayer!
        if (!owner.TryGetModPlayer(out OssiarchChainPlayer ocp) || !ocp.IsTethered || ocp.TetherNpcIndex != _pinnedNpc
            || !ocp.TryGetTetherAnchorWorld(out _, out Vector2 anchorWorld))
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 60;
        Projectile.velocity = Vector2.Zero;
        Projectile.Center = anchorWorld;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_embedded)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        _embedded = true;
        _pinnedNpc = target.whoAmI;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 60;

        if (owner.TryGetModPlayer(out OssiarchChainPlayer ocp))
            ocp.AttachToNpc(target, Projectile.Center, Projectile.whoAmI);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 0.96f }, target.Center);
            SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.35f, Volume = 0.92f }, target.Center);
            EffectDrawing.SpawnOssiarchAnchorEmbed(Projectile.Center, _spinRot);

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = Profile?.ScreenEffectScale ?? 0.98f;
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, Projectile.Center, ticks: 2, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, Projectile.Center, -0.30f, 0.78f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, Projectile.Center, Vector2.Zero, 7.8f, 11f, 9, 1400f, "OssiarchAnchor", owner.HeldItem, sScale);
            }
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Dig with { Pitch = -0.35f, Volume = 0.85f }, Projectile.Center);
            EffectDrawing.SpawnOssiarchChainBreak(Projectile.Center, Main.player[Projectile.owner].MountedCenter);
        }
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        float tens = _embedded && owner.active && owner.TryGetModPlayer(out OssiarchChainPlayer ocp) ? ocp.Tension01 : 0f;
        EffectDrawing.DrawOssiarchAnchorCross(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            _spinRot,
            _embedded,
            tens,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Костяное копьё арбалета Ossiarch (ЛКМ):
/// чем ближе игрок к цели в момент попадания — тем выше урон, вплоть до +75%!
/// </summary>
public sealed class OssiarchBoneSpear : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private float _seed;
    private bool _init;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 19.3f + 2.7f;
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
            Lighting.AddLight(Projectile.Center, new Vector3(1.10f, 0.16f, 0.30f));
            if (Main.rand.NextBool(3))
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.OssiarchBloodSparkParticle : EffectDrawing.OssiarchEctoSparkParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                    -Projectile.velocity * 0.12f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 11
                );
            }
        }
    }

    private float EvaluateProximityBonus01(Player owner, NPC target, OssiarchProfile cfg)
    {
        float dist = Vector2.Distance(owner.Center, target.Center);
        float span = MathF.Max(40f, cfg.CloseBonusZeroDistPx - cfg.CloseBonusFullDistPx);
        return Math.Clamp(1f - (dist - cfg.CloseBonusFullDistPx) / span, 0f, 1f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        OssiarchProfile cfg = Profile?.Ossiarch ?? new OssiarchProfile();
        float prox01 = EvaluateProximityBonus01(owner, target, cfg);
        // Чем ближе игрок к существу — тем выше урон, вплоть до +75%!
        modifiers.FinalDamage *= 1f + cfg.MaxCloseBonus * prox01;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        OssiarchProfile cfg = Profile?.Ossiarch ?? new OssiarchProfile();
        float prox01 = owner.active ? EvaluateProximityBonus01(owner, target, cfg) : 0f;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f + 0.35f * prox01, Volume = 0.85f }, target.Center);
            EffectDrawing.SpawnOssiarchSpearImpact(target.Center, Projectile.rotation, prox01);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawOssiarchBoneSpear(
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
/// ЛКМ-холдаут арбалета Ossiarch: 0.65 сек (39 тиков) заряд -> мощное костяное копьё с бонусом до +75% вблизи!
/// </summary>
public sealed class OssiarchHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Ossiarch.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;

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
        OssiarchProfile cfg = prof?.Ossiarch ?? new OssiarchProfile();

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

        _recoilVisual *= 0.72f;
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

        _ticks++;
        if (!Main.dedServ && _ticks % 4 == 0)
        {
            Vector2 mz = Projectile.Center + aimDir * 28f;
            Vector2 off = Main.rand.NextVector2CircularEdge(48f, 48f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.OssiarchBloodSparkParticle : EffectDrawing.OssiarchEctoSparkParticle,
                mz + off,
                -off * 0.14f,
                scaleMult: Main.rand.NextFloat(0.55f, 1.12f),
                lifetimeOverride: 10
            );
        }

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 30f;
            if (owner.whoAmI == Main.myPlayer)
            {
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
                        aimDir * cfg.SpearSpeed,
                        ModContent.ProjectileType<OssiarchBoneSpear>(),
                        finalDmg,
                        finalKb,
                        owner.whoAmI,
                        ai0: 0f,
                        ai1: 0f,
                        ai2: SourceItemType
                    );
                }
            }

            _recoilVisual = 11f;
            if (!owner.mount.Active && !owner.GetModPlayer<OssiarchChainPlayer>().IsTethered)
            {
                Vector2 kick = -aimDir * 2.5f;
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.35f, Volume = 0.92f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.10f, Volume = 0.78f }, muzzle);
                EffectDrawing.SpawnOssiarchSpearMuzzle(muzzle, _aimAngle, isAnchorThrow: false);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 4.6f, 10f, 7, 1050f, "OssiarchSpear", owner.HeldItem, prof?.ScreenEffectScale ?? 0.98f);
            }

            _fired = true;
            _recoveryTicks = 6;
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
        OssiarchProfile cfg = prof?.Ossiarch ?? new OssiarchProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.41f;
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
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawOssiarchChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, Projectile.identity * 17.3f, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}
