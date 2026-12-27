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
/// Холдаут арбалета Nethermaw:
/// - ЛКМ (ai0 == 0): 2.2 сек (132 тика) зарядки -> тратит 28 маны + 1 Tendril Bolt -> медленный баллистический болт-гнездо;
/// - ПКМ (ai0 == 1): 2.0 сек (120 тиков) зарядки -> тратит 40 маны + запускает КД 15 сек -> Стрела-Метка на 18 сек!
/// </summary>
public sealed class NethermawHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Nethermaw.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;
    private float _seed;

    private bool IsRmbMark => Projectile.ai[0] > 0.5f;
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
        NethermawProfile cfg = prof?.Nethermaw ?? new NethermawProfile();
        int requiredTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbMark ? cfg.MarkChargeTicks : cfg.LmbChargeTicks, prof, isRmb: IsRmbMark); // 120 (2.0s) / 132 (2.2s)

        if (_ticks == 0)
        {
            _seed = Projectile.identity * 23.1f + 4.3f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = IsRmbMark ? -0.15f : -0.45f, Volume = 0.68f }, owner.Center);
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

        _recoilVisual *= 0.74f;
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Projectile.Center = playerAnchor + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        bool buttonHeld = owner.whoAmI == Main.myPlayer
            ? (IsRmbMark ? Main.mouseRight : (Main.mouseLeft || owner.channel))
            : owner.channel;

        _ticks++;
        float c01 = Math.Clamp(_ticks / (float)Math.Max(1, requiredTicks), 0f, 1f);

        if (!Main.dedServ && _ticks % 22 == 0 && _ticks < requiredTicks)
            SoundEngine.PlaySound(SoundID.NPCHit13 with { Pitch = -0.45f + 0.55f * c01, Volume = 0.42f }, Projectile.Center);

        if (_ticks >= requiredTicks)
        {
            if (IsRmbMark)
                FireMarkBolt(owner, cfg, prof);
            else
                FireTendrilBolt(owner, cfg, prof);

            _fired = true;
            _recoveryTicks = 10;
            return;
        }

        if (!buttonHeld)
            Projectile.Kill();
    }

    private void FireTendrilBolt(Player owner, NethermawProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Vector2 muzzle = playerAnchor + aimDir * (prof?.MuzzleForwardOffset ?? 30f);

        if (owner.whoAmI == Main.myPlayer)
        {
            if (!owner.CheckMana(cfg.LmbManaCost, pay: true))
                return;
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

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
                return;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * cfg.LmbBoltSpeed,
                ModContent.ProjectileType<NethermawTendrilBoltProjectile>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 11f;
        if (!owner.mount.Active)
        {
            Vector2 kick = -aimDir * 2.2f;
            if (owner.velocity.Y == 0f && kick.Y > 0f)
                kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.45f, Volume = 0.88f }, muzzle);
            SoundEngine.PlaySound(SoundID.NPCDeath13 with { Pitch = -0.25f, Volume = 0.72f }, muzzle);
            ParticleSystem.SpawnBurst(EffectDrawing.NethermawIchorParticle, muzzle, 10, 3f, 11f, 0.8f, 1.45f);

            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 3.8f, 10f, 7, 900f, "NethermawLmb", owner.HeldItem, prof?.ScreenEffectScale ?? 1f);
        }
    }

    private void FireMarkBolt(Player owner, NethermawProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Vector2 muzzle = playerAnchor + aimDir * (prof?.MuzzleForwardOffset ?? 30f);

        if (owner.whoAmI == Main.myPlayer)
        {
            if (!owner.CheckMana(cfg.MarkManaCost, pay: true))
                return;
            owner.manaRegenDelay = (int)owner.maxRegenDelay;

            int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                owner,
                owner.HeldItem,
                cfg.MarkCooldownTicks,
                cfg.MarkCooldownKey
            );
            owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                cfg.MarkCooldownKey,
                resolvedCd,
                readyLabel: cfg.MarkReadyLabel,
                readyColor: new Color(255, 92, 112),
                readySound: SoundID.Item103 with { Pitch = -0.20f, Volume = 0.78f }
            );

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * 24f,
                ModContent.ProjectileType<NethermawMarkBoltProjectile>(),
                Math.Max(1, (int)MathF.Round(Projectile.damage * 0.85f)),
                Projectile.knockBack,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 9f;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.15f, Volume = 0.90f }, muzzle);
            EffectDrawing.SpawnParallaxNeedleWave(
                muzzle, 14, 10f, 28f,
                new Color(235, 18, 44), new Color(255, 212, 212), 0.89f, 7, 15, 0.95f,
                coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 0.95f
            );
            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 4.4f, 10f, 8, 950f, "NethermawRmbMark", owner.HeldItem, prof?.ScreenEffectScale ?? 1f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        NethermawProfile cfg = prof?.Nethermaw ?? new NethermawProfile();
        int req = BowChargeSpeedSystem.ResolveChargeTicks(owner, IsRmbMark ? cfg.MarkChargeTicks : cfg.LmbChargeTicks, prof, isRmb: IsRmbMark);

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, req), 0f, 1f);
            EffectDrawing.DrawNethermawChargeVfx(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                IsRmbMark,
                _seed
            );
        }

        return false;
    }
}
