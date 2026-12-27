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
/// Холдаут базового арбалета (Arbalest и наследники CustomCrossbowWeapon):
/// - ai0 == 0: ЛКМ долгое натяжение -> сверхбыстрый разовый болт;
/// - ai0 == 1: ПКМ 4.0с подготовка Тройного Залпа -> сохраняет заряд В ЭТОМ КОНКРЕТНОМ ЭКЗЕМПЛЯРЕ арбалета!
/// - ai0 == 2: ПКМ мгновенная активация уже сохранённого Тройного Залпа (3 болта с телеграфом каждые 0.5с)!
/// </summary>
public sealed class CrossbowHoldout : ModProjectile
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WoodenBow}";

    private int _ticks;
    private bool _finished;
    private int _recoveryTicks;
    private int _volleyFired;
    private int _volleyTimer;
    private float _aimAngle;
    private float _recoilVisual;
    private Item? _boundItemInstance;

    private int Mode => (int)MathF.Round(Projectile.ai[0]); // 0 = LMB, 1 = Precharge, 2 = Fire Volley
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
        CrossbowProfile cfg = prof?.Crossbow ?? new CrossbowProfile();

        if (_ticks == 0 && _boundItemInstance == null)
        {
            _boundItemInstance = owner.HeldItem;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Unlock with { Pitch = Mode == 1 ? -0.20f : 0.10f, Volume = 0.62f }, owner.Center);

            if (Mode == 2 && owner.whoAmI == Main.myPlayer)
            {
                // Списываем индивидуальный заряд именно этого экземпляра Arbalest!
                owner.GetModPlayer<CrossbowPlayer>().ConsumeBurstPrecharge(_boundItemInstance);
                _volleyTimer = Math.Max(10, cfg.RmbIntervalTicks);
            }
        }

        // Если игрок переключился на другой слот (даже другой Arbalest!) — прерываем текущий холдаут
        if (_boundItemInstance != null && !ReferenceEquals(owner.HeldItem, _boundItemInstance))
        {
            Projectile.Kill();
            return;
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

        _recoilVisual *= 0.72f;
        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_finished)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        if (Mode == 2)
        {
            // Мгновенная серия из 3 болтов с телеграфом каждые 0.5 сек!
            _volleyTimer--;
            if (_volleyTimer <= 0)
            {
                bool fired = FireBolt(owner, cfg, prof, cfg.RmbShotDamageMultiplier);
                _volleyFired++;
                if (!fired || _volleyFired >= cfg.RmbVolleyShots)
                {
                    _finished = true;
                    _recoveryTicks = 8;
                    return;
                }
                _volleyTimer = Math.Max(10, cfg.RmbIntervalTicks);
            }
            return;
        }

        bool held = Mode == 1
            ? (owner.whoAmI == Main.myPlayer && Main.mouseRight)
            : (owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel);

        _ticks++;
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Mode == 1 ? cfg.RmbPrechargeTicks : cfg.LmbDrawTicks, prof, isRmb: Mode == 1);

        if (!Main.dedServ && _ticks % 24 == 0 && _ticks < reqTicks)
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.20f + 0.50f * (_ticks / (float)reqTicks), Volume = 0.55f }, Projectile.Center);

        if (_ticks >= reqTicks)
        {
            if (Mode == 1)
            {
                // Сохраняем заряд СТРОГО в этом конкретном экземпляре Arbalest!
                if (owner.whoAmI == Main.myPlayer && _boundItemInstance != null)
                {
                    CrossbowPlayer cp = owner.GetModPlayer<CrossbowPlayer>();
                    cp.SetBurstPrecharged(_boundItemInstance, true);
                    cp.RequireRmbReleaseBeforeVolley = true;
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.35f, Volume = 0.80f }, owner.Center);
                    if (owner.whoAmI == Main.myPlayer)
                        CombatText.NewText(owner.Hitbox, new Color(255, 224, 118), "TRIPLE VOLLEY LOADED!", dramatic: false);
                }

                _finished = true;
                _recoveryTicks = 4;
                return;
            }
            else
            {
                FireBolt(owner, cfg, prof, cfg.LmbDamageMultiplier);
                _finished = true;
                _recoveryTicks = 8;
                return;
            }
        }

        if (!held)
            Projectile.Kill();
    }

    private bool FireBolt(Player owner, CrossbowProfile cfg, BowWeaponProfile? prof, float damageMult)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 28f);

        if (owner.whoAmI == Main.myPlayer)
        {
            int projToShoot = ProjectileID.WoodenArrowFriendly;
            float speed = cfg.BoltBaseSpeed;
            int finalDamage = Projectile.damage;
            float finalKb = Projectile.knockBack;

            CrossbowPlayer cbPlayer = owner.GetModPlayer<CrossbowPlayer>();
            bool foundAmmo;
            cbPlayer.AllowBoltConsumptionNow = true;
            try
            {
                foundAmmo = owner.PickAmmo(
                    owner.HeldItem,
                    out projToShoot,
                    out float ammoSpeed,
                    out int pickedDamage,
                    out float pickedKb,
                    out _,
                    dontConsume: false
                );
                if (foundAmmo)
                {
                    finalDamage = Math.Max(1, (int)MathF.Round(pickedDamage * damageMult));
                    finalKb = pickedKb;
                    speed = MathF.Max(cfg.BoltBaseSpeed, ammoSpeed);
                }
            }
            finally
            {
                cbPlayer.AllowBoltConsumptionNow = false;
            }

            if (!foundAmmo)
                return false;

            int resolvedProj = prof != null ? prof.ResolveProjectileType(projToShoot) : projToShoot;
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * speed,
                resolvedProj,
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 10f;
        if (!owner.mount.Active && cfg.PlayerRecoilKick > 0.05f)
        {
            Vector2 kick = -aimDir * cfg.PlayerRecoilKick;
            if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.18f, Volume = 0.88f }, muzzle);
            EffectDrawing.SpawnParallaxNeedleWave(
                muzzle, cfg.SmallNeedleScatterCount, 8f, 24f,
                prof?.PrimaryColor ?? new Color(255, 206, 118), Color.White, 0.89f, 6, 13, 0.82f
            );
            if (owner.whoAmI == Main.myPlayer && cfg.SubtleCameraShake > 0.1f)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, cfg.SubtleCameraShake, 8f, 5, 800f, "CrossbowShot", owner.HeldItem, prof?.ScreenEffectScale ?? 0.8f);
        }

        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        CrossbowProfile cfg = prof?.Crossbow ?? new CrossbowProfile();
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

        if (!_finished)
        {
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
            Vector2 muzzle = screenPos + _aimAngle.ToRotationVector2() * 26f;

            if (Mode == 2)
            {
                float t = 1f - Math.Clamp(_volleyTimer / (float)Math.Max(1, cfg.RmbIntervalTicks), 0f, 1f);
                Main.spriteBatch.Draw(ribbon, muzzle, null, EffectDrawing.Emission(new Color(255, 214, 108), 0.35f + 0.55f * t), _aimAngle, ribOrig, new Vector2(420f / ribbon.Width, MathHelper.Lerp(5f, 1.4f, t) / ribbon.Height), SpriteEffects.None, 0f);
            }
            else
            {
                int req = BowChargeSpeedSystem.ResolveChargeTicks(owner, Mode == 1 ? cfg.RmbPrechargeTicks : cfg.LmbDrawTicks, prof, isRmb: Mode == 1);
                float c01 = Math.Clamp(_ticks / (float)Math.Max(1, req), 0f, 1f);
                Color barCol = Mode == 1 ? new Color(255, 214, 96) : (prof?.PrimaryColor ?? new Color(216, 228, 255));
                Vector2 barPos = screenPos + new Vector2(-18f, 30f);
                Main.spriteBatch.Draw(ribbon, barPos, null, EffectDrawing.Surface(new Color(14, 14, 20), 0.85f), 0f, ribOrig, new Vector2(36f / ribbon.Width, 5.0f / ribbon.Height), SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(ribbon, barPos, null, EffectDrawing.Emission(barCol, 0.95f), 0f, ribOrig, new Vector2((36f * c01) / ribbon.Width, 2.4f / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        return false;
    }
}
