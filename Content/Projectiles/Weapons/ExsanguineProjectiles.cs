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
/// Кровавый копьё-болт арбалета Exsanguine (ai[0] = фактор потерянного HP 0..1 на момент выстрела):
/// чем ниже HP игрока, тем мощнее урон, толще разрез и сильнее импакт; при <= 12% HP — 100% КРИТ и 45% пробитие брони!
/// </summary>
public sealed class ExsanguineBloodBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private float _seed;
    private bool _init;
    private Vector2 _prevCenter;
    private bool _hasPrevCenter;

    private float MissingHp01 => Math.Clamp(Projectile.ai[0], 0f, 1f);
    private bool IsLethalLowHp => Projectile.ai[1] > 0.5f;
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
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (projHitbox.Intersects(targetHitbox))
            return true;
        if (_hasPrevCenter)
        {
            float w = MathF.Max(24f, MathF.Max(projHitbox.Width, projHitbox.Height));
            if (SweptCollisionHelper.CheckSegmentHitbox(_prevCenter, Projectile.Center, w, targetHitbox))
                return true;
        }
        return false;
    }

    public override void AI()
    {
        _prevCenter = Projectile.Center;
        _hasPrevCenter = true;

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 23.1f + 5.7f;
            if (IsLethalLowHp)
            {
                Vector2 oldC = Projectile.Center;
                Projectile.width = 22;
                Projectile.height = 22;
                Projectile.Center = oldC;
                Projectile.penetrate = 6;
                Projectile.extraUpdates = 3;
            }
            else if (MissingHp01 > 0.50f)
            {
                Projectile.penetrate = 4;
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
            Lighting.AddLight(Projectile.Center, new Vector3(1.15f + 0.45f * MissingHp01, 0.14f, 0.24f));
            if (Main.rand.NextBool(IsLethalLowHp ? 1 : 3))
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.ExsanguineBloodSparkParticle : EffectDrawing.ExsanguineArterialNeedleParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    -Projectile.velocity * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.60f, 1.10f + 0.50f * MissingHp01),
                    lifetimeOverride: 12
                );
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsLethalLowHp)
        {
            ExsanguineProfile cfg = Profile?.Exsanguine ?? new ExsanguineProfile();
            modifiers.SetCrit(); // 100% КРИТ при <= 12% HP!
            modifiers.ScalingArmorPenetration += cfg.LowHpArmorPenRatio; // 45% пробитие брони!
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnExsanguineHit(target.Center, Projectile.rotation, MissingHp01);
            if (IsLethalLowHp && Projectile.owner == Main.myPlayer)
            {
                Player owner = Main.player[Projectile.owner];
                if (owner.active)
                {
                    float sScale = Profile?.ScreenEffectScale ?? 0.98f;
                    WeaponScreenEffectSystem.TriggerImpactFrame(owner, target.Center, ticks: 2, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: sScale);
                    WeaponScreenEffectSystem.TriggerFisheye(owner, target.Center, -0.34f, 0.84f, 0.15f, owner.HeldItem, sScale);
                    WeaponScreenEffectSystem.TriggerPixelSort(owner, target.Center, 0.62f, 0f, 0.10f, 0.22f, 0.15f, owner.HeldItem, sScale);
                    WeaponScreenEffectSystem.AddCameraPunch(owner, target.Center, Vector2.Zero, 9.8f, 11f, 9, 1550f, "ExsanguineCrit", owner.HeldItem, sScale);
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawExsanguineBloodBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            MissingHp01,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ЛКМ-холдаут арбалета Exsanguine:
/// время зарядки динамически растёт при падении HP (0.55с при 100% HP -> 3.50с = 210 тиков при <= 10% HP)!
/// </summary>
public sealed class ExsanguineHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Exsanguine.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;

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
        ExsanguineProfile cfg = prof?.Exsanguine ?? new ExsanguineProfile();

        // Требуемое время зарядки динамически зависит от текущего HP игрока (до 3.50с при <= 10% HP)!
        int reqTicks = ExsanguinePlayer.GetChargeTicksForPlayer(owner, cfg, prof);
        float missing01 = ExsanguinePlayer.GetMissingHpFactor(owner);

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

        // Нарастающее сердцебиение и втягивание крови на долгой зарядке при низком HP!
        if (!Main.dedServ)
        {
            int beatEvery = missing01 > 0.70f ? 18 : 28;
            if (_ticks % beatEvery == 1)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.55f + 0.35f * (_ticks / (float)Math.Max(1, reqTicks)), Volume = 0.45f + 0.35f * missing01 }, Projectile.Center);

            if (_ticks % (missing01 > 0.65f ? 2 : 4) == 0)
            {
                Vector2 mz = Projectile.Center + aimDir * 30f;
                Vector2 off = Main.rand.NextVector2CircularEdge(48f + 34f * missing01, 48f + 34f * missingHpOrZero(missing01));
                ParticleSystem.Spawn(
                    EffectDrawing.ExsanguineBloodSparkParticle,
                    mz + off,
                    -off * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f + 0.45f * missing01),
                    lifetimeOverride: 10
                );
            }
        }

        if (_ticks >= reqTicks)
        {
            Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * 30f;
            bool lethal = ExsanguinePlayer.IsAtLethalThreshold(owner, cfg);

            if (owner.whoAmI == Main.myPlayer)
            {
                int finalDmg = Math.Max(1, owner.GetWeaponDamage(owner.HeldItem));
                float finalKb = owner.GetWeaponKnockback(owner.HeldItem);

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
                        aimDir * (cfg.BoltSpeed * (1f + 0.12f * missing01)),
                        ModContent.ProjectileType<ExsanguineBloodBolt>(),
                        finalDmg,
                        finalKb * (1f + 0.65f * missing01),
                        owner.whoAmI,
                        ai0: missing01,
                        ai1: lethal ? 1f : 0f,
                        ai2: SourceItemType
                    );
                }
            }

            if (!owner.mount.Active)
            {
                Vector2 kick = -aimDir * (1.8f + 3.4f * missing01);
                if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
                owner.velocity += kick;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.35f * missing01, Volume = 0.92f }, muzzle);
                if (missing01 > 0.50f)
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.25f, Volume = 0.85f + 0.15f * missing01 }, muzzle);
                EffectDrawing.SpawnExsanguineMuzzle(muzzle, _aimAngle, missing01);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 3.6f + 6.4f * missing01, 10f, 6 + (int)(4f * missing01), 1300f, "ExsanguineFire", owner.HeldItem, prof?.ScreenEffectScale ?? 0.98f);
            }

            _fired = true;
            _recoveryTicks = 6;
            return;
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        if (!lmbHeld)
            Projectile.Kill();
    }

    private static float missingHpOrZero(float m) => Math.Clamp(m, 0f, 1f);

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        ExsanguineProfile cfg = prof?.Exsanguine ?? new ExsanguineProfile();
        int reqTicks = ExsanguinePlayer.GetChargeTicksForPlayer(owner, cfg, prof);
        float missing01 = ExsanguinePlayer.GetMissingHpFactor(owner);

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.41f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);
        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * (0.75f + 0.25f * missing01), _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawExsanguineChargeVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01, missing01, Projectile.identity * 21.7f, Main.GameViewMatrix.TransformationMatrix);
        }

        return false;
    }
}
