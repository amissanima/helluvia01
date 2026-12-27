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
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Холдаут мортирного арбалета Pyroclast:
/// - ЛКМ (ai0 == 0): 1.2 сек (72 тика) зарядки -> тратит 24 маны + 1 болт -> мощный параболический магма-фаербол (400px);
/// - ПКМ (ai0 == 1): 3.0 сек (180 тиков) зарядки -> тратит 105 маны + запускает КД 10с ->
///   без задержки выбрасывает 3 таких снаряда с паузой 0.5 сек (взрыв 200px, урон -25%)!
/// </summary>
public sealed class PyroclastHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Pyroclast.AssetPath;

    private int _ticks;
    private bool _inVolley;
    private int _volleyTimer;
    private int _shotsFired;
    private bool _finished;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;
    private float _seed;

    private bool IsRmbSalvo => Projectile.ai[0] > 0.5f;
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
        PyroclastProfile cfg = prof?.Pyroclast ?? new PyroclastProfile();
        int requiredCharge = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbSalvo ? cfg.RmbChargeTicks : cfg.LmbChargeTicks, prof, isRmb: IsRmbSalvo); // 180 (3.0s) / 72 (1.2s)

        if (_ticks == 0)
        {
            _seed = Projectile.identity * 25.3f + 3.7f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item20 with { Pitch = IsRmbSalvo ? -0.45f : -0.15f, Volume = 0.72f }, owner.Center);
        }

        if (!_finished && owner.whoAmI == Main.myPlayer)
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

        _recoilVisual *= 0.75f;
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_finished)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        // Фаза тройного залпа ПКМ (3 снаряда с паузой 0.5с = 30 тиков, без доп. зарядки!)
        if (_inVolley)
        {
            if (_volleyTimer <= 0)
            {
                bool fired = LaunchFireball(owner, cfg, prof, isRmbReduced: true);
                _shotsFired++;
                if (!fired || _shotsFired >= cfg.RmbVolleyCount)
                {
                    _finished = true;
                    _recoveryTicks = 10;
                    return;
                }
                _volleyTimer = Math.Max(10, cfg.RmbShotPauseTicks); // 30 тиков = 0.5 сек!
            }
            else
            {
                _volleyTimer--;
            }
            return;
        }

        bool buttonHeld = owner.whoAmI == Main.myPlayer
            ? (IsRmbSalvo ? Main.mouseRight : (Main.mouseLeft || owner.channel))
            : owner.channel;

        _ticks++;
        float c01 = Math.Clamp(_ticks / (float)Math.Max(1, requiredCharge), 0f, 1f);

        if (!Main.dedServ)
        {
            Vector2 muzzle = Projectile.Center + aimDir * 30f;
            Lighting.AddLight(muzzle, new Vector3(1.25f, 0.42f, 0.12f) * (0.4f + 0.8f * c01));

            if (_ticks % 24 == 0 && _ticks < requiredCharge)
                SoundEngine.PlaySound(SoundID.Item34 with { Pitch = -0.35f + 0.55f * c01, Volume = 0.55f }, muzzle);

            if (_ticks % 3 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(54f, 54f);
                ParticleSystem.Spawn(
                    EffectDrawing.TartarusEmberParticle,
                    muzzle + off,
                    -off * 0.12f,
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: 10
                );
            }
        }

        if (_ticks >= requiredCharge)
        {
            if (IsRmbSalvo)
            {
                // Списываем много маны (105 MP) и ставим КД 10с при запуске тройного залпа!
                if (owner.whoAmI == Main.myPlayer)
                {
                    if (!owner.CheckMana(cfg.RmbManaCost, pay: true))
                    {
                        Projectile.Kill();
                        return;
                    }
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
                        readyColor: new Color(255, 168, 72),
                        readySound: SoundID.Item20 with { Pitch = 0.15f, Volume = 0.78f }
                    );
                }

                _inVolley = true;
                _volleyTimer = 0; // Первый снаряд вылетает сразу!
                return;
            }
            else
            {
                if (owner.whoAmI == Main.myPlayer)
                {
                    if (!owner.CheckMana(cfg.LmbManaCost, pay: true))
                    {
                        Projectile.Kill();
                        return;
                    }
                    owner.manaRegenDelay = (int)owner.maxRegenDelay;
                }

                LaunchFireball(owner, cfg, prof, isRmbReduced: false);
                _finished = true;
                _recoveryTicks = 10;
                return;
            }
        }

        if (!buttonHeld)
            Projectile.Kill();
    }

    private bool LaunchFireball(Player owner, PyroclastProfile cfg, BowWeaponProfile? prof, bool isRmbReduced)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Vector2 muzzle = playerAnchor + aimDir * (prof?.MuzzleForwardOffset ?? 30f);

        if (owner.whoAmI == Main.myPlayer)
        {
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
                return false;

            if (isRmbReduced)
                finalDamage = Math.Max(1, (int)MathF.Round(finalDamage * cfg.RmbDamageMultiplier));

            // Мощная параболическая траектория (подъём вверх + сильная гравитация 0.42f!)
            Vector2 launchVel = aimDir * cfg.FireballLaunchSpeed;
            launchVel.Y -= cfg.FireballUpwardLoft;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                launchVel,
                ModContent.ProjectileType<PyroclastMagmaFireball>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: isRmbReduced ? 1f : 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 12f;
        if (!owner.mount.Active)
        {
            Vector2 kick = -aimDir * 2.4f;
            if (owner.velocity.Y == 0f && kick.Y > 0f)
                kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item73 with { Pitch = isRmbReduced ? 0.05f : -0.20f, Volume = 0.92f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.55f }, muzzle);

            EffectDrawing.SpawnPyroclastMuzzleShockwave(muzzle, _aimAngle, isRmbReduced);
            EffectDrawing.SpawnParallaxNeedleWave(
                muzzle, 14, 9f, 28f,
                new Color(255, 102, 22), new Color(255, 232, 138), 0.89f, 7, 15, 0.95f,
                coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 1.0f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, muzzle, 10, 3f, 12f, 0.85f, 1.55f);

            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 4.8f, 10f, 8, 1000f, "PyroclastRecoil", owner.HeldItem, prof?.ScreenEffectScale ?? 1f);
        }

        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        PyroclastProfile cfg = prof?.Pyroclast ?? new PyroclastProfile();
        int req = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbSalvo ? cfg.RmbChargeTicks : cfg.LmbChargeTicks, prof, isRmb: IsRmbSalvo);

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_finished && !_inVolley)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, req), 0f, 1f);
            EffectDrawing.DrawPyroclastChargeVfx(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                IsRmbSalvo,
                cfg.RmbVolleyCount,
                _seed,
                Main.GameViewMatrix.TransformationMatrix
            );
        }
        else if (_inVolley && !_finished)
        {
            int rem = Math.Max(0, cfg.RmbVolleyCount - _shotsFired);
            if (rem > 0)
            {
                EffectDrawing.DrawPyroclastChargeVfx(
                    Main.spriteBatch,
                    Projectile.Center,
                    _aimAngle,
                    1f,
                    isRmbSalvo: true,
                    volleyShotsRemaining: rem,
                    _seed,
                    Main.GameViewMatrix.TransformationMatrix
                );
            }
        }

        return false;
    }
}
