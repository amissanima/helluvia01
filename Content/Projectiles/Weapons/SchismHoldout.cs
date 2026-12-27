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
/// Холдаут оккультного арбалета Schism (с поддержкой скейлинга скорости зарядки от Attack Speed!):
/// - Выстрел Чёрным заряжает связку Чёрная -> Красная: следующий Красный крест взрывается при попадании на 150% урона!
/// </summary>
public sealed class SchismHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Schism.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private bool _chargeStanceIsRed;
    private float _aimAngle;
    private float _recoilVisual;
    private float _seed;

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
        SchismProfile cfg = prof?.Schism ?? new SchismProfile();
        SchismStancePlayer ssp = owner.GetModPlayer<SchismStancePlayer>();

        if (_ticks == 0)
        {
            _seed = Projectile.identity * 23.1f + 4.3f;
            _chargeStanceIsRed = ssp.IsRedStance;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = _chargeStanceIsRed ? -0.15f : 0.25f, Volume = 0.55f }, owner.Center);
        }

        if (!_fired && ssp.IsRedStance != _chargeStanceIsRed)
        {
            if (ssp.IsActiveStanceReady())
                _chargeStanceIsRed = ssp.IsRedStance;
            else
            {
                Projectile.Kill();
                return;
            }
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

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;

        _ticks++;
        if (!Main.dedServ && _ticks % 3 == 0)
        {
            Vector2 muzzle = Projectile.Center + aimDir * 28f;
            Vector2 off = Main.rand.NextVector2CircularEdge(42f, 42f);
            ParticleSystem.Spawn(
                _chargeStanceIsRed ? EffectDrawing.SchismCrimsonParticle : EffectDrawing.SchismObsidianParticle,
                muzzle + off,
                -off * 0.14f,
                scaleMult: Main.rand.NextFloat(0.60f, 1.15f),
                lifetimeOverride: 9
            );
        }

        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbChargeTicks, prof, isRmb: false);
        if (_ticks >= reqTicks)
        {
            FireCross(owner, ssp, cfg, prof, _chargeStanceIsRed);
            _fired = true;
            _recoveryTicks = 5;
            return;
        }

        if (!lmbHeld)
            Projectile.Kill();
    }

    private void FireCross(Player owner, SchismStancePlayer ssp, SchismProfile cfg, BowWeaponProfile? prof, bool isRed)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 28f);
        bool blackToRedCombo = false;

        if (owner.whoAmI == Main.myPlayer)
        {
            int finalDamage = owner.GetWeaponDamage(owner.HeldItem);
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

            ssp.StartStanceLmbCooldown(isRed, cfg.StanceLmbCooldownTicks);
            blackToRedCombo = ssp.OnCrossShotAndConsumeCombo(isRed, cfg.BlackToRedPrimeTicks);

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * (isRed ? cfg.BoltSpeed * 1.08f : cfg.BoltSpeed),
                ModContent.ProjectileType<SchismCrossProjectile>(),
                finalDamage,
                isRed ? finalKb * 1.20f : finalKb,
                owner.whoAmI,
                ai0: isRed ? 1f : 0f,
                ai1: blackToRedCombo ? 1f : 0f, // 1f = Выстрел Красным после Чёрного -> взрыв 150% урона!
                ai2: SourceItemType
            );
        }

        _recoilVisual = isRed ? (blackToRedCombo ? 13f : 10.5f) : 8.5f;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(
                isRed
                    ? SoundID.Item74 with { Pitch = blackToRedCombo ? -0.05f : 0.05f, Volume = blackToRedCombo ? 0.96f : 0.85f }
                    : SoundID.Item103 with { Pitch = 0.15f, Volume = 0.82f },
                muzzle
            );
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = isRed ? -0.12f : 0.18f, Volume = 0.72f }, muzzle);

            EffectDrawing.SpawnSchismMuzzleShot(muzzle, _aimAngle, isRed);

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 0.95f;
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, isRed ? (blackToRedCombo ? 6.4f : 5.0f) : 3.6f, 10f, 7, 950f, "SchismCrossFire", owner.HeldItem, sScale);
                if (isRed)
                    WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, blackToRedCombo ? -0.20f : -0.14f, 0.56f, 0.20f, owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        SchismProfile cfg = prof?.Schism ?? new SchismProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.41f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Color stanceTint = _chargeStanceIsRed ? new Color(255, 196, 204) : new Color(224, 232, 255);
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 12f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, stanceTint * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbChargeTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawSchismChargeVfx(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                _chargeStanceIsRed,
                _seed,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        return false;
    }
}
