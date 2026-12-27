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
/// Канал-холдаут Tenebris Harpoon (с увеличенным в 4 раза расходом маны на ЛКМ!):
/// </summary>
public sealed class TenebrisHarpoonHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.TenebrisHarpoon.AssetPath;

    private int _holdTicks;
    private bool _portalOpened;
    private bool _released;
    private Vector2 _pressAnchorWorld;
    private float _aimAngle;
    private float _bowAimAngle;
    private float _seed;
    private int _burstIndex;
    private float _manaDrainAccumulator;

    private bool IsRmbMode => Projectile.ai[2] < 0f;
    private int SourceItemType => Math.Abs((int)Projectile.ai[2]);
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 6000;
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
            if (!IsRmbMode && _holdTicks > 0 && !Main.dedServ)
                EffectDrawing.SpawnTenebrisPortalClose(_pressAnchorWorld, _aimAngle, _seed);
            Projectile.Kill();
            return;
        }

        BowWeaponProfile? prof = Profile;
        TenebrisHarpoonProfile cfg = prof?.TenebrisHarpoon ?? new TenebrisHarpoonProfile();
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);

        if (_holdTicks == 0)
        {
            _seed = Projectile.identity * 21.1f + 3.1f;
            _pressAnchorWorld = new Vector2(Projectile.ai[0], Projectile.ai[1]);
            _bowAimAngle = (_pressAnchorWorld - playerAnchor).SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            _aimAngle = _bowAimAngle;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(
                    IsRmbMode
                        ? SoundID.Item15 with { Pitch = -0.15f, Volume = 0.72f }
                        : SoundID.Item15 with { Pitch = 0.12f, Volume = 0.65f },
                    _pressAnchorWorld
                );
            }
        }

        if (owner.whoAmI == Main.myPlayer)
        {
            Vector2 playerToCursor = Main.MouseWorld - playerAnchor;
            if (playerToCursor.LengthSquared() > 4f)
                _bowAimAngle = playerToCursor.ToRotation();

            Vector2 anchorToCursor = Main.MouseWorld - _pressAnchorWorld;
            if (anchorToCursor.LengthSquared() > 14f * 14f)
            {
                float targetAim = anchorToCursor.ToRotation();
                _aimAngle = IsRmbMode ? targetAim : _aimAngle.AngleLerp(targetAim, 0.34f);
            }
            else if (IsRmbMode && playerToCursor.LengthSquared() > 4f)
            {
                _aimAngle = playerToCursor.ToRotation();
            }
        }

        float handAngle = IsRmbMode
            ? (_pressAnchorWorld - playerAnchor).SafeNormalize(_bowAimAngle.ToRotationVector2()).ToRotation()
            : _bowAimAngle;
        Vector2 handDir = handAngle.ToRotationVector2();

        owner.ChangeDir(handDir.X >= 0f ? 1 : -1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(handDir.Y * owner.direction, handDir.X * owner.direction);

        float armRot = handAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * owner.direction);

        Projectile.Center = playerAnchor + handDir * 14f;
        Projectile.rotation = handAngle;

        bool buttonHeld = IsRmbMode
            ? (owner.whoAmI == Main.myPlayer && Main.mouseRight)
            : (owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel);

        if (buttonHeld && !_released)
        {
            Projectile.timeLeft = 2;
            _holdTicks++;

            if (!Main.dedServ && _holdTicks % 4 == 0)
            {
                Vector2 focusPos = Projectile.Center + handDir * 24f;
                Vector2 off = Main.rand.NextVector2CircularEdge(34f, 34f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TenebrisVoidWispParticle : EffectDrawing.StormNeedleParticle,
                    focusPos + off,
                    -off * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.65f, 1.15f),
                    lifetimeOverride: 10
                );
            }

            if (IsRmbMode)
            {
                if (!Main.dedServ)
                    Lighting.AddLight(_pressAnchorWorld, new Vector3(0.28f, 0.72f, 1.35f));
            }
            else
            {
                UpdatePortalArrowStream(owner, cfg);
            }
        }
        else if (!_released)
        {
            _released = true;
            if (IsRmbMode)
            {
                ReleaseDashToAnchorAndHarpoon(owner, cfg, prof?.ScreenEffectScale ?? 1f);
            }
            else if (!Main.dedServ && _holdTicks > 4)
            {
                EffectDrawing.SpawnTenebrisPortalClose(_pressAnchorWorld, _aimAngle, _seed);
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.25f, Volume = 0.50f }, _pressAnchorWorld);
            }
            Projectile.Kill();
        }
    }

    private void UpdatePortalArrowStream(Player owner, TenebrisHarpoonProfile cfg)
    {
        int openDelay = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(1, cfg.PortalOpenDelayTicks), Profile, isRmb: false, minTicksOverride: 18);
        float charge01 = Math.Clamp(_holdTicks / (float)openDelay, 0f, 1f);
        bool isOpen = _holdTicks >= openDelay;

        if (isOpen && !_portalOpened)
        {
            _portalOpened = true;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.12f, Volume = 0.88f }, _pressAnchorWorld);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.10f, Volume = 0.70f }, _pressAnchorWorld);
                EffectDrawing.SpawnParallaxNeedleWave(
                    _pressAnchorWorld, 28, 12f, 40f,
                    new Color(24, 128, 255), Color.White, 0.90f, 10, 22, 1.48f
                );
            }
        }

        float visualOpen = isOpen
            ? 1.0f
            : MathHelper.Lerp(0.18f, 0.62f, MathF.Pow(charge01, 1.35f));

        if (!Main.dedServ)
        {
            EffectDrawing.SubmitActiveTenebrisPortal(_pressAnchorWorld, _aimAngle, visualOpen, _holdTicks, _seed, isWarmingUp: !isOpen);
            Lighting.AddLight(_pressAnchorWorld, new Vector3(0.28f, 0.78f, 1.48f) * visualOpen);

            if (!isOpen && _holdTicks % 3 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(78f * (1.2f - 0.5f * charge01), 78f * (1.2f - 0.5f * charge01));
                ParticleSystem.Spawn(
                    EffectDrawing.TenebrisVoidWispParticle,
                    _pressAnchorWorld + off,
                    -off * 0.11f,
                    scaleMult: Main.rand.NextFloat(0.75f, 1.25f),
                    lifetimeOverride: 12
                );
            }
            else if (isOpen && _holdTicks % 4 == 0)
            {
                Vector2 fwd = _aimAngle.ToRotationVector2();
                Vector2 perp = new(-fwd.Y, fwd.X);
                Vector2 rimPos = _pressAnchorWorld + perp * Main.rand.NextFloat(-44f, 44f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TenebrisVoidWispParticle : EffectDrawing.TenebrisDarkNeedleParticle,
                    rimPos,
                    fwd * Main.rand.NextFloat(4f, 14f) + perp * Main.rand.NextFloat(-3f, 3f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: Main.rand.Next(10, 18)
                );
            }
        }

        if (owner.whoAmI != Main.myPlayer || !isOpen)
            return;

        // Расход маны на ЛКМ увеличен в 4 раза (минимум 72 MP/сек, даже если старый файл передавал 18f)!
        float baseManaPerSec = cfg.PortalBaseManaPerSecond < 36f ? cfg.PortalBaseManaPerSecond * 4f : cfg.PortalBaseManaPerSecond;
        float activeSeconds = (_holdTicks - openDelay) / 60f;
        float escalationMult = MathF.Pow(1f + cfg.PortalManaGrowthPerSecond, activeSeconds);
        float manaPerTick = (baseManaPerSec / 60f) * escalationMult;
        _manaDrainAccumulator += manaPerTick;

        if (_manaDrainAccumulator >= 1f)
        {
            int manaToPay = (int)MathF.Floor(_manaDrainAccumulator);
            _manaDrainAccumulator -= manaToPay;
            if (!owner.CheckMana(manaToPay, pay: true))
            {
                _released = true;
                if (!Main.dedServ)
                    EffectDrawing.SpawnTenebrisPortalClose(_pressAnchorWorld, _aimAngle, _seed);
                Projectile.Kill();
                return;
            }
        }

        if ((_holdTicks - openDelay) % Math.Max(1, cfg.PortalFireIntervalTicks) == 0)
        {
            _burstIndex++;
            Vector2 fwd = _aimAngle.ToRotationVector2();
            Vector2 perp = new(-fwd.Y, fwd.X);
            Vector2 cursorWorld = Main.MouseWorld;
            int arrowDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.PortalArrowDamageRatio));
            int arrowType = ModContent.ProjectileType<TenebrisRainArrow>();

            int count = Math.Max(1, cfg.PortalArrowsPerBurst);
            for (int k = 0; k < count; k++)
            {
                float spreadRad = k == 0
                    ? Main.rand.NextFloat(-0.032f, 0.032f)
                    : ((_burstIndex + k) % 3 == 0
                        ? Main.rand.NextFloat(-0.23f, 0.23f)
                        : Main.rand.NextFloat(-0.11f, 0.11f));

                float speedMul = k == 0 ? Main.rand.NextFloat(1.02f, 1.14f) : Main.rand.NextFloat(0.84f, 1.04f);
                Vector2 dir = (_aimAngle + spreadRad).ToRotationVector2();
                Vector2 spawnPos = _pressAnchorWorld
                    + perp * Main.rand.NextFloat(-34f, 34f)
                    + fwd * Main.rand.NextFloat(6f, 18f);

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    spawnPos,
                    dir * (cfg.PortalArrowSpeed * speedMul),
                    arrowType,
                    arrowDmg,
                    Projectile.knockBack * 0.45f,
                    owner.whoAmI,
                    ai0: cursorWorld.X,
                    ai1: cursorWorld.Y
                );
            }

            if (!Main.dedServ && _burstIndex % 2 == 0)
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = Main.rand.NextFloat(-0.08f, 0.32f), Volume = 0.42f }, _pressAnchorWorld);
        }
    }

    private void ReleaseDashToAnchorAndHarpoon(Player owner, TenebrisHarpoonProfile cfg, float screenScale)
    {
        int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
            owner,
            owner.HeldItem,
            cfg.DashHarpoonCooldownTicks,
            cfg.DashHarpoonCooldownKey
        );
        owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
            cfg.DashHarpoonCooldownKey,
            resolvedCd,
            readyLabel: cfg.DashHarpoonReadyLabel,
            readyColor: new Color(115, 224, 255),
            readySound: SoundID.Item122 with { Pitch = 0.35f, Volume = 0.62f }
        );

        int harpoonDamage = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.HarpoonDamageMultiplier));
        owner.GetModPlayer<TenebrisHarpoonDashPlayer>().TriggerMinaDashToAnchorAndFire(
            targetAnchorWorld: _pressAnchorWorld,
            harpoonFireAngle: _aimAngle,
            maxDashDistancePx: cfg.MaxDashDistancePx,
            avgDashSpeedPxPerTick: cfg.DashAvgSpeedPxPerTick,
            easeInPower: cfg.DashEaseInPower,
            harpoonDamage: harpoonDamage,
            harpoonKnockback: Projectile.knockBack * 1.6f,
            harpoonSpeed: cfg.HarpoonSpeed,
            sourceItemType: SourceItemType,
            weaponScreenScale: screenScale
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        TenebrisHarpoonProfile cfg = prof?.TenebrisHarpoon ?? new TenebrisHarpoonProfile();
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.39f;
        Vector2 origin = bowTex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        if (IsRmbMode)
        {
            EffectDrawing.DrawTenebrisLaserTelegraph(
                Main.spriteBatch,
                CustomBowWeapon.GetPlayerVisualAnchor(owner),
                _pressAnchorWorld,
                _aimAngle,
                _holdTicks,
                _seed
            );
        }

        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, Projectile.rotation, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, Projectile.rotation, origin, scale, fx, 0);
        }

        float charge01 = IsRmbMode
            ? Math.Clamp(_holdTicks / 24f, 0f, 1f)
            : Math.Clamp(_holdTicks / (float)Math.Max(1, BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(1, cfg.PortalOpenDelayTicks), prof, isRmb: false, minTicksOverride: 18)), 0f, 1f);
        EffectDrawing.DrawTenebrisBowChannelSigil(
            Main.spriteBatch,
            Projectile.Center,
            Projectile.rotation,
            charge01,
            isActiveStream: !IsRmbMode && _portalOpened,
            isRmbMode: IsRmbMode,
            holdTicks: _holdTicks,
            seed: _seed,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
