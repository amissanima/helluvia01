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
/// Управляемый 2-секундный заряд (натяжение) лука God of Lightning:
/// - Нарастающая небольшая тряска экрана + периодический мимолётный PixelSort;
/// - Рисует сам лук, светящуюся тетиву, растущую штормовую стрелу и сине-белые дуги на тетиве;
/// - При отпускании запускает параллаксную молнию GodOfLightningStrike (полный AAA-разряд при 100% зарядке!).
/// </summary>
public sealed class GodOfLightningHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.GodOfLightning.AssetPath;

    private int _chargeTicks;
    private bool _announcedFullCharge;
    private bool _released;
    private float _aimAngle;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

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

        if (_chargeTicks == 0)
        {
            _seed = Projectile.identity * 19.7f + 2.3f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.25f, Volume = 0.65f }, owner.Center);
        }

        BowWeaponProfile? prof = Profile;
        LightningBowChargeProfile cfg = prof?.LightningCharge ?? new LightningBowChargeProfile();
        int fullTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(20, cfg.FullChargeTicks), prof, isRmb: false, minTicksOverride: 16);

        // Обновляем направление прицеливания на курсор
        if (owner.whoAmI == Main.myPlayer)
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

        // Ставим обе руки в красивую позу натяжения лука
        float frontArmRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot - 0.14f * owner.direction);

        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * 14f;
        Projectile.rotation = _aimAngle;

        bool stillChanneling = owner.channel && !owner.noItems && !owner.CCed;
        if (stillChanneling && !_released)
        {
            Projectile.timeLeft = 2;
            _chargeTicks++;
            float charge01 = Math.Clamp(_chargeTicks / (float)fullTicks, 0f, 1f);
            float screenScale = prof?.ScreenEffectScale ?? 1.0f;

            if (!Main.dedServ)
            {
                Vector2 nockWorld = Projectile.Center + aimDir * 12f;
                Lighting.AddLight(nockWorld, new Vector3(0.35f, 0.85f, 1.55f) * (0.45f + 0.95f * charge01));

                // Втягивающиеся искры молнии в точку натяжения
                if (_chargeTicks % (charge01 > 0.65f ? 2 : 3) == 0)
                {
                    float r = MathHelper.Lerp(54f, 96f, charge01);
                    Vector2 offset = Main.rand.NextVector2CircularEdge(r, r);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? EffectDrawing.StormStarParticle : EffectDrawing.StormNeedleParticle,
                        nockWorld + offset,
                        -offset * 0.14f,
                        scaleMult: MathHelper.Lerp(0.65f, 1.35f, charge01),
                        lifetimeOverride: 10
                    );
                }

                // Нарастающая небольшая тряска экрана во время 2с натяжения (масштабируется WeaponScreenEffectSystem!)
                if (owner.whoAmI == Main.myPlayer && _chargeTicks % 6 == 0 && charge01 > 0.12f)
                {
                    float shake = cfg.MaxChargeShakeStrength * MathF.Pow(charge01, 1.55f);
                    WeaponScreenEffectSystem.AddCameraPunch(
                        owner,
                        playerAnchor,
                        Main.rand.NextVector2CircularEdge(1f, 1f),
                        strength: shake,
                        vibrationCycles: 12f,
                        frames: 6,
                        distanceFalloff: 800f,
                        uniqueId: "GodOfLightningChargeShake",
                        item: owner.HeldItem,
                        weaponBaseScale: screenScale
                    );
                }

                // Периодический мимолётный PixelSort по мере приближения к полному заряду
                int sortInterval = Math.Max(10, cfg.ChargePixelSortIntervalTicks - (int)(charge01 * 10f));
                if (owner.whoAmI == Main.myPlayer && _chargeTicks >= 18 && _chargeTicks % sortInterval == 0)
                {
                    WeaponScreenEffectSystem.TriggerPixelSort(
                        owner,
                        nockWorld,
                        strength: MathHelper.Lerp(0.18f, 0.44f, charge01),
                        angle: _aimAngle + Main.rand.NextFloat(-0.22f, 0.22f),
                        threshold: 0.16f,
                        streakLength: MathHelper.Lerp(0.08f, 0.18f, charge01),
                        decay: 0.34f,
                        item: owner.HeldItem,
                        weaponBaseScale: screenScale
                    );
                    SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.25f + 0.55f * charge01, Volume = 0.36f + 0.28f * charge01 }, nockWorld);
                }

                // Момент достижения 100% (2.0 секунды!) — яркий сигнал готовности
                if (!_announcedFullCharge && _chargeTicks >= fullTicks)
                {
                    _announcedFullCharge = true;
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.48f, Volume = 0.90f }, nockWorld);
                    SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.65f, Volume = 0.85f }, nockWorld);

                    EffectDrawing.SpawnParallaxNeedleWave(
                        nockWorld,
                        count: 22,
                        minSpeed: 10f,
                        maxSpeed: 28f,
                        glowColor: new Color(64, 186, 255),
                        coreColor: Color.White,
                        drag: 0.89f,
                        minLife: 8,
                        maxLife: 16,
                        lengthScale: 1.25f
                    );
                    ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, nockWorld, 10, 3f, 10f, 1.15f, 1.9f);
                    WeaponScreenEffectSystem.TriggerFisheye(owner, nockWorld, strength: 0.18f, radius: 0.46f, decay: 0.22f, item: owner.HeldItem, weaponBaseScale: screenScale);
                }
            }
        }
        else if (!_released)
        {
            _released = true;
            ReleaseShot(owner, cfg, fullTicks);
            Projectile.Kill();
        }
    }

    private void ReleaseShot(Player owner, LightningBowChargeProfile cfg, int fullTicks)
    {
        float charge01 = Math.Clamp(_chargeTicks / (float)fullTicks, 0f, 1f);
        if (charge01 < 0.20f)
            return;

        bool isFullCharge = _chargeTicks >= fullTicks;
        float dmgMult = isFullCharge
            ? cfg.FullChargeDamageMultiplier
            : MathHelper.Lerp(0.45f, 1.35f, charge01);
        int finalDamage = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));

        if (owner.whoAmI == Main.myPlayer)
        {
            Vector2 cursorWorld = Main.MouseWorld;
            Vector2 muzzleWorld = Projectile.Center + _aimAngle.ToRotationVector2() * 14f;
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzleWorld,
                _aimAngle.ToRotationVector2(),
                ModContent.ProjectileType<GodOfLightningStrike>(),
                finalDamage,
                Projectile.knockBack * (isFullCharge ? 1.45f : 0.9f),
                owner.whoAmI,
                ai0: cursorWorld.X,
                ai1: cursorWorld.Y,
                ai2: isFullCharge ? SourceItemType : -SourceItemType
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        LightningBowChargeProfile cfg = prof?.LightningCharge ?? new LightningBowChargeProfile();
        int fullTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(20, cfg.FullChargeTicks), prof, isRmb: false, minTicksOverride: 16);
        float charge01 = Math.Clamp(_chargeTicks / (float)Math.Max(1, fullTicks), 0f, 1f);
        bool fullReady = _chargeTicks >= fullTicks;

        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = bowTex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        // 1. Сам лук God of Lightning + точный GlowMask
        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        // 2. Визуал натяжения и растущего штормового заряда в центре лука
        EffectDrawing.DrawGodOfLightningCharge(
            Main.spriteBatch,
            Projectile.Center,
            _aimAngle,
            charge01,
            fullReady,
            _seed,
            _chargeTicks,
            Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
