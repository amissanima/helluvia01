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
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Базовый ЛКМ-болт арбалета Blightcoil: при попадании в подсвеченное место на боссе заполняет шкалу Инъекции!
/// </summary>
public sealed class BlightcoilInjectorBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 10;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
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
            Lighting.AddLight(Projectile.Center, new Vector3(0.72f, 0.10f, 0.22f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (Projectile.owner == Main.myPlayer && owner.active && owner.TryGetModPlayer(out BlightcoilPlayer bp))
        {
            BlightcoilProfile cfg = Profile?.Blightcoil ?? new BlightcoilProfile();
            bp.CheckAndConsumeWeakspotHit(target, Projectile.Center, cfg);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawBlightcoilBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Реворкнутый ЛКМ во время Blood Injection арбалета Blightcoil:
/// - Натягивается ровно 0.2 сек (12 тиков, скейл от Attack Speed) прямо на курсор;
/// - Ускоренно расходует заряд Blood Injection во время зарядки и выстрела;
/// - Выстреливает точечным мощнейшим Occult-лазером вперёд СТРОГО ПО 1 ЦЕЛИ (останавливается на первом враге
///   на линии луча) с огромным уроном (+115%, 35% пробития брони)!
/// </summary>
public sealed class BlightcoilBloodLaser : ModProjectile
{
    public override string Texture => Items.Weapons.Blightcoil.AssetPath;

    private int _ticks;
    private int _chargeTicks = 12;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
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
        BlightcoilProfile cfg = prof?.Blightcoil ?? new BlightcoilProfile();
        BlightcoilPlayer bp = owner.GetModPlayer<BlightcoilPlayer>();

        bp.NotifyLaserAttacking(ticks: 3);

        if (!_fired && _ticks == 0)
        {
            _seed = Projectile.identity * 23.7f + 4.1f;
            _chargeTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LaserChargeTicks, prof, isRmb: false, minTicksOverride: 6);
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();

            if (owner.TryGetModPlayer(out RighteousnessPlayer rp))
                rp.NotifyOccultWeaponActivity();

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.20f, Volume = 0.62f }, owner.Center);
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
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        _recoilVisual *= 0.72f;
        Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = anchor + aimDir * (14f - _recoilVisual);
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

        _ticks++;
        if (_ticks >= _chargeTicks)
        {
            FirePinpointSingleTargetLaser(owner, cfg, prof, anchor, aimDir);
            _fired = true;
            _recoveryTicks = 6;
        }
    }

    private void FirePinpointSingleTargetLaser(Player owner, BlightcoilProfile cfg, BowWeaponProfile? prof, Vector2 anchor, Vector2 aimDir)
    {
        Vector2 muzzle = anchor + aimDir * (prof?.MuzzleForwardOffset ?? 28f);
        float maxLen = cfg.LaserLengthPx;
        Vector2 endWorld = muzzle + aimDir * maxLen;
        float hitWidth = MathF.Max(22f, cfg.LaserHitWidthPx);

        NPC? bestTarget = null;
        float bestDist = maxLen;
        Vector2 bestHitPoint = endWorld;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            float col = 0f;
            if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, muzzle, endWorld, hitWidth, ref col))
                continue;

            float projDist = Vector2.Dot(npc.Center - muzzle, aimDir);
            if (projDist < 0f) projDist = 0f;
            if (projDist < bestDist)
            {
                bestDist = projDist;
                bestTarget = npc;
                bestHitPoint = muzzle + aimDir * Math.Clamp(projDist, 18f, maxLen);
            }
        }

        if (bestTarget != null)
        {
            endWorld = bestHitPoint;
            if (Projectile.owner == Main.myPlayer)
            {
                int laserDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (1f + cfg.LaserDamageBonus)));
                int penBonus = (int)MathF.Round(bestTarget.defense * cfg.LaserArmorPenRatio * 0.5f);
                int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = bestTarget.Center.X >= muzzle.X ? 1 : -1;

                owner.ApplyDamageToNPC(
                    bestTarget,
                    laserDmg + penBonus,
                    Projectile.knockBack * 1.15f,
                    hitDir,
                    crit,
                    ModContent.GetInstance<OccultDamageClass>()
                );
            }
        }

        _recoilVisual = 12f;
        if (!owner.mount.Active)
        {
            Vector2 kick = -aimDir * 2.4f;
            if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.05f, Volume = 0.92f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item72 with { Pitch = -0.25f, Volume = 0.85f }, muzzle);
            SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = -0.15f, Volume = 0.72f }, endWorld);

            EffectDrawing.SpawnBlightcoilPinpointBeam(muzzle, endWorld, _aimAngle, bestTarget != null);
            if (bestTarget != null)
                EffectDrawing.SpawnBlightcoilLaserHit(endWorld, _aimAngle);

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 0.94f;
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 6.2f, 11f, 7, 1300f, "BlightPinpoint", owner.HeldItem, sScale);
                if (bestTarget != null)
                    WeaponScreenEffectSystem.TriggerFisheye(owner, endWorld, -0.18f, 0.55f, 0.18f, owner.HeldItem, sScale);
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
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, new Color(255, 196, 206), _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, _chargeTicks), 0f, 1f);
            EffectDrawing.DrawBlightcoilLaserChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, _seed, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}

/// <summary>
/// Базовый ЛКМ-холдаут арбалета Blightcoil (вне Инъекции: 1.8с зарядка -> болт-инъектор).
/// </summary>
public sealed class BlightcoilHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Blightcoil.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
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
        BlightcoilProfile cfg = prof?.Blightcoil ?? new BlightcoilProfile();

        if (!_fired && _ticks == 0)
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
            {
                owner.itemTime = 0;
                owner.itemAnimation = 0;
                Projectile.Kill();
            }
            return;
        }

        _ticks++;
        if (!Main.dedServ && _ticks % 4 == 0)
        {
            Vector2 mz = Projectile.Center + aimDir * 28f;
            Vector2 off = Main.rand.NextVector2CircularEdge(48f, 48f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.BlightcoilBloodDropParticle : EffectDrawing.BlightcoilBloodNeedleParticle,
                mz + off,
                -off * 0.14f,
                scaleMult: Main.rand.NextFloat(0.55f, 1.10f),
                lifetimeOverride: 10
            );
        }
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 28f;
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
                        aimDir * cfg.BoltSpeed,
                        ModContent.ProjectileType<BlightcoilInjectorBolt>(),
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
                Vector2 kick = -aimDir * 2.2f;
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.20f, Volume = 0.90f }, muzzle);
                SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = 0.15f, Volume = 0.65f }, muzzle);
                EffectDrawing.SpawnBlightcoilLmbMuzzle(muzzle, _aimAngle);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 4.4f, 10f, 7, 1000f, "BlightLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 0.94f);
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
        BlightcoilProfile cfg = prof?.Blightcoil ?? new BlightcoilProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * 0.90f, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawBlightcoilLmbChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, Projectile.identity * 13.7f, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}
