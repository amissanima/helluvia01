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
/// Холдаут ЛКМ ультимативного арбалета Eschaton:
/// 0.95 сек (57 тиков) заряда 3D-гироскопов и аккреционного вихря у дула ->
/// списывает 1 болт и выпускает Event Horizon Rail-Cataclysm (рельсовый разлом + релятивистский болт -> Двойная Сверхновая)!
/// </summary>
public sealed class EschatonHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Eschaton.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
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
        EschatonProfile cfg = prof?.Eschaton ?? new EschatonProfile();
        int drawTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(18, cfg.LmbDrawTicks), prof, isRmb: false, minTicksOverride: 14); // 57 тиков = 0.95 сек!

        if (_ticks == 0)
        {
            _seed = Projectile.identity * 27.1f + 3.9f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.35f, Volume = 0.85f }, owner.Center);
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

        _recoilVisual *= 0.76f;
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

        bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
        _ticks++;
        float c01 = Math.Clamp(_ticks / (float)drawTicks, 0f, 1f);

        if (!Main.dedServ)
        {
            Vector2 muzzle = Projectile.Center + aimDir * 32f;
            Lighting.AddLight(muzzle, new Vector3(1.4f, 0.42f, 0.28f) * (0.4f + 0.8f * c01));

            if (_ticks % 2 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(92f * (1.25f - 0.65f * c01), 92f * (1.25f - 0.65f * c01));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TartarusEmberParticle : EffectDrawing.UmbralDarkWispParticle,
                    muzzle + off,
                    -off * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.8f, 1.45f),
                    lifetimeOverride: 10
                );
            }

            if (_ticks % 16 == 0 && _ticks < drawTicks)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.45f + 0.70f * c01, Volume = 0.55f }, muzzle);

            if (owner.whoAmI == Main.myPlayer && c01 > 0.55f && _ticks % 5 == 0)
            {
                WeaponScreenEffectSystem.AddCameraPunch(
                    owner, muzzle, -aimDir, 2.2f * c01, 12f, 4, 900f,
                    "EschatonChargeHum", owner.HeldItem, prof?.ScreenEffectScale ?? 1f
                );
            }
        }

        if (_ticks >= drawTicks)
        {
            FireCataclysmRailBolt(owner, cfg, prof);
            _fired = true;
            _recoveryTicks = 12;
            return;
        }

        if (!lmbHeld)
            Projectile.Kill();
    }

    private void FireCataclysmRailBolt(Player owner, EschatonProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 playerAnchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        Vector2 muzzle = playerAnchor + aimDir * (prof?.MuzzleForwardOffset ?? 32f);

        int finalDamage = Projectile.damage;
        float finalKb = Projectile.knockBack;

        if (owner.whoAmI == Main.myPlayer)
        {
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
                ModContent.ProjectileType<EschatonCataclysmBolt>(),
                Math.Max(1, (int)MathF.Round(finalDamage * cfg.LmbBoltDamageMult)),
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 14f;

        if (!owner.mount.Active)
        {
            Vector2 kick = -aimDir * 4.2f;
            if (owner.velocity.Y == 0f && kick.Y > 0f)
                kick.Y = 0f;
            owner.velocity += kick;
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.32f, Volume = 1.0f }, muzzle);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.05f, Volume = 0.95f }, muzzle);

            // Мощный веер 3D-игл обратной отдачи + передняя вспышка
            EffectDrawing.SpawnParallaxNeedleWave(
                muzzle, count: 32, minSpeed: 14f, maxSpeed: 48f,
                glowColor: new Color(245, 22, 52), coreColor: new Color(255, 232, 162),
                drag: 0.90f, minLife: 10, maxLife: 22, lengthScale: 1.55f,
                coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 1.15f
            );

            if (owner.whoAmI == Main.myPlayer)
            {
                float sScale = prof?.ScreenEffectScale ?? 1f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, -0.34f, 0.78f, 0.17f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, muzzle, 0.62f, _aimAngle, 0.11f, 0.24f, 0.18f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 9.2f, 12f, 10, 1200f, "EschatonLmbRecoil", owner.HeldItem, sScale);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        EschatonProfile cfg = prof?.Eschaton ?? new EschatonProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.42f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 12f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired)
        {
            int drawTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, Math.Max(18, cfg.LmbDrawTicks), prof, isRmb: false, minTicksOverride: 14);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, drawTicks), 0f, 1f);
            EffectDrawing.DrawEschatonRailCharge(
                Main.spriteBatch,
                Projectile.Center,
                _aimAngle,
                c01,
                _ticks,
                _seed,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        return false;
    }
}
