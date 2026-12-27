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
/// Мощный ПКМ-лазер арбалета Mainspring (100% КРИТ, пробивает всех врагов на 1680px):
/// Скейлится от числа потреблённых зарядов (1..8 -> до 5× заряженных выстрелов, +20% за 9 -> 6×, +20% за 10 -> 7×)!
/// </summary>
public sealed class MainspringOverdriveLaser : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int DurationTicks = 24;
    private int _age;
    private float _seed;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private float _powerScale = 1f;

    // ai[0] = consumedStacks (1..10), ai[1] = equivOverclockedShots (0.625..7.0)
    private int ConsumedStacks => Math.Clamp((int)MathF.Round(Projectile.ai[0]), 1, 10);
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = DurationTicks;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 27.1f + 3.7f;
            _powerScale = MathHelper.Lerp(0.65f, 1.38f, Math.Clamp(ConsumedStacks / 10f, 0f, 1f));
            FireInstantRailLaser();
        }
        _age++;
    }

    private void FireInstantRailLaser()
    {
        BowWeaponProfile? prof = Profile;
        MainspringProfile cfg = prof?.Mainspring ?? new MainspringProfile();
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float angle = dir.ToRotation();

        _startWorld = Projectile.Center;
        _endWorld = _startWorld + dir * cfg.LaserRangePx;
        float hitWidth = cfg.LaserHitWidthPx * _powerScale;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int hitDir = dir.X >= 0f ? 1 : -1;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                float col = 0f;
                if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), _startWorld, _endWorld, hitWidth, ref col))
                    continue;

                // +28 пробитие брони + 100% КРИТ (Projectile.damage уже равен equivShots * OverclockedDamage!)
                int penBonus = Math.Min(14, npc.defense / 2);
                owner.ApplyDamageToNPC(npc, Projectile.damage + penBonus, Projectile.knockBack * 1.6f, hitDir, crit: true, DamageClass.Ranged);

                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnMainspringPerfectFlash(npc.Center, angle, isPerfect: true);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        npc.Center, 16, 12f, 36f,
                        new Color(68, 224, 255), new Color(255, 224, 128), 0.90f, 8, 17, 1.32f,
                        coneAngle: angle, coneSpread: 0.90f
                    );
                }
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.10f, Volume = 1.0f }, _startWorld);
            SoundEngine.PlaySound(SoundID.Item149 with { Pitch = 0.25f, Volume = 0.92f }, _startWorld);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = 0.20f, Volume = 0.72f }, _startWorld);

            EffectDrawing.SpawnParallaxNeedleWave(
                _startWorld, 26, 14f, 44f,
                new Color(68, 224, 255), new Color(255, 224, 128), 0.90f, 10, 20, 1.48f,
                coneAngle: angle + MathHelper.Pi, coneSpread: 0.95f
            );

            if (Projectile.owner == Main.myPlayer && owner.active)
            {
                float sScale = prof?.ScreenEffectScale ?? 0.94f;
                bool overcharged = ConsumedStacks >= 9;
                if (overcharged)
                    WeaponScreenEffectSystem.TriggerImpactFrame(owner, _startWorld, ticks: 3, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: sScale);
                WeaponScreenEffectSystem.TriggerFisheye(owner, _startWorld, -0.32f * _powerScale, 0.78f, 0.16f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, _startWorld, 0.56f * _powerScale, angle, 0.10f, 0.24f, 0.18f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, _startWorld, -dir, 9.2f * _powerScale, 12f, 10, 1500f, "MainspringLaser", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float p = Math.Clamp(_age / (float)DurationTicks, 0f, 1f);
        EffectDrawing.DrawMainspringOverdriveLaser(
            Main.spriteBatch,
            _startWorld,
            _endWorld,
            p,
            _powerScale,
            ConsumedStacks >= 9,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Холдаут механического арбалета Mainspring (10-зарядный реворк + BowChargeSpeedSystem):
/// - ЛКМ: натяжение с жёлтой зоной Sweet-Spot (расширяется на 10/10!).
///   Попадание в зону -> Перегруженный болт (+118%, 100% КРИТ, пронзает всех) +1 заряд (до 10).
///   ПРОМАХ мимо жёлтой зоны (или дотягивание до 100%) -> СБРАСЫВАЕТ ВСЕ ЗАРЯДЫ В 0!
/// - ПКМ: Мгновенный мощный часовой лазер (1..8 -> до 5× заряженных выстрелов, +20% на 9 [6×], +20% на 10 [7×])!
/// </summary>
public sealed class MainspringHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Mainspring.AssetPath;

    private int _ticks;
    private int _fullDrawTicks = 57;
    private bool _finished;
    private int _recoveryTicks;
    private bool _sweetSoundPlayed;
    private float _aimAngle;
    private float _recoilVisual;

    private bool IsRmbLaser => Projectile.ai[0] > 0.5f;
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
        MainspringProfile cfg = prof?.Mainspring ?? new MainspringProfile();
        MainspringPlayer mp = owner.GetModPlayer<MainspringPlayer>();

        if (!_finished && _ticks == 0 && !IsRmbLaser)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            _fullDrawTicks = BowChargeSpeedSystem.ResolveChargeTicks(
                owner,
                mp.ResolveFullDrawTicks(cfg.BaseFullDrawTicks, cfg.DrawSpeedBonusPerStack),
                prof,
                isRmb: false,
                minTicksOverride: 14
            );
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.20f, Volume = 0.65f }, owner.Center);
        }
        else if (!_finished && _ticks == 0 && IsRmbLaser)
        {
            _ticks = 1;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            FireOverdriveLaser(owner, mp, cfg, prof);
            _finished = true;
            _recoveryTicks = 12;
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
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_finished)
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

        var (swMin, swMax) = mp.ResolveSweetSpotWindow(cfg);
        float ratio = Math.Clamp(_ticks / (float)Math.Max(1, _fullDrawTicks), 0f, 1f);
        bool inSweet = ratio >= swMin && ratio <= swMax;

        if (!Main.dedServ && inSweet && !_sweetSoundPlayed)
        {
            _sweetSoundPlayed = true;
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = mp.IsAtMaxOverdrive ? 0.75f : 0.55f, Volume = 0.78f }, Projectile.Center);
        }

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;

        if (!lmbHeld)
        {
            if (ratio >= cfg.MinReleaseRatio)
            {
                if (inSweet)
                {
                    mp.AddSpringStack(cfg.MaxSpringStacks, cfg.SpringStackDurationTicks);
                    FireBolt(owner, cfg, prof, overclocked: true, damageMult: cfg.OverclockedDamageMult, angleOffset: 0f);
                    if (!Main.dedServ && owner.whoAmI == Main.myPlayer)
                    {
                        string lbl = mp.SpringStacks >= cfg.MaxSpringStacks
                            ? "OVERDRIVE 10/10!"
                            : $"PERFECT WIND ({mp.SpringStacks}/{cfg.MaxSpringStacks})";
                        CombatText.NewText(owner.Hitbox, new Color(255, 224, 118), lbl, dramatic: mp.SpringStacks >= cfg.MaxSpringStacks);
                    }
                }
                else
                {
                    // Промах по жёлтой зоне сбивает ВСЕ заряды в 0!
                    mp.ResetStacks(showBrokenText: true, label: "MISSED — CHARGES RESET!");
                    FireBolt(owner, cfg, prof, overclocked: false, damageMult: 1.0f, angleOffset: 0f);
                }

                _finished = true;
                _recoveryTicks = 6;
                return;
            }

            Projectile.Kill();
            return;
        }

        // Передержали до 100% мимо жёлтой зоны -> тоже сбивает заряды в 0!
        if (_ticks >= _fullDrawTicks)
        {
            mp.ResetStacks(showBrokenText: true, label: "OVERWOUND — CHARGES RESET!");
            FireBolt(owner, cfg, prof, overclocked: false, damageMult: 1.0f, angleOffset: 0f);
            _finished = true;
            _recoveryTicks = 6;
        }
    }

    private void FireOverdriveLaser(Player owner, MainspringPlayer mp, MainspringProfile cfg, BowWeaponProfile? prof)
    {
        int consumed = mp.ConsumeAllStacks();
        if (consumed <= 0)
            return;

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + dir * (prof?.MuzzleForwardOffset ?? 30f);
        float equivShots = cfg.ResolveLaserEquivShots(consumed); // 1..8 -> до 5.0×, 9 -> 6.0×, 10 -> 7.0×!

        if (owner.whoAmI == Main.myPlayer)
        {
            int baseBoltDmg = Projectile.damage;
            float baseKb = Projectile.knockBack;

            CrossbowPlayer cbPlayer = owner.GetModPlayer<CrossbowPlayer>();
            cbPlayer.AllowBoltConsumptionNow = true;
            try
            {
                if (owner.PickAmmo(owner.HeldItem, out _, out _, out int pickedDmg, out float pickedKb, out _, dontConsume: false))
                {
                    baseBoltDmg = Math.Max(1, pickedDmg);
                    baseKb = pickedKb;
                }
            }
            finally
            {
                cbPlayer.AllowBoltConsumptionNow = false;
            }

            // Равносильно equivShots заряженным выстрелам (baseBoltDmg * OverclockedDamageMult * equivShots, 100% КРИТ)!
            int laserDmg = Math.Max(1, (int)MathF.Round(baseBoltDmg * cfg.OverclockedDamageMult * equivShots));

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                owner,
                owner.HeldItem,
                cfg.UnloadCooldownTicks,
                cfg.UnloadCooldownKey
            );
            owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.UnloadCooldownKey,
                resolvedCd,
                readyLabel: cfg.UnloadReadyLabel,
                readyColor: new Color(116, 232, 255),
                readySound: SoundID.Item149 with { Pitch = 0.25f, Volume = 0.72f }
            );

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                dir,
                ModContent.ProjectileType<MainspringOverdriveLaser>(),
                laserDmg,
                baseKb * 1.6f,
                owner.whoAmI,
                ai0: consumed,
                ai1: equivShots,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 16f;
        if (!owner.mount.Active)
        {
            Vector2 kick = -dir * MathHelper.Lerp(3.5f, 8.0f, consumed / 10f);
            if (owner.velocity.Y == 0f && kick.Y > 0f) kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ && owner.whoAmI == Main.myPlayer)
        {
            Color col = consumed >= 9 ? new Color(255, 226, 118) : new Color(128, 236, 255);
            CombatText.NewText(owner.Hitbox, col, $"MAINSPRING LASER ({consumed} CHG • {equivShots:0.0}×)!", dramatic: consumed >= 8);
        }
    }

    private bool FireBolt(Player owner, MainspringProfile cfg, BowWeaponProfile? prof, bool overclocked, float damageMult, float angleOffset)
    {
        float shotAng = _aimAngle + angleOffset;
        Vector2 dir = shotAng.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + dir * (prof?.MuzzleForwardOffset ?? 30f);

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

            finalDamage = Math.Max(1, (int)MathF.Round(finalDamage * damageMult));

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                dir * (overclocked ? cfg.BoltSpeed * 1.18f : cfg.BoltSpeed),
                ModContent.ProjectileType<MainspringBoltProjectile>(),
                finalDamage,
                overclocked ? finalKb * 1.25f : finalKb,
                owner.whoAmI,
                ai0: overclocked ? 1f : 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = overclocked ? 11f : 7.5f;

        if (!Main.dedServ)
        {
            if (overclocked)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.72f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item149 with { Pitch = 0.45f, Volume = 0.78f }, muzzle);
                EffectDrawing.SpawnMainspringPerfectFlash(muzzle, shotAng, isPerfect: true);
                EffectDrawing.SpawnParallaxNeedleWave(
                    muzzle, 14, 10f, 30f,
                    new Color(68, 224, 255), new Color(255, 220, 112), 0.89f, 7, 15, 1.05f,
                    coneAngle: shotAng + MathHelper.Pi, coneSpread: 0.95f
                );
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -dir, 4.8f, 10f, 7, 950f, "MainspringPerfect", owner.HeldItem, prof?.ScreenEffectScale ?? 1f);
            }
            else
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.05f, Volume = 0.78f }, muzzle);
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.45f, Volume = 0.55f }, muzzle);
                EffectDrawing.SpawnMainspringPerfectFlash(muzzle, shotAng, isPerfect: false);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -dir, 2.2f, 9f, 5, 800f, "MainspringShot", owner.HeldItem, prof?.ScreenEffectScale ?? 1f);
            }
        }

        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        MainspringProfile cfg = prof?.Mainspring ?? new MainspringProfile();
        MainspringPlayer mp = owner.GetModPlayer<MainspringPlayer>();

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.39f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            Color tint = mp.IsAtMaxOverdrive ? new Color(255, 232, 148) : Color.White;
            float pulse = 0.86f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, tint * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_finished && !IsRmbLaser)
        {
            float ratio = Math.Clamp(_ticks / (float)Math.Max(1, _fullDrawTicks), 0f, 1f);
            var (swMin, swMax) = mp.ResolveSweetSpotWindow(cfg);
            EffectDrawing.DrawMainspringGaugeVfx(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                ratio,
                swMin,
                swMax,
                mp.SpringStacks,
                cfg.MaxSpringStacks
            );
        }

        return false;
    }
}
